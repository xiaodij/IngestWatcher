using IngestWatcher;

namespace IngestWatcher;

static class Program
{
    [STAThread]
    static void Main()
    {
        // Prevent multiple instances
        using var mutex = new Mutex(true, "IngestWatcher_SingleInstance", out bool isNew);
        if (!isNew)
        {
            MessageBox.Show("IngestWatcher is already running.", "IngestWatcher",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetHighDpiMode(HighDpiMode.SystemAware);

        Logger.Init();
        Logger.Log("IngestWatcher started");

        Application.Run(new TrayApplication());

        Logger.Log("IngestWatcher exiting");
    }
}
