using System.Runtime.InteropServices;
using System.Windows;

namespace DeskBox;

public partial class App : System.Windows.Application
{
    private Mutex? _mutex;
    private LayoutStore? _store;
    private Organizer? _organizer;
    private System.Windows.Forms.NotifyIcon? _tray;

    protected override void OnStartup(StartupEventArgs e)
    {
        if (e.Args.Any(a => a.Equals("--self-check", StringComparison.OrdinalIgnoreCase)))
        {
            AttachConsole(-1);
            Shutdown(SelfCheck.Run());
            return;
        }

        _mutex = new Mutex(true, "DeskBox.SingleInstance", out var created);
        if (!created)
        {
            System.Windows.MessageBox.Show("桌匣已经在运行。", "桌匣");
            Shutdown();
            return;
        }

        _store = new LayoutStore();
        _organizer = new Organizer(_store);
        _organizer.RecoverIconsIfNeeded();
        Autostart.Apply(_store.State.AutoStart);
        BuildTray();
        _organizer.StartWatching();
        if (_store.State.Organizing)
            _organizer.SetOrganizing(true);
        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _organizer?.Shutdown();
        if (_tray is not null)
        {
            _tray.Visible = false;
            _tray.Dispose();
        }
        _mutex?.ReleaseMutex();
        base.OnExit(e);
    }

    private void BuildTray()
    {
        _tray = new System.Windows.Forms.NotifyIcon
        {
            Text = "桌匣",
            Visible = true,
            Icon = LoadTrayIcon(),
        };
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("立即整理", null, (_, _) => _organizer?.SetOrganizing(true));
        menu.Items.Add("暂停整理", null, (_, _) =>
        {
            _organizer?.SetOrganizing(false);
            RefreshTrayChecks(menu);
        });
        menu.Items.Add("重新扫描", null, (_, _) =>
        {
            if (_organizer?.Organizing == true)
                _organizer.Refresh();
        });
        var autoStart = new System.Windows.Forms.ToolStripMenuItem("开机自启")
        {
            Checked = _store?.State.AutoStart == true,
            CheckOnClick = true,
        };
        autoStart.CheckedChanged += (_, _) =>
        {
            if (_store is null)
                return;
            _store.State.AutoStart = autoStart.Checked;
            Autostart.Apply(autoStart.Checked);
            _store.Save();
        };
        menu.Items.Add(autoStart);
        menu.Items.Add("退出", null, (_, _) => Shutdown());
        menu.Opening += (_, _) => RefreshTrayChecks(menu);
        _tray.ContextMenuStrip = menu;
        _tray.DoubleClick += (_, _) => _organizer?.SetOrganizing(true);
    }

    private void RefreshTrayChecks(System.Windows.Forms.ContextMenuStrip menu)
    {
        if (menu.Items[0] is System.Windows.Forms.ToolStripMenuItem start)
            start.Checked = _organizer?.Organizing == true;
        if (menu.Items[1] is System.Windows.Forms.ToolStripMenuItem pause)
            pause.Checked = _organizer?.Organizing != true;
    }

    private static System.Drawing.Icon LoadTrayIcon()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "deskbox.ico");
        return File.Exists(path) ? new System.Drawing.Icon(path) : System.Drawing.SystemIcons.Application;
    }

    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int dwProcessId);
}
