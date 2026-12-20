using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Photography.Hub.Dependencies;

internal static class ChildProcess
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly UTF8Encoding Utf8 = new(false);

    public static Process Start(Installation tool, IEnumerable<string> arguments, bool interactive = false)
    {
        if (!tool.Available || !Path.IsPathFullyQualified(tool.Cli))
            throw new FileNotFoundException($"请检查依赖路径 {tool.Cli}");
        var info = new ProcessStartInfo(tool.Cli)
        {
            WorkingDirectory = tool.DirectoryPath,
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, StandardOutputEncoding = Utf8,
            RedirectStandardError = true, StandardErrorEncoding = Utf8,
            RedirectStandardInput = interactive, StandardInputEncoding = interactive ? Utf8 : null
        };
        foreach (var arg in arguments) info.ArgumentList.Add(arg);
        return Process.Start(info) ?? throw new IOException($"无法启动 {tool.Name}");
    }

    public static async Task<T> RunAsync<T>(Installation tool, string[] arguments, Action<string>? progress,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var child = Start(tool, arguments);
        var output = child.StandardOutput.ReadToEndAsync();
        using var registration = token.Register(() =>
        {
            try { if (!child.HasExited) child.Kill(entireProcessTree: true); }
            catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        });
        string? last = null;
        while (await child.StandardError.ReadLineAsync() is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            last = line;
            progress?.Invoke(line);
        }
        await child.WaitForExitAsync();
        var json = await output;
        token.ThrowIfCancellationRequested();
        if (child.ExitCode != 0)
            throw new IOException($"{tool.Name} 退出码 {child.ExitCode} · {last ?? "请检查依赖版本或照片格式"}");
        return JsonSerializer.Deserialize<T>(json, Json) ?? throw new IOException($"{tool.Name} 未返回结果");
    }
}
