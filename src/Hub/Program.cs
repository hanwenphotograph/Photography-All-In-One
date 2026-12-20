using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Photography.Hub.Dependencies;
using Photography.Hub.Views;

namespace Photography.Hub;

public sealed class App : Application
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args is ["--check"]) return DependencyCheck.RunAsync().GetAwaiter().GetResult();
        using var instance = new Mutex(true, @"Local\Photography-All-In-One", out var first);
        if (!first) return 0;
        return AppBuilder.Configure<App>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
    }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow();
        base.OnFrameworkInitializationCompleted();
    }
}
