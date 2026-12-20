using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Photography.Hub;
using Photography.Hub.Pipeline;
using Photography.Hub.Storage;
using Photography.Hub.Views;

namespace Photography.Checks;

internal static partial class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        var root = Path.GetFullPath(Path.Combine("work", "checks " + Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(root);
        Console.WriteLine(root);
        CheckCommandsAsync(root).GetAwaiter().GetResult();
        AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions
            { UseHeadlessDrawing = false }).SetupWithoutStarting();
        var data = new HubData(Path.Combine(root, "state"));
        var window = new MainWindow(data);
        window.Show();
        var flow = window.Flow;
        Wait(() => Find<ComboBox>(flow, "Source").ItemsSource != null);
        Capture(window, root, "home");
        Click(window, "ToolsNav");
        Capture(window, root, "tools");
        Click(window, "FlowNav");

        var input = Directory.CreateDirectory(Path.Combine(root, "输入 样片")).FullName;
        var destination = Path.Combine(root, "输出");
        var image = Path.Combine(input, "DJI_20261208120000_0001.png");
        File.Copy("src/Hub/Assets/Hub.png", image);
        File.Copy(image, Path.Combine(input, "DJI_20261208120001_0002.png"));
        File.WriteAllBytes(Path.Combine(input, "DJI_20261209120000_0001.NEF"), [1, 2, 3]);
        Find<ComboBox>(flow, "Source").Text = input;
        Find<TextBox>(flow, "Destination").Text = destination;
        Find<ComboBox>(flow, "Naming").SelectedIndex = 1;
        Find<NumericUpDown>(flow, "Passes").Value = 1;
        Click(flow, "Primary");
        Wait(() => Find<Button>(flow, "Primary").IsVisible);
        Expect(flow.Active, "预览失败 · " + Find<TextBlock>(window, "Warning").Text);
        Click(flow, "Secondary");
        Wait(() => !flow.Active);
        Expect(File.Exists(image) && !Directory.Exists(destination), "预览取消必须保留源文件");
        Click(flow, "Primary");
        Wait(() => flow.Active && Find<Button>(flow, "Primary").IsVisible);
        Click(flow, "Primary");
        Expect(File.Exists(image) && Find<TextBlock>(window, "Warning").IsVisible, "空标题应拒绝执行");
        Render(window);
        var edits = flow.GetVisualDescendants().OfType<TextBox>()
            .Where(t => AutomationProperties.GetName(t) == "目录标题").ToArray();
        Expect(edits.Length == 2, "需显示两个拍摄日期");
        edits[0].Text = "海边 test";
        edits[1].Text = "原片";
        var score = args.Contains("--score");
        Find<ToggleSwitch>(flow, "Score").IsChecked = score;
        Capture(window, root, "preview");
        Click(flow, "Primary");
        Wait(() => !flow.Active);
        Capture(window, root, "results");
        var folder = Path.Combine(destination, "20261208-海边 test");
        Expect(File.Exists(Path.Combine(folder, Path.GetFileName(image))) && !File.Exists(image), "归档标题或移动失败");
        var saved = new HubData(Path.Combine(root, "state")).Results;
        Expect(saved.Count == 2 && saved.Any(f => f.Status == Outcome.Unsupported), "应跳过仅含 RAW 的目录");
        Expect(saved.Single(f => f.Folder == folder).Status == (score ? Outcome.Scored : Outcome.Archived),
            string.Join(", ", saved.Select(f => f.Summary)));
        if (score) Expect(File.Exists(Path.Combine(folder, ".fgaesq.json")), "评分工作区未保存");
        Click(window, "HistoryNav");
        Capture(window, root, "history");
        Click(window, "FlowNav");
        flow.UseExisting([folder, Path.Combine(folder, "nested")]);
        Expect(Find<TextBlock>(window, "Warning").IsVisible, "不应混用父子目录");
        flow.UseExisting([folder]);
        window.Width = window.MinWidth;
        window.Height = window.MinHeight;
        Capture(window, root, "existing");
        if (score)
        {
            Click(flow, "Primary");
            Wait(() => !flow.Active);
            Expect(data.Results[0].Ready, "再次对已有目录评分失败");
        }
        Click(flow, "Secondary");
        File.Copy("src/Hub/Assets/Hub.png", image);
        Click(flow, "Primary");
        Wait(() => flow.Active && Find<Button>(flow, "Primary").IsVisible);
        window.Close();
        Wait(() => !flow.Active && !window.IsVisible);
        Expect(File.Exists(image), "关闭预览时不应移动原文件");
        Console.WriteLine("PASS 预览、取消、编辑、归档、按格式分流、历史记录、已有目录、关闭时释放进程" + (score ? "、实际评分" : ""));
    }

    private static void Expect(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    private static T Find<T>(Control view, string name) where T : Control => view.FindControl<T>(name)!;

    private static void Click(Control view, string name)
    {
        var button = Find<Button>(view, name);
        Expect(button.IsEffectivelyEnabled && button.IsVisible, name + " 不可用");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    private static void Wait(Func<bool> condition)
    {
        var limit = DateTime.Now.AddMinutes(3);
        do
        {
            Dispatcher.UIThread.RunJobs();
            if (condition()) return;
            Thread.Sleep(30);
        } while (DateTime.Now < limit);
        throw new TimeoutException("未收到预期界面状态");
    }

    private static void Render(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick(3);
    }

    private static void Capture(Window window, string root, string name)
    {
        Render(window);
        using var frame = window.CaptureRenderedFrame() ?? throw new IOException("未获得渲染结果");
        frame.Save(Path.Combine(root, name + ".png"));
    }
}
