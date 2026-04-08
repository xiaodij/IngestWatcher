using System.Text.Json;

namespace IngestWatcher;

public class Config
{
    public string? RootFolder { get; set; }
    public bool IsWatching { get; set; } = true;

    private static readonly string AppDataDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "IngestWatcher");

    private static readonly string ConfigPath = Path.Combine(AppDataDir, "config.json");

    public static Config Load()
    {
        Directory.CreateDirectory(AppDataDir);
        if (!File.Exists(ConfigPath))
            return new Config();

        try
        {
            var json = File.ReadAllText(ConfigPath);
            return JsonSerializer.Deserialize<Config>(json) ?? new Config();
        }
        catch
        {
            return new Config();
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(AppDataDir);
        var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(ConfigPath, json);
    }
}
