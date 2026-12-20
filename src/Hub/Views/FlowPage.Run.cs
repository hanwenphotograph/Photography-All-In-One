using Avalonia.Interactivity;
using Avalonia.Threading;
using Photography.Hub.Dependencies;
using Photography.Hub.Pipeline;

namespace Photography.Hub.Views;

public sealed partial class FlowPage
{
    private async void Advance(object? sender, RoutedEventArgs e)
    {
        if (operation != null) return;
        owner.Warn("");
        try
        {
            var ranker = new RankerClient(owner.Ranker);
            if (finished)
            {
                if (batch?.Scored.Length > 0) await ranker.OpenAsync(batch.Scored, true);
                return;
            }

            if (preview == null && existing.Length == 0)
            {
                var source = Source.Text?.Trim() ?? "";
                var destination = Settings.Destination;
                if (!Path.IsPathFullyQualified(source) || !Path.IsPathFullyQualified(destination))
                    throw new ArgumentException("请为来源和归档位置填写完整路径。");
                if (owner.Organizer.Missing() is { } message) throw new IOException(message);
                owner.Save();
                await RunAsync(token => AnalyzeAsync(source, destination, token));
                return;
            }

            var titles = rows.Select(row => row.Validate()).ToArray();
            if (Scoring && (preview == null || preview.Groups.Any(RankerClient.CanScore))
                && owner.Ranker.Missing() is { } missing) throw new IOException(missing + "，也可以关闭自动评分。");
            owner.Save();
            await RunAsync(token => ProcessAsync(titles, ranker, token));
        }
        catch (Exception ex) { owner.Warn(ex.Message); }
    }

    private async Task AnalyzeAsync(string source, string destination, CancellationToken token)
    {
        SetStatus("分析素材", "正在启动 Camera-Media-Organizer");
        EmptyLabel.Text = "正在分析素材";
        session = new(owner.Organizer, source, destination, Settings.Manual, OnTransfer);
        var result = await session.AnalyzeAsync(token);
        token.ThrowIfCancellationRequested();
        if (result.Groups.Length == 0)
        {
            await EndSessionAsync();
            EmptyLabel.Text = "没有找到支持的素材";
            SetStatus("未找到素材", "请检查来源目录");
            return;
        }
        preview = result;
        rows = preview.Groups.Select(g => new ReviewRow(g)).ToArray();
        foreach (var row in rows) row.PropertyChanged += (_, _) => owner.Warn("");
        Empty.IsVisible = false;
        Rows.ItemsSource = rows;
        Summary.Text = $"{rows.Length} 天 · {preview.Groups.Sum(g => g.PhotoCount + g.VideoCount)} 项素材";
        SetStep(2);
        SetStatus("请复核日期和目录标题", $"确认后移动到 {result.Destination}");
    }

    private async Task ProcessAsync(string[] titles, RankerClient ranker, CancellationToken token)
    {
        batch = new Batch(item =>
        {
            owner.Data.Record(item);
            Results.ItemsSource = batch!.Folders.ToArray();
        });
        Rows.ItemsSource = null;
        ListTitle.Text = "处理结果";
        if (preview != null)
        {
            SetStatus("正在归档", preview.Destination);
            await session!.MoveAsync(preview, titles, (index, result) =>
                batch.AddArchive(result, preview.Groups[index], Scoring), token);
            await EndSessionAsync();
        }
        else foreach (var path in existing) batch.AddExisting(path);

        if (Scoring)
        {
            var settings = new ScoreSettings(Settings.Passes, new[] { "auto", "cuda", "cpu" }[Settings.Device]);
            await batch.ScoreAsync(ranker, settings, (index, count, name, detail) =>
            {
                SetStep(3);
                Progress.IsIndeterminate = true;
                SetStatus($"正在评分  {index}/{count}  ·  {name}", detail);
            }, token);
        }
        Finish(batch.Folders.Any(r => r.Failed) ? "处理结束，有目录需要检查" : "处理完成");
    }

    private void Finish(string label)
    {
        finished = true;
        var ready = batch!.Scored.Length > 0;
        if (ready) SetStep(4);
        Summary.Text = $"{batch.Folders.Count} 个目录";
        SetStatus(label, batch.Summary);
        Safety.Text = ready ? "打开复核会载入本批已评分目录。挑选和清理操作由你在 FGAesQ 中确认。" :
            "在任务记录中可查看归档目录或继续评分。";
    }

    private void OnTransfer(Transfer item)
    {
        if (operation?.IsCancellationRequested != false) return;
        var phase = item.Phase switch
        {
            "Scanning" => "查找素材", "Metadata" => "读取拍摄信息", "Naming" => "生成目录标题",
            _ => $"移动与校验  {(batch?.Folders.Count ?? 0) + 1}/{preview?.Groups.Length}"
        };
        SetStatus(phase, item.Detail + (item.Total > 0 ? $"   {item.Completed}/{item.Total}" : ""));
        Progress.IsIndeterminate = item.Total is null or 0;
        Progress.Value = item.TotalBytes > 0 ? 100d * item.ProcessedBytes / item.TotalBytes :
            item.Total > 0 ? 100d * item.Completed / item.Total.Value : 0;
    }

    private async Task RunAsync(Func<CancellationToken, Task> action)
    {
        using var stop = operation = new CancellationTokenSource();
        Progress.IsIndeterminate = true;
        UpdateActions();
        try { await action(stop.Token); }
        catch (Exception ex)
        {
            await EndSessionAsync();
            var status = stop.IsCancellationRequested ? "已取消" : "处理失败";
            var detail = stop.IsCancellationRequested
                ? batch?.Folders.Count > 0 ? "已完成的结果会保留。可在任务记录中继续评分，或重新分析剩余素材。" : "可重新分析剩余素材。"
                : ex.Message;
            if (batch?.Folders.Count > 0) Finish(status);
            else Reset();
            SetStatus(status, detail);
            if (!stop.IsCancellationRequested) owner.Warn(ex.Message);
        }
        finally
        {
            operation = null;
            UpdateActions();
            if (exit != null)
            {
                await EndSessionAsync();
                Dispatcher.UIThread.Post(exit);
            }
        }
    }

    private async Task EndSessionAsync()
    {
        if (session == null) return;
        await session.DisposeAsync();
        session = null;
        preview = null;
    }

    private async void Back(object? sender, RoutedEventArgs e)
    {
        if (operation != null)
        {
            Secondary.IsEnabled = false;
            SetStatus("正在停止", "正在等待当前操作安全结束");
            operation.Cancel();
            return;
        }
        owner.Warn("");
        if (session != null) await RunAsync(_ => EndSessionAsync());
        Reset();
    }

    internal void StopForExit(Action close)
    {
        if (exit != null) return;
        exit = close;
        Back(null, new RoutedEventArgs());
    }
}
