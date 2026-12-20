using Photography.Hub.Dependencies;

namespace Photography.Hub.Pipeline;

internal sealed class Batch(Action<FolderResult> record)
{
    private readonly Guid id = Guid.NewGuid();
    private readonly List<FolderResult> folders = [];
    public IReadOnlyList<FolderResult> Folders => folders;
    public string[] Scored => folders.Where(item => item.Ready).Select(item => item.Folder).ToArray();
    public string Summary => $"{folders.Count} 个目录 · 已评分 {Scored.Length} 个 · 异常 {folders.Count(item => item.Failed)} 个";

    public void AddExisting(string path) =>
        Add(new(id, path, Outcome.Pending, "已有目录", DateTime.Now));

    public void AddArchive(Archived result, Group group, bool score) =>
        Add(FolderResult.FromArchive(id, result, group, score));

    private void Add(FolderResult item)
    {
        folders.Add(item);
        record(item);
    }

    public async Task ScoreAsync(RankerClient ranker, ScoreSettings settings,
        Action<int, int, string, string> progress, CancellationToken token)
    {
        var pending = folders.Where(f => f.Status == Outcome.Pending).ToArray();
        for (var i = 0; i < pending.Length; i++)
        {
            var current = pending[i];
            void Report(string text) => progress(i + 1, pending.Length, current.Name, text);
            Report("正在加载评分工作区");
            FolderResult result;
            try
            {
                token.ThrowIfCancellationRequested();
                var report = await ranker.ScoreAsync(current.Folder, settings, Report, token);
                var summary = $"评分 {report.Scored} 张 · 跳过 {report.Skipped} 张 · 相似组 {report.Groups} 组" +
                    $" · 已复核 {report.Reviewed} 组";
                if (report.SimilaritySkipped > 0) summary += $" · 相似分析跳过 {report.SimilaritySkipped} 张";
                result = current with { Status = Outcome.Scored, Summary = summary };
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                Update(current, current with { Status = Outcome.Cancelled, Summary = "可继续评分，已保存结果会复用" });
                throw;
            }
            catch (Exception error)
            {
                result = current with { Status = Outcome.ScoreError, Summary = error.Message };
            }
            Update(current, result);
        }
    }

    private void Update(FolderResult previous, FolderResult result)
    {
        folders[folders.IndexOf(previous)] = result;
        record(result);
    }
}
