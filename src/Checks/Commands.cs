using Photography.Hub.Dependencies;
using Photography.Hub.Pipeline;

namespace Photography.Checks;

internal static partial class Program
{
    private static async Task CheckCommandsAsync(string root)
    {
        var organizer = Installation.Locate(Installation.Organizer);
        Expect(organizer.Available, "未找到归档程序，请先在同级目录或私有依赖目录中安装");
        var source = Directory.CreateDirectory(Path.Combine(root, "变动测试")).FullName;
        var file = Path.Combine(source, "a.jpg");
        File.WriteAllText(file, "first");
        var dest = Path.Combine(root, "变动目标");
        await using (var session = new ArchiveSession(organizer, source, dest, true, _ => { }))
        {
            var plan = await session.AnalyzeAsync(default);
            File.AppendAllText(file, "changed");
            Archived? outcome = null;
            await session.MoveAsync(plan, ["复核"], (_, r) => outcome = r, default);
            Expect(outcome is { Moved: 0, Errors.Length: 1 } && File.Exists(file), "应保护已变化的源文件");
            var item = FolderResult.FromArchive(Guid.NewGuid(), outcome!, plan.Groups[0], true);
            Expect(item.Failed && !item.Retry, "移动失败不应自动评分");
        }
        await using (var session = new ArchiveSession(organizer, source, dest, true, _ => { }))
        {
            var plan = await session.AnalyzeAsync(default);
            try
            {
                await session.MoveAsync(plan with { Id = Guid.NewGuid() }, ["无效"], (_, _) => { }, default);
                throw new InvalidOperationException("接受了无效预览编号");
            }
            catch (IOException) { Expect(File.Exists(file), "无效确认应保留文件"); }
        }
        var batch = new Batch(_ => { });
        batch.AddExisting(Path.Combine(root, "missing1"));
        batch.AddExisting(Path.Combine(root, "missing2"));
        await batch.ScoreAsync(new RankerClient(Installation.Locate(Installation.Ranker)),
            new(1, "auto"), (_, _, _, _) => { }, default);
        Expect(batch.Folders.All(f => f.Failed), "单个目录出错不应阻塞后续目录");
        Console.WriteLine("PASS 移动时重新校验、无效确认拦截、评分失败隔离");
    }
}
