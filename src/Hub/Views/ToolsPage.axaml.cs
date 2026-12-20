using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Photography.Hub.Dependencies;
using Photography.Hub.Storage;

namespace Photography.Hub.Views;

public sealed partial class ToolsPage : UserControl
{
    private MainWindow owner = null!;
    internal string ConfiguredOrganizer { get; private set; } = "";
    internal string ConfiguredRanker { get; private set; } = "";
    internal Installation Organizer => Installation.Locate(Installation.Organizer, ConfiguredOrganizer);
    internal Installation Ranker => Installation.Locate(Installation.Ranker, ConfiguredRanker);

    public ToolsPage() => InitializeComponent();

    internal void Configure(MainWindow window, Preferences settings)
    {
        owner = window;
        ConfiguredOrganizer = settings.Organizer;
        ConfiguredRanker = settings.Ranker;
        Display();
    }

    private void Display()
    {
        Inspect(Organizer, OrganizerPath, OrganizerInfo);
        Inspect(Ranker, RankerPath, RankerInfo);
    }

    private static void Inspect(Installation item, TextBox path, TextBlock info)
    {
        path.Text = item.DirectoryPath;
        info.Text = item.Details();
        info.Foreground = new SolidColorBrush(Color.Parse(item.Missing() == null ? "#09755B" : "#B54329"));
    }

    private async void Choose(object? sender, RoutedEventArgs e)
    {
        try
        {
            var paths = await PickAsync(owner, "选择包含命令行程序的 app 目录");
            if (paths.Length == 0) return;
            var isOrganizer = sender == ChangeOrganizer;
            var tool = new Installation(isOrganizer ? Installation.Organizer : Installation.Ranker, paths[0]);
            if (!tool.Available) throw new IOException($"目录中缺少 {Path.GetFileName(tool.Cli)} 或对应的 DLL");
            if (isOrganizer) ConfiguredOrganizer = paths[0];
            else ConfiguredRanker = paths[0];
            Refresh(sender, e);
        }
        catch (Exception ex) { owner.Warn(ex.Message); }
    }

    private void Refresh(object? sender, RoutedEventArgs e) => owner.Attempt(() =>
    {
        Display();
        owner.Save();
        owner.DependenciesChanged();
    });

    private void AutoLocate(object? sender, RoutedEventArgs e)
    {
        ConfiguredOrganizer = ConfiguredRanker = "";
        Refresh(sender, e);
    }

    internal static async Task<string[]> PickAsync(Window owner, string title, bool multiple = false)
    {
        var selected = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            { Title = title, AllowMultiple = multiple });
        return selected.Select(f => f.TryGetLocalPath()).OfType<string>().ToArray();
    }
}
