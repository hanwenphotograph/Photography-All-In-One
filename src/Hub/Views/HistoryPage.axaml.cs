using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Photography.Hub.Dependencies;
using Photography.Hub.Pipeline;

namespace Photography.Hub.Views;

public sealed partial class HistoryPage : UserControl
{
    internal MainWindow Owner { get; set; } = null!;
    public HistoryPage() => InitializeComponent();

    internal void Refresh()
    {
        Items.ItemsSource = Owner.Data.Results.ToArray();
        Empty.IsVisible = Owner.Data.Results.Count == 0;
    }

    private static string Folder(object? sender)
    {
        var item = (FolderResult)((Button)sender!).DataContext!;
        if (!Directory.Exists(item.Folder)) throw new DirectoryNotFoundException($"找不到目录 {item.Folder}");
        return item.Folder;
    }

    private void ShowFolder(object? sender, RoutedEventArgs e) => Owner.Attempt(() =>
    {
        using var process = Process.Start(new ProcessStartInfo(Folder(sender)) { UseShellExecute = true });
    });

    private void Retry(object? sender, RoutedEventArgs e) => Owner.Attempt(() => Owner.LoadFolder(Folder(sender)));

    private async void Review(object? sender, RoutedEventArgs e)
    {
        try { await new RankerClient(Owner.Ranker).OpenAsync([Folder(sender)], true); }
        catch (Exception ex) { Owner.Warn(ex.Message); }
    }
}
