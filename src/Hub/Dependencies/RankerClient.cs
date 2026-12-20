using System.Text.Json;

namespace Photography.Hub.Dependencies;

internal sealed record ScoreSettings(int Passes, string Device);
internal sealed record ScoreReport(bool Saved, int Scored, int Skipped, int Groups, int Reviewed, bool SimilarityComplete,
    int SimilaritySkipped);

internal sealed class RankerClient(Installation installation)
{
    private static readonly HashSet<string> Supported = new(StringComparer.OrdinalIgnoreCase)
        { ".jpg", ".jpeg", ".png", ".webp", ".bmp", ".tif", ".tiff" };

    public static bool CanScore(Group group) => group.PhotoExtensions.Any(Supported.Contains);

    public async Task<ScoreReport> ScoreAsync(string folder, ScoreSettings settings, Action<string> progress,
        CancellationToken token)
    {
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException($"找不到评分目录 {folder}");
        if (installation.Missing() is { } missing) throw new IOException(missing);
        var report = await ChildProcess.RunAsync<ScoreReport>(installation,
            ["score", folder, "--mode", "single", "--device", settings.Device,
                "--rating-passes", settings.Passes.ToString(), "--json"], progress, token);
        if (!report.Saved || report.Scored == 0 || !report.SimilarityComplete)
            throw new IOException("未获得完整评分，请检查 FGAesQ 工作区");
        return report;
    }

    public async Task OpenAsync(string[] folders, bool review)
    {
        List<string> args = ["open", "--json"];
        if (review) args.Add("--review");
        if (folders.Sum(f => f.Length + 3) < 28000) args.AddRange(folders);
        else
        {
            // The desktop app reads the list after the CLI exits. Keep it available for deferred loading.
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Photography-All-In-One", "reviews");
            Directory.CreateDirectory(root);
            foreach (var old in Directory.EnumerateFiles(root, "review-*.txt"))
                if (File.GetLastWriteTimeUtc(old) < DateTime.UtcNow.AddDays(-7)) File.Delete(old);
            var list = Path.Combine(root, $"review-{Guid.NewGuid():N}.txt");
            await File.WriteAllLinesAsync(list, folders);
            args.AddRange(["--list", list]);
        }
        await ChildProcess.RunAsync<JsonElement>(installation, args.ToArray(), null, CancellationToken.None);
    }
}
