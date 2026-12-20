using System.Text.Json;
using Photography.Hub.Storage;

namespace Photography.Hub.Dependencies;

internal static class DependencyCheck
{
    public static async Task<int> RunAsync()
    {
        var saved = HubData.Local().Load();
        var organizer = Installation.Locate(Installation.Organizer, saved.Organizer);
        var ranker = Installation.Locate(Installation.Ranker, saved.Ranker);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var checks = new List<object>();
        var ok = true;
        foreach (var tool in new[] { organizer, ranker })
        {
            try
            {
                if (tool.Missing() is { } problem) throw new IOException(problem);
                if (tool == organizer)
                    await ArchiveSession.FindSourcesAsync(organizer, timeout.Token);
                else
                    await ValidateRankerAsync(ranker, timeout.Token);
                checks.Add(new { tool.Name, tool.Cli, tool.Version, ok = true });
            }
            catch (Exception error)
            {
                ok = false;
                checks.Add(new { tool.Name, tool.Cli, ok = false, error = error.Message });
            }
        }
        await using var stdout = Console.OpenStandardOutput();
        await JsonSerializer.SerializeAsync(stdout, new { ok, checks }, ChildProcess.Json);
        return ok ? 0 : 1;
    }

    private static async Task ValidateRankerAsync(Installation tool, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var process = ChildProcess.Start(tool, ["--help"]);
        var help = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        try { await process.WaitForExitAsync(token); }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            throw;
        }
        if (process.ExitCode != 0) throw new IOException(await error);
        var content = await help;
        string[] required = ["score", "--rating-passes", "open", "--review", "--list", "--json"];
        if (required.Any(arg => !content.Contains(arg, StringComparison.Ordinal)))
            throw new IOException("FGAesQ CLI 版本过旧，请更新后重试。");
    }
}
