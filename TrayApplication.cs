using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace IngestWatcher;

public class TrayApplication : ApplicationContext
{
    private readonly NotifyIcon _trayIcon;
    private readonly WatcherService _watcher;
    private readonly Config _config;
    private readonly Icon _greenIcon;
    private readonly Icon _greyIcon;

    private ToolStripMenuItem _statusItem = null!;
    private ToolStripMenuItem _toggleItem = null!;
    private ToolStripMenuItem _startupItem = null!;

    private const string RegistryKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string AppName = "IngestWatcher";

    public TrayApplication()
    {
        _greenIcon = CreateCircleIcon(Color.LimeGreen);
        _greyIcon = CreateCircleIcon(Color.Gray);

        _config = Config.Load();
        _watcher = new WatcherService();
        _watcher.StatusChanged += OnWatcherStatusChanged;

        _trayIcon = new NotifyIcon
        {
            Icon = _greyIcon,
            Text = AppName,
            Visible = true,
            ContextMenuStrip = BuildContextMenu()
        };

        _trayIcon.MouseClick += OnTrayClick;

        // Start watching if configured
        if (!string.IsNullOrEmpty(_config.RootFolder) && Directory.Exists(_config.RootFolder))
        {
            _watcher.SetRoot(_config.RootFolder);
            if (_config.IsWatching)
                _watcher.Start();
        }

        UpdateUI();
    }

    private ContextMenuStrip BuildContextMenu()
    {
        var menu = new ContextMenuStrip();

        _statusItem = new ToolStripMenuItem("Status: Not configured") { Enabled = false };
        menu.Items.Add(_statusItem);
        menu.Items.Add(new ToolStripSeparator());

        _toggleItem = new ToolStripMenuItem("Start Watching", null, (_, _) => ToggleWatching());
        menu.Items.Add(_toggleItem);

        menu.Items.Add(new ToolStripMenuItem("Change Root Folder...", null, (_, _) => ChangeRootFolder()));
        menu.Items.Add(new ToolStripMenuItem("Open Log", null, (_, _) => OpenLog()));

        menu.Items.Add(new ToolStripSeparator());

        _startupItem = new ToolStripMenuItem("Start with Windows", null, (_, _) => ToggleStartup())
        {
            CheckOnClick = false,
            Checked = IsStartupEnabled()
        };
        menu.Items.Add(_startupItem);

        menu.Items.Add(new ToolStripMenuItem("Exit", null, (_, _) => ExitApp()));

        return menu;
    }

    private void OnTrayClick(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
            ToggleWatching();
        else if (e.Button == MouseButtons.Right)
            ShowContextMenu();
    }

    private void ShowContextMenu()
    {
        // On Windows 11, ContextMenuStrip doesn't always show automatically.
        // Use reflection to call the private ShowContextMenu method on NotifyIcon.
        var mi = typeof(NotifyIcon).GetMethod("ShowContextMenu",
            BindingFlags.Instance | BindingFlags.NonPublic);
        mi?.Invoke(_trayIcon, null);
    }

    private void ToggleWatching()
    {
        if (string.IsNullOrEmpty(_config.RootFolder))
        {
            ChangeRootFolder();
            return;
        }

        if (_watcher.IsWatching)
        {
            _watcher.Stop();
            _config.IsWatching = false;
        }
        else
        {
            _watcher.SetRoot(_config.RootFolder);
            _watcher.Start();
            _config.IsWatching = true;
        }

        _config.Save();
        UpdateUI();
    }

    private void ChangeRootFolder()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Select root folder to scan for 'ingest' subfolders",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false
        };

        if (!string.IsNullOrEmpty(_config.RootFolder))
            dialog.SelectedPath = _config.RootFolder;

        if (dialog.ShowDialog() == DialogResult.OK)
        {
            _watcher.Stop();
            _config.RootFolder = dialog.SelectedPath;
            _config.IsWatching = true;
            _config.Save();

            _watcher.SetRoot(_config.RootFolder);
            _watcher.Start();
            UpdateUI();
        }
    }

    private void OpenLog()
    {
        if (!File.Exists(Logger.LogPath))
            File.WriteAllText(Logger.LogPath, "");

        Process.Start(new ProcessStartInfo
        {
            FileName = "notepad.exe",
            Arguments = $"\"{Logger.LogPath}\"",
            UseShellExecute = true
        });
    }

    private void ToggleStartup()
    {
        if (IsStartupEnabled())
            RemoveFromStartup();
        else
            AddToStartup();

        _startupItem.Checked = IsStartupEnabled();
    }

    private static bool IsStartupEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RegistryKey, false);
        return key?.GetValue(AppName) != null;
    }

    private static void AddToStartup()
    {
        try
        {
            var exePath = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
            if (exePath == null) return;

            using var key = Registry.CurrentUser.OpenSubKey(RegistryKey, true);
            key?.SetValue(AppName, $"\"{exePath}\"");
            Logger.Log("Added to Windows startup");
        }
        catch (Exception ex)
        {
            Logger.Log($"Failed to add to startup: {ex.Message}");
        }
    }

    private static void RemoveFromStartup()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryKey, true);
            key?.DeleteValue(AppName, false);
            Logger.Log("Removed from Windows startup");
        }
        catch (Exception ex)
        {
            Logger.Log($"Failed to remove from startup: {ex.Message}");
        }
    }

    private void OnWatcherStatusChanged()
    {
        if (_trayIcon.ContextMenuStrip?.InvokeRequired == true)
            _trayIcon.ContextMenuStrip.Invoke(UpdateUI);
        else
            UpdateUI();
    }

    private void UpdateUI()
    {
        if (_watcher.IsWatching)
        {
            _trayIcon.Icon = _greenIcon;
            _statusItem.Text = $"Status: Watching {_config.RootFolder}";
            _toggleItem.Text = "Pause Watching";
            _trayIcon.Text = $"IngestWatcher - Watching";
        }
        else
        {
            _trayIcon.Icon = _greyIcon;
            if (string.IsNullOrEmpty(_config.RootFolder))
                _statusItem.Text = "Status: Not configured";
            else
                _statusItem.Text = "Status: Paused";
            _toggleItem.Text = "Start Watching";
            _trayIcon.Text = "IngestWatcher - Paused";
        }
    }

    private void ExitApp()
    {
        _watcher.Stop();
        _watcher.Dispose();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _greenIcon.Dispose();
        _greyIcon.Dispose();
        Application.Exit();
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private static Icon CreateCircleIcon(Color color)
    {
        const int size = 32;
        using var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);
        using var brush = new SolidBrush(color);
        g.FillEllipse(brush, 1, 1, size - 2, size - 2);
        using var pen = new Pen(Color.FromArgb(100, 0, 0, 0), 1.5f);
        g.DrawEllipse(pen, 1, 1, size - 3, size - 3);

        // Clone the icon so it survives bitmap disposal
        var hIcon = bmp.GetHicon();
        var tempIcon = Icon.FromHandle(hIcon);
        var icon = (Icon)tempIcon.Clone();
        tempIcon.Dispose();
        DestroyIcon(hIcon);
        return icon;
    }
}
