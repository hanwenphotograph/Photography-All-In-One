using System.Text.Json.Serialization;
using Photography.Hub.Dependencies;

namespace Photography.Hub.Pipeline;

internal enum Outcome { Archived, Unsupported, ArchiveError, Pending, Scored, ScoreError, Cancelled }

internal sealed record FolderResult(Guid Batch, string Folder, Outcome Status, string Summary, DateTime Time)
{
    [JsonIgnore] public string Name => Path.GetFileName(Folder);
    [JsonIgnore] public string Timestamp => Time.ToString("MM-dd  HH:mm");
    [JsonIgnore] public bool Ready => Status == Outcome.Scored;
    [JsonIgnore] public bool Failed => Status is Outcome.ArchiveError or Outcome.ScoreError;
    [JsonIgnore] public bool Retry => Status is Outcome.Pending or Outcome.Cancelled or Outcome.ScoreError or Outcome.Archived;
    [JsonIgnore] public string StatusText => Status switch
    {
        Outcome.Archived => "已归档", Outcome.Unsupported => "仅归档", Outcome.ArchiveError => "移动异常",
        Outcome.Scored => "已评分", Outcome.ScoreError => "评分失败", Outcome.Cancelled => "已停止", _ => "待评分"
    };

    public static FolderResult FromArchive(Guid batch, Archived item, Group group, bool score)
    {
        var status = Outcome.Archived;
        var summary = $"归档 {item.Moved} 个文件，复用 {item.Reused} 个";
        if (item.Errors.Length > 0)
        {
            status = Outcome.ArchiveError;
            summary += $" · {item.Errors.Length} 项出错\n" + string.Join("\n", item.Errors);
        }
        else if (!RankerClient.CanScore(group))
        {
            status = Outcome.Unsupported;
            summary += " · 本批无可评分照片";
        }
        else if (score) status = Outcome.Pending;
        return new(batch, item.Folder, status, summary, DateTime.Now);
    }
}
