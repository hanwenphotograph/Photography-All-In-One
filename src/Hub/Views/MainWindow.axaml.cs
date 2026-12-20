using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Photography.Hub.Dependencies;
using Photography.Hub.Storage;

namespace Photography.Hub.Views;

public sealed partial class MainWindow : Window
{
    private readonly ToolsPage tools = new();
    private readonly HistoryPage history = new();
    internal FlowPage Flow { get; } = new();
    internal HubData Data { get; }
    internal Installation Organizer => tools.Organizer;
    internal Installation Ranker => tools.Ranker;
    private bool exiting;

    public MainWindow() : this(HubData.Local()) { }

    internal MainWindow(HubData data)
    {
        Data = data;
        InitializeComponent();
        var saved = Data.Load();
        history.Owner = this;
        tools.Configure(this, saved);
        Flow.Configure(this, saved);
        ShowPage(Flow);
        Opened += (_, _) => DependenciesChanged();
    }

    internal void DependenciesChanged()
    {
        var count = new[] { Organizer, Ranker }.Count(i => i.Missing() == null);
        ReadyLabel.Text = count == 2 ? "两项依赖已就绪" : $"依赖就绪   {count} / 2";
        ReadyDot.Fill = new SolidColorBrush(Color.Parse(count == 2 ? "#7EE7C8" : "#F4BB68"));
        Flow.RefreshSources();
    }

    internal void Save() => Data.Save(Flow.Settings with
    {
        Organizer = tools.ConfiguredOrganizer, Ranker = tools.ConfiguredRanker
    });

    private void Navigate(object? sender, RoutedEventArgs e) =>
        ShowPage(sender == FlowNav ? Flow : sender == ToolsNav ? tools : history);

    private void ShowPage(UserControl page)
    {
        Warn("");
        if (page == history) history.Refresh();
        FlowNav.Classes.Set("active", page == Flow);
        HistoryNav.Classes.Set("active", page == history);
        ToolsNav.Classes.Set("active", page == tools);
        PageHost.Content = page;
    }

    internal void LockTools(bool locked)
    {
        ToolsNav.IsEnabled = OrganizerLink.IsEnabled = RankerLink.IsEnabled = !locked;
        HistoryNav.IsEnabled = !locked;
    }

    internal void LoadFolder(string path)
    {
        ShowPage(Flow);
        Flow.UseExisting([path]);
    }

    internal void Warn(string text)
    {
        Warning.Text = text;
        Warning.IsVisible = !string.IsNullOrEmpty(text);
    }

    internal void Attempt(Action action)
    {
        try { Warn(""); action(); }
        catch (Exception ex) { Warn(ex.Message); }
    }

    private void LaunchOrganizer(object? sender, RoutedEventArgs e) => Attempt(Organizer.Launch);
    private void LaunchRanker(object? sender, RoutedEventArgs e) => Attempt(Ranker.Launch);

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (!exiting && Flow.Active)
        {
            e.Cancel = true;
            Flow.StopForExit(() => { exiting = true; Close(); });
        }
        base.OnClosing(e);
    }
}
