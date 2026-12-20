using System.Diagnostics;
using System.Text.Json;

namespace Photography.Hub.Dependencies;

internal sealed record Sources(int Protocol, string[] Folders);
internal sealed record Group(DateOnly Date, int PhotoCount, int VideoCount, int ProxyCount,
    string SuggestedTitle, string Note, string[] PhotoExtensions);
internal sealed record Preview(Guid Id, string Destination, Group[] Groups);
internal sealed record Archived(string Folder, int Moved, int Reused, string[] Errors);
internal sealed record Transfer(string Phase, string Detail, int Completed, int? Total, long ProcessedBytes, long TotalBytes);

internal sealed class ArchiveSession : IAsyncDisposable
{
    private readonly Process process;
    private readonly Task<string> diagnostics;
    private readonly Action<Transfer> progress;

    public ArchiveSession(Installation organizer, string source, string destination, bool manual, Action<Transfer> progress)
    {
        this.progress = progress;
        List<string> arguments = ["analyze", source, destination];
        if (manual) arguments.Add("--manual");
        process = ChildProcess.Start(organizer, arguments, true);
        diagnostics = process.StandardError.ReadToEndAsync();
    }

    public static async Task<string[]> FindSourcesAsync(Installation organizer, CancellationToken token)
    {
        var result = await ChildProcess.RunAsync<Sources>(organizer, ["sources"], null, token);
        if (result.Protocol != 1) throw new IOException("请更新归档程序以支持协议版本 1");
        return result.Folders;
    }

    public async Task<Preview> AnalyzeAsync(CancellationToken token)
    {
        using var registration = token.Register(Stop);
        var preview = await ReadAsync<Preview>("preview", token);
        if (preview.Id == Guid.Empty) throw new IOException("归档程序返回的预览无效");
        return preview;
    }

    public async Task MoveAsync(Preview preview, string[] titles, Action<int, Archived> saved, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var confirmation = new { command = "move", preview.Id, titles };
        await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(confirmation, ChildProcess.Json));
        using var registration = token.Register(Stop);
        for (var i = 0; i < preview.Groups.Length; i++)
        {
            var result = await ReadAsync<Archived>("archived", token);
            var name = FormattableString.Invariant($"{preview.Groups[i].Date:yyyyMMdd}-{titles[i]}");
            var expected = Path.Combine(preview.Destination, name);
            if (!string.Equals(result.Folder, expected, StringComparison.OrdinalIgnoreCase))
                throw new IOException($"归档结果与预览不符，已停止评分。请检查 {result.Folder}");
            saved(i, result);
        }
        await ReadAsync<JsonElement>("complete", token);
        await process.WaitForExitAsync();
        if (process.ExitCode != 0) throw new IOException(await diagnostics);
    }

    private async Task<T> ReadAsync<T>(string expected, CancellationToken token)
    {
        while (await process.StandardOutput.ReadLineAsync() is { } line)
        {
            using var message = JsonDocument.Parse(line);
            var data = message.RootElement;
            var type = data.GetProperty("type").GetString();
            if (type == "progress")
            {
                progress(data.Deserialize<Transfer>(ChildProcess.Json)!);
                continue;
            }
            if (type == expected) return data.Deserialize<T>(ChildProcess.Json)!;
            throw new IOException($"意外的归档响应 {type}");
        }
        await process.WaitForExitAsync();
        token.ThrowIfCancellationRequested();
        var detail = (await diagnostics).Trim();
        throw new IOException(detail.Length > 0 ? detail : "归档连接已关闭，请重新分析。");
    }

    private void Stop()
    {
        try { process.StandardInput.Close(); }
        catch (IOException) { }
    }

    public async ValueTask DisposeAsync()
    {
        Stop();
        // Keep draining progress while the current file finishes verification.
        await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        process.Dispose();
    }
}
