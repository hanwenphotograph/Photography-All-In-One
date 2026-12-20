using System.Text.Json;
using Photography.Hub.Pipeline;

namespace Photography.Hub.Storage;

internal sealed record Preferences(string Organizer = "", string Ranker = "", string Destination = "",
    bool Manual = false, bool Score = true, int Passes = 3, int Device = 0);

internal sealed class HubData(string directory)
{
    public static HubData Local() => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Photography-All-In-One"));

    private readonly string preferences = Path.Combine(directory, "settings.json");
    private readonly string history = Path.Combine(directory, "history.json");
    public List<FolderResult> Results { get; } = Read<List<FolderResult>>(Path.Combine(directory, "history.json")) ?? [];

    public Preferences Load() => Read<Preferences>(preferences) ?? new();
    public void Save(Preferences settings) => Write(preferences, settings);

    public void Record(FolderResult item)
    {
        Results.RemoveAll(r => r.Batch == item.Batch && string.Equals(r.Folder, item.Folder, StringComparison.OrdinalIgnoreCase));
        Results.Insert(0, item);
        if (Results.Count > 500) Results.RemoveRange(500, Results.Count - 500);
        Write(history, Results);
    }

    private static T? Read<T>(string path) where T : class
    {
        try { return File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path)) : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    private static void Write<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(value));
        File.Move(temp, path, true);
    }
}
