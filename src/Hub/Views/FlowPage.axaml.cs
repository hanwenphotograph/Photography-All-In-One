using Avalonia.Controls;
using Avalonia.Interactivity;
using Photography.Hub.Dependencies;
using Photography.Hub.Pipeline;
using Photography.Hub.Storage;

namespace Photography.Hub.Views;

public sealed partial class FlowPage : UserControl
{
    private MainWindow owner = null!;
    private ArchiveSession? session;
    private Preview? preview;
    private ReviewRow[] rows = [];
    private string[] existing = [];
    private Batch? batch;
    private CancellationTokenSource? operation;
    private Action? exit;
    private bool finished;
    private int search;
    internal bool Active => session != null || operation != null;
    private bool Scoring => existing.Length > 0 || Score.IsChecked == true;

    public FlowPage() => InitializeComponent();

    internal Preferences Settings => new(Destination: Destination.Text?.Trim() ?? "",
        Manual: Naming.SelectedIndex == 1, Score: Score.IsChecked == true,
        Passes: (int)(Passes.Value ?? 3), Device: Device.SelectedIndex);

    internal void Configure(MainWindow window, Preferences settings)
    {
        owner = window;
        Destination.Text = string.IsNullOrEmpty(settings.Destination) && Directory.Exists(@"E:\Medias\Images")
            ? @"E:\Medias\Images" : settings.Destination;
        Naming.SelectedIndex = settings.Manual ? 1 : 0;
        Score.IsChecked = settings.Score;
        Passes.Value = Math.Clamp(settings.Passes, 1, 10);
        Device.SelectedIndex = Math.Clamp(settings.Device, 0, 2);
        Score.IsCheckedChanged += (_, _) => UpdateActions();
        Source.DropDownOpened += (_, _) => RefreshSources();
        UpdateActions();
    }

    internal async void RefreshSources()
    {
        if (Active || !owner.Organizer.Available) return;
        var version = ++search;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var paths = await ArchiveSession.FindSourcesAsync(owner.Organizer, timeout.Token);
            if (version != search || Active) return;
            var current = Source.Text;
            var auto = string.IsNullOrWhiteSpace(current) || Source.SelectedIndex >= 0;
            Source.ItemsSource = paths;
            var index = Array.FindIndex(paths, s => s.Equals(current, StringComparison.OrdinalIgnoreCase));
            if (index >= 0) Source.SelectedIndex = index;
            else if (auto && paths.Length > 0) Source.SelectedIndex = 0;
            else Source.Text = auto ? "" : current;
        }
        catch (Exception ex) { if (version == search && !Active) owner.Warn("读取可移动设备失败 · " + ex.Message); }
    }

    private async void PickSource(object? sender, RoutedEventArgs e) => await PickAsync(Source);
    private async void PickDestination(object? sender, RoutedEventArgs e) => await PickAsync(Destination);
    private async void ChooseExisting(object? sender, RoutedEventArgs e) => await PickAsync(Existing);

    private async Task PickAsync(Control field)
    {
        try
        {
            var title = field == Source ? "选择素材来源" : field == Destination ? "选择归档位置" : "选择要评分的工作区";
            var paths = await ToolsPage.PickAsync(owner, title, field == Existing);
            if (paths.Length == 0) return;
            if (field == Source) Source.Text = paths[0];
            else if (field == Destination) Destination.Text = paths[0];
            else UseExisting(paths);
        }
        catch (Exception ex) { owner.Warn(ex.Message); }
    }

    internal void UseExisting(string[] paths)
    {
        owner.Warn("");
        Reset();
        existing = paths.Select(p => Path.TrimEndingDirectorySeparator(Path.GetFullPath(p)))
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(p => p.Length).ToArray();
        if (existing.Any(path => existing.Any(parent => path != parent &&
             path.StartsWith(Path.EndsInDirectorySeparator(parent) ? parent : parent + Path.DirectorySeparatorChar,
                 StringComparison.OrdinalIgnoreCase))))
        {
            existing = [];
            owner.Warn("所选工作区存在父子关系，请只选择其中一层目录。");
            return;
        }
        ListTitle.Text = "待评分目录";
        Summary.Text = $"{existing.Length} 个目录";
        Empty.IsVisible = false;
        Results.ItemsSource = existing.Select(path => new FolderResult(Guid.Empty, path, Outcome.Pending,
            "完整目录及子目录", DateTime.Now)).ToArray();
        Safety.Text = "仅更新 FGAesQ 工作区，不移动照片或写入原片元数据。";
        SetStatus("等待评分", "确认目录范围和评分参数后开始");
        SetStep(3);
        UpdateActions();
    }

    private void Reset()
    {
        batch = null;
        preview = null;
        rows = [];
        existing = [];
        finished = false;
        Rows.ItemsSource = Results.ItemsSource = null;
        Empty.IsVisible = true;
        EmptyLabel.Text = "等待分析素材";
        ListTitle.Text = "归档预览";
        Summary.Text = "";
        Safety.Text = "确认后移动原件，目标文件校验通过后才移除源文件。";
        SetStatus("准备就绪", "确认素材来源和归档位置后开始分析");
        SetStep(1);
        UpdateActions();
    }

    private void UpdateActions()
    {
        var busy = operation != null;
        var direct = existing.Length > 0;
        owner.LockTools(Active);
        Existing.IsVisible = !Active && !direct;
        Rule.IsVisible = !direct;
        PathSummary.IsVisible = !direct && (busy || finished || preview != null);
        ArchiveOptions.IsVisible = !direct && !PathSummary.IsVisible;
        NameSummary.Text = Settings.Manual ? "拍摄日期 + 手动标题" : "拍摄日期 + 本地 AI 标题";
        Score.IsVisible = !direct && !busy && !finished;
        ScoreOptions.IsVisible = !busy && !finished && Scoring;
        ScoreSummary.IsVisible = busy || finished;
        var device = new[] { "自动", "GPU", "CPU" }[Settings.Device];
        ScoreSummary.Text = Scoring ? $"独立评分   ·   {device}   ·   每张 {Settings.Passes} 次" : "本批次已关闭";
        ScoreHint.Text = direct ? "每个所选目录独立评分，按已有工作区复用匹配的结果。" :
            Scoring ? "每个归档目录独立评分，包含目录内已有照片。仅视频或 RAW 的批次跳过评分。" : "只移动和校验素材，稍后可从任务记录继续评分。";
        Rows.IsEnabled = !busy;
        Progress.IsVisible = busy;
        Secondary.IsVisible = busy || preview != null || direct || finished;
        Secondary.IsEnabled = operation?.IsCancellationRequested != true;
        Secondary.Content = busy ? "取消" : finished ? "新建任务" : "返回";
        Primary.IsVisible = !busy && (!finished || batch?.Scored.Length > 0);
        Primary.Content = finished ? "打开 FGAesQ 复核" : direct ? "开始评分" : preview == null ? "分析素材" :
            Scoring ? "确认移动并评分" : "确认移动";
    }

    private void SetStep(int step)
    {
        Border[] nodes = [Step1, Step2, Step3, Step4];
        for (var i = 0; i < nodes.Length; i++) nodes[i].Classes.Set("active", step == i + 1);
    }

    private void SetStatus(string status, string detail)
    {
        Status.Text = status;
        Detail.Text = detail;
    }
}
