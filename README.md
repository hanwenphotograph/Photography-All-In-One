# Photography-All-In-One

[简体中文](README_CN.md)

A Windows x64 desktop hub for importing camera media, scoring photos and reviewing similar shots. Camera-Media-Organizer and FGAesQ remain separate installations. The hub invokes their command-line interfaces and can open either desktop application from the sidebar.

## Run a batch

1. Open `app\Photography-All-In-One.exe`. Check both programs on the **Dependencies** page (依赖管理).
2. Choose the source and archive destination. Select local AI naming or manual titles. **Analyze** (分析素材) produces a preview without moving files.
3. Check the dates, warnings and titles. **Confirm move and score** (确认移动并评分) moves the originals into `yyyymmdd-title` folders. The organizer verifies each destination before removing its source. Turning scoring off allows an archive-only run.
4. Each successfully archived folder containing a supported photo becomes an independent FGAesQ workspace. Scoring covers the **whole folder, including existing files and subfolders**. The hub uses single-photo mode, automatic device selection and three passes by default. Matching prior results can be reused. Video-only, RAW-only and failed archive groups bypass scoring.
5. Open FGAesQ for a joint review of the scored folders. The hub never selects keepers, recycles photos or writes ratings into originals.

Use **Score existing folders** (为已有目录评分) for one or more non-overlapping directories. **History** (任务记录) offers per-folder review and retry. Results are stored in each workspace's `.fgaesq.json`. Settings and up to 500 recent folder records are stored under `%LOCALAPPDATA%\Photography-All-In-One`.

Closing the hub requests cancellation. Already verified moves and saved scores remain. Reanalyze the remaining source files after an interrupted transfer. A partially transferred folder can be scored separately after checking it. There is no background service.

## Dependencies

The hub ZIP contains the Windows application and its .NET runtime. Install the two tools, their models and supporting runtimes separately. A manually selected `app` directory takes priority. Otherwise, the hub checks the following locations relative to the project root (the parent of `app`).

| Tool | Private installation | Sibling installation |
| --- | --- | --- |
| Camera-Media-Organizer | `.photography/dependencies/Camera-Media-Organizer/app` | `../Camera-Media-Organizer/bin/app` |
| FGAesQ | `.photography/dependencies/FGAesQ/app` | `../FGAesQ/app` |

- Camera-Media-Organizer needs `Camera-Media-Organizer.Cli.exe` with protocol 1, FFmpeg and ffprobe. ExifTool provides more metadata. For local AI naming keep `local-model` beside its `app` folder or set `MEDIA_ORGANIZER_MODEL_DIR`. Manual titles work without model inference.
- FGAesQ needs desktop and CLI launchers supporting `score --json` and `open --review --list`. Keep `app/inference`, `runtime` and `models/FGAesQ.pt` in the original package layout. Supported scoring formats are JPEG, PNG, WebP, BMP and TIFF.
- Use trusted installations. The hub resolves absolute executable paths without searching PATH for either application. Replacing either installation does not require rebuilding the hub.

## Build and verify

Run from the repository root using .NET 8 on Windows.

```powershell
dotnet build -c Release
dotnet run --project src/Checks -c Release
dotnet run --project src/Checks -c Release -- --score
dotnet publish -c Release
.\app\Photography-All-In-One.exe --check | Out-String
```

Checks use temporary data in `work` and render the UI headlessly. They require the organizer in an automatic discovery location. The optional scoring test additionally requires a working FGAesQ installation. The published `--check` command probes both CLI interfaces without opening windows or running model inference. JSON reports readiness and exit code 0 indicates success. Publishing updates `app` and writes a timestamped ZIP in `bin/Release-Archives`.
