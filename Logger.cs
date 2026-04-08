namespace IngestWatcher;

public static class Logger
{
    private static readonly string AppDataDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "IngestWatcher");

    public static readonly string LogPath = Path.Combine(AppDataDir, "log.txt");

    private const int MaxLines = 10_000;
    private static readonly object Lock = new();

    public static void Init()
    {
        Directory.CreateDirectory(AppDataDir);
        TruncateIfNeeded();
    }

    public static void Log(string message)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {message}";
        lock (Lock)
        {
            try
            {
                File.AppendAllText(LogPath, line + Environment.NewLine);
            }
            catch { }
        }
    }

    public static void LogRename(string folder, string originalName, string newName)
    {
        Log($"RENAME  \"{originalName}\" -> \"{newName}\"  in {folder}");
    }

    private static void TruncateIfNeeded()
    {
        try
        {
            if (!File.Exists(LogPath)) return;
            var lines = File.ReadAllLines(LogPath);
            if (lines.Length <= MaxLines) return;
            var trimmed = lines.Skip(lines.Length - MaxLines).ToArray();
            File.WriteAllLines(LogPath, trimmed);
        }
        catch { }
    }
}
