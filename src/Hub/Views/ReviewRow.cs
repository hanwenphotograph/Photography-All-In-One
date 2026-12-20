using System.ComponentModel;
using System.Globalization;
using Photography.Hub.Dependencies;

namespace Photography.Hub.Views;

internal sealed class ReviewRow(Group group) : INotifyPropertyChanged
{
    private string title = group.SuggestedTitle;
    public string Date => group.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public string Count => $"{group.PhotoCount} 张照片   {group.VideoCount} 段视频" +
        (group.ProxyCount > 0 ? $"   {group.ProxyCount} 个 LRF" : "");
    public string Note => group.Note;
    public bool HasNote => group.Note.Length > 0;
    public string Prefix => group.Date.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "-";
    public string Title
    {
        get => title;
        set
        {
            title = value ?? "";
            PropertyChanged?.Invoke(this, new(nameof(Title)));
        }
    }

    public string Validate()
    {
        var text = title.Trim();
        if (text.Length == 0 || text.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            text.StartsWith('.') || text.EndsWith('.') || text.Length > 111)
            throw new ArgumentException($"请检查 {Date} 的目录标题，不能为空、包含非法字符或以句点开头或结尾。");
        return text;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
