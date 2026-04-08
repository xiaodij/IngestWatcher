using System.IO;
using System.Text.RegularExpressions;

namespace IngestWatcher;

public partial class WatcherService : IDisposable
{
    private readonly List<FileSystemWatcher> _ingestWatchers = new();
    private FileSystemWatcher? _rootWatcher;
    private string? _rootFolder;
    private bool _disposed;

    public event Action? StatusChanged;

    public bool IsWatching { get; private set; }
    public string? RootFolder => _rootFolder;

    public void SetRoot(string rootFolder)
    {
        Stop();
        _rootFolder = rootFolder;
        Logger.Log($"Root folder set to: {rootFolder}");
    }

    public void Start()
    {
        if (string.IsNullOrEmpty(_rootFolder) || !Directory.Exists(_rootFolder))
        {
            Logger.Log("Cannot start: root folder not set or does not exist");
            return;
        }

        Stop();
        IsWatching = true;

        // Find all "ingest" folders
        var ingestDirs = FindIngestFolders(_rootFolder);
        foreach (var dir in ingestDirs)
            AddIngestWatcher(dir);

        // Watch root for new directory creation
        _rootWatcher = new FileSystemWatcher(_rootFolder)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.DirectoryName
        };
        _rootWatcher.Created += OnDirectoryCreated;
        _rootWatcher.Renamed += OnDirectoryRenamed;
        _rootWatcher.EnableRaisingEvents = true;

        Logger.Log($"Started watching {ingestDirs.Count} ingest folder(s) under {_rootFolder}");
        StatusChanged?.Invoke();
    }

    public void Stop()
    {
        foreach (var w in _ingestWatchers)
            w.Dispose();
        _ingestWatchers.Clear();

        _rootWatcher?.Dispose();
        _rootWatcher = null;

        if (IsWatching)
        {
            IsWatching = false;
            Logger.Log("Stopped watching");
            StatusChanged?.Invoke();
        }
    }

    private List<string> FindIngestFolders(string root)
    {
        var results = new List<string>();
        try
        {
            foreach (var dir in Directory.EnumerateDirectories(root, "ingest", SearchOption.AllDirectories))
            {
                if (Path.GetFileName(dir).Equals("ingest", StringComparison.OrdinalIgnoreCase))
                    results.Add(dir);
            }
        }
        catch (Exception ex)
        {
            Logger.Log($"Error scanning for ingest folders: {ex.Message}");
        }
        return results;
    }

    private void AddIngestWatcher(string path)
    {
        if (_ingestWatchers.Any(w => w.Path.Equals(path, StringComparison.OrdinalIgnoreCase)))
            return;

        try
        {
            var watcher = new FileSystemWatcher(path)
            {
                IncludeSubdirectories = false,
                NotifyFilter = NotifyFilters.FileName
            };
            watcher.Created += OnFileCreated;
            watcher.EnableRaisingEvents = true;
            _ingestWatchers.Add(watcher);
            Logger.Log($"Watching ingest folder: {path}");
        }
        catch (Exception ex)
        {
            Logger.Log($"Error watching {path}: {ex.Message}");
        }
    }

    private void OnDirectoryCreated(object sender, FileSystemEventArgs e)
    {
        if (Path.GetFileName(e.FullPath).Equals("ingest", StringComparison.OrdinalIgnoreCase))
        {
            Logger.Log($"New ingest folder detected: {e.FullPath}");
            AddIngestWatcher(e.FullPath);
        }
    }

    private void OnDirectoryRenamed(object sender, RenamedEventArgs e)
    {
        if (Path.GetFileName(e.FullPath).Equals("ingest", StringComparison.OrdinalIgnoreCase))
        {
            Logger.Log($"Folder renamed to ingest: {e.FullPath}");
            AddIngestWatcher(e.FullPath);
        }
    }

    private async void OnFileCreated(object sender, FileSystemEventArgs e)
    {
        // Wait for file to finish writing
        await Task.Delay(500);

        try
        {
            if (!File.Exists(e.FullPath))
                return; // Already moved/deleted

            var dir = Path.GetDirectoryName(e.FullPath)!;
            var baseName = Path.GetFileNameWithoutExtension(e.FullPath);
            var ext = Path.GetExtension(e.FullPath);

            // Find the next available counter
            var counter = GetNextCounter(dir, baseName, ext);
            var newName = $"{baseName} ({counter}){ext}";
            var newPath = Path.Combine(dir, newName);

            // Retry loop in case of conflict
            for (int attempt = 0; attempt < 5; attempt++)
            {
                if (!File.Exists(e.FullPath))
                    return; // Source gone

                if (!File.Exists(newPath))
                {
                    File.Move(e.FullPath, newPath);
                    Logger.LogRename(dir, Path.GetFileName(e.FullPath), newName);
                    return;
                }

                counter++;
                newName = $"{baseName} ({counter}){ext}";
                newPath = Path.Combine(dir, newName);
            }
        }
        catch (FileNotFoundException) { } // File already handled
        catch (IOException) { } // Race condition, skip gracefully
        catch (Exception ex)
        {
            Logger.Log($"Error renaming {e.FullPath}: {ex.Message}");
        }
    }

    private static int GetNextCounter(string dir, string baseName, string ext)
    {
        // Look for existing files matching "baseName (N).ext"
        int maxCounter = 0;
        var pattern = CounterPattern();
        var escapedBase = Regex.Escape(baseName);
        var escapedExt = Regex.Escape(ext);
        var filePattern = new Regex($@"^{escapedBase} \((\d+)\){escapedExt}$", RegexOptions.IgnoreCase);

        try
        {
            foreach (var file in Directory.EnumerateFiles(dir))
            {
                var fileName = Path.GetFileName(file);
                var match = filePattern.Match(fileName);
                if (match.Success && int.TryParse(match.Groups[1].Value, out int n))
                {
                    if (n > maxCounter)
                        maxCounter = n;
                }
            }
        }
        catch { }

        return maxCounter + 1;
    }

    [GeneratedRegex(@"\((\d+)\)")]
    private static partial Regex CounterPattern();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
        GC.SuppressFinalize(this);
    }
}
