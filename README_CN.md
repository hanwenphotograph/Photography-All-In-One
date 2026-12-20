# Photography-All-In-One

[English](README.md)

Windows x64 摄影工作台，连接存储卡导入、素材归档、照片评分和相似照片复核。Camera-Media-Organizer 与 FGAesQ 独立安装，Hub 通过各自的命令行接口调度。侧栏也能单独打开两个桌面程序。

## 使用流程

1. 打开 `app\Photography-All-In-One.exe`，在 **依赖管理** 确认两个程序的路径和版本。
2. 选择素材来源和归档位置，选择本地 AI 标题或手动标题。点击 **分析素材** 只生成预览。
3. 核对日期、提示和标题。点击 **确认移动并评分** 后，归档程序按 `yyyymmdd-标题` 建立目录，校验目标文件后才移除对应源文件。关闭评分开关即可仅归档。
4. 每个成功归档且含支持格式照片的目录都会成为独立的 FGAesQ 工作区。评分覆盖**整个目录，包括原有照片和子目录**。默认使用独立评分、自动选择设备、每张评三次，匹配的已有结果会复用。仅视频、仅 RAW 或移动出错的分组跳过评分。
5. 点击 **打开 FGAesQ 复核**，在一个窗口中载入本批已评分目录。Hub 不自动挑选、回收照片或修改原片分级。

**为已有目录评分** 可直接选择一个或多个互不嵌套的目录。**任务记录** 支持按目录复核或继续评分。评分结果保存在各工作区的 `.fgaesq.json`。本机设置和最近 500 条目录处理记录存放在 `%LOCALAPPDATA%\Photography-All-In-One`。

关闭 Hub 时会请求取消，已完成的移动和已保存的评分会保留。传输中断后请重新分析来源目录中的剩余文件，部分完成的归档目录可在检查后单独评分。关闭窗口后没有常驻后台服务。

## 依赖管理

Hub 的 ZIP 包含 Windows 程序及其 .NET 运行时。两个工具、模型和配套运行环境独立安装。手动选择的 `app` 目录优先。自动查找使用以下相对于项目根目录（`app` 的上级目录）的位置。

| 工具 | 优先查找的私有安装 | 同级项目安装 |
| --- | --- | --- |
| Camera-Media-Organizer | `.photography/dependencies/Camera-Media-Organizer/app` | `../Camera-Media-Organizer/bin/app` |
| FGAesQ | `.photography/dependencies/FGAesQ/app` | `../FGAesQ/app` |

- Camera-Media-Organizer 需包含协议版本 1 的 `Camera-Media-Organizer.Cli.exe`。PATH 中应有 FFmpeg 和 ffprobe，安装 ExifTool 可读取更多元数据。使用本地视觉模型时，把 `local-model` 放在归档程序的 `app` 旁，或设置 `MEDIA_ORGANIZER_MODEL_DIR`。手动标题无需启动模型。
- FGAesQ 需有桌面程序和支持 `score --json`、`open --review --list` 的命令行程序。按原有布局保留 `app/inference`、`runtime` 和 `models/FGAesQ.pt`。可评分格式包括 JPEG、PNG、WebP、BMP 和 TIFF。
- 请选择可信的安装目录。Hub 按绝对路径调用两个子程序，不从 PATH 查找它们。子程序可独立更新，更新后无需重新构建 Hub。

## 构建与验证

在 Windows 上安装 .NET 8 SDK，从项目根目录执行以下命令。

```powershell
dotnet build -c Release
dotnet run --project src/Checks -c Release
dotnet run --project src/Checks -c Release -- --score
dotnet publish -c Release
.\app\Photography-All-In-One.exe --check | Out-String
```

测试在 `work` 下创建临时样片，通过无头渲染检查窗口。需要将归档工具安装在可自动查找的位置。加 `--score` 还会调用本机 FGAesQ 做实际评分。发布版 `--check` 在后台探测两个命令行接口，输出 JSON，不启动模型或桌面窗口。退出码 0 表示检查通过。每次发布更新 `app`，同时在 `bin/Release-Archives` 生成带时间戳的 ZIP。
