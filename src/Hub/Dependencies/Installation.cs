using System.Diagnostics;

namespace Photography.Hub.Dependencies;

internal sealed record Installation(string Name, string DirectoryPath)
{
    public const string Organizer = "Camera-Media-Organizer";
    public const string Ranker = "FGAesQ";
    public string Cli => Path.Combine(DirectoryPath, Name + ".Cli.exe");
    public string Desktop => Path.Combine(DirectoryPath, Name + ".exe");
    public string Root => Path.GetDirectoryName(DirectoryPath) ?? DirectoryPath;
    public string Version => File.Exists(Cli) ? FileVersionInfo.GetVersionInfo(Cli).FileVersion ?? "未知版本" : "未安装";
    public bool Available => File.Exists(Cli) && File.Exists(Path.Combine(DirectoryPath, Name + ".dll"));

    public static Installation Locate(string name, string? configured = null)
    {
        if (!string.IsNullOrWhiteSpace(configured)) return new(name, Path.TrimEndingDirectorySeparator(configured));
        var home = new DirectoryInfo(AppContext.BaseDirectory);
        while (home.Parent != null && home.Name != "app" &&
               !File.Exists(Path.Combine(home.FullName, "Photography-All-In-One.sln"))) home = home.Parent;
        var root = home.Name == "app" ? home.Parent!.FullName :
            home.Parent == null ? AppContext.BaseDirectory : home.FullName;
        var package = Path.Combine(root, ".photography", "dependencies", name, "app");
        var sibling = Path.GetFullPath(Path.Combine(root, "..", name, name == Organizer ? "bin/app" : "app"));
        return new(name, Directory.Exists(package) || !Directory.Exists(sibling) ? package : sibling);
    }

    public string? Missing()
    {
        if (!Available) return $"缺少 {Name} 的命令行程序，请在依赖管理中选择新版 app 目录。";
        if (!File.Exists(Desktop)) return $"缺少 {Name}.exe";
        if (Name == Ranker)
        {
            if (!File.Exists(Path.Combine(Root, "models", "FGAesQ.pt"))) return "缺少 models/FGAesQ.pt";
            if (!File.Exists(Path.Combine(DirectoryPath, "inference", "rank.py"))) return "缺少 inference/rank.py";
            var runtime = Path.Combine(Root, "runtime");
            try
            {
                if (!Directory.Exists(runtime) || !Directory.EnumerateDirectories(runtime, "cpython-*-windows-x86_64-none")
                        .Any(d => File.Exists(Path.Combine(d, "python.exe")))) return "缺少 FGAesQ 的 Python 运行环境";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return ex.Message; }
        }
        return null;
    }

    public string Details()
    {
        if (Missing() is { } error) return error;
        if (Name == Ranker) return $"v{Version}   ·   模型和 Python 运行环境就绪";
        var location = Environment.GetEnvironmentVariable("MEDIA_ORGANIZER_MODEL_DIR") ?? Path.Combine(Root, "local-model");
        string[] files = ["llama-server.exe", "Qwen3.5-9B-Q4_K_M.gguf", "Qwen3.5-9B-mmproj-BF16.gguf"];
        var model = files.All(f => File.Exists(Path.Combine(location, f))) ? "本地模型就绪" : "可使用 Ollama 或手动命名";
        return $"v{Version}   ·   {model}";
    }

    public void Launch()
    {
        if (!File.Exists(Desktop)) throw new FileNotFoundException($"找不到 {Desktop}");
        using var process = Process.Start(new ProcessStartInfo(Desktop) { WorkingDirectory = DirectoryPath });
    }
}
