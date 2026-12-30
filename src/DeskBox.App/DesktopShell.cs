using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace DeskBox;

internal static class DesktopShell
{
    public static void SendToDesktop(Window window)
    {
        // Top-level fences stay on the desktop. App focus hides them so they do not cover other windows.
    }

    public static void MoveOnDesktop(Window window, int dipX, int dipY)
    {
        window.Left = dipX;
        window.Top = dipY;
    }

    public static void KeepAboveDesktop(Window window, bool above)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
            return;
        SetWindowPos(hwnd, above ? HwndTopmost : HwndNoTopmost, 0, 0, 0, 0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    public static void GetScreenRect(Window window, out int left, out int top, out int width, out int height)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        GetWindowRect(hwnd, out var rect);
        var scale = DpiScale(window);
        left = (int)Math.Round(rect.Left / scale);
        top = (int)Math.Round(rect.Top / scale);
        width = (int)Math.Round((rect.Right - rect.Left) / scale);
        height = (int)Math.Round((rect.Bottom - rect.Top) / scale);
    }

    public static bool SetDesktopIconsVisible(bool visible)
    {
        var list = FindDesktopListView();
        if (list == IntPtr.Zero)
            return false;
        ShowWindow(list, visible ? SW_SHOW : SW_HIDE);
        return true;
    }

    private static void AttachToDesktop(Window window, IntPtr hwnd)
    {
        var wallpaper = FindWallpaperWorkerW();
        if (wallpaper == IntPtr.Zero)
            return;
        if (GetParent(hwnd) == wallpaper)
            return;

        GetWindowRect(hwnd, out var rect);
        var style = GetWindowLong(hwnd, GWL_STYLE);
        SetWindowLong(hwnd, GWL_STYLE, (style | WS_CHILD) & ~WS_POPUP);
        SetParent(hwnd, wallpaper);
        var pt = new POINT { X = rect.Left, Y = rect.Top };
        ScreenToClient(wallpaper, ref pt);
        SetWindowPos(hwnd, IntPtr.Zero, pt.X, pt.Y, rect.Right - rect.Left, rect.Bottom - rect.Top,
            SWP_NOZORDER | SWP_SHOWWINDOW | SWP_NOACTIVATE);
    }

    public static void RefreshDesktop(bool keepIconsHidden)
    {
        var list = FindDesktopListView();
        if (list == IntPtr.Zero)
            return;
        // Hidden fences can leave pixels behind until the desktop list repaints.
        ShowWindow(list, SW_SHOW);
        const uint redraw = RDW_INVALIDATE | RDW_ERASE | RDW_FRAME | RDW_ALLCHILDREN | RDW_UPDATENOW;
        RedrawWindow(list, IntPtr.Zero, IntPtr.Zero, redraw);
        var parent = GetParent(list);
        if (parent != IntPtr.Zero)
            RedrawWindow(parent, IntPtr.Zero, IntPtr.Zero, redraw);
        if (keepIconsHidden)
            ShowWindow(list, SW_HIDE);
    }

    public static bool ShouldShowFences()
    {
        var fg = GetForegroundWindow();
        if (fg == IntPtr.Zero)
            return true;
        GetWindowThreadProcessId(fg, out var pid);
        if (pid == (uint)Environment.ProcessId)
            return true;
        var name = new System.Text.StringBuilder(64);
        GetClassName(fg, name, name.Capacity);
        var cls = name.ToString();
        return cls is "Progman" or "WorkerW" or "Shell_TrayWnd";
    }

    private static IntPtr FindWallpaperWorkerW()
    {
        var progman = FindWindow("Progman", "Program Manager");
        if (progman != IntPtr.Zero)
            SendMessageTimeout(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, 0, 1000, out _);

        var iconHost = IntPtr.Zero;
        var worker = IntPtr.Zero;
        do
        {
            worker = FindWindowEx(IntPtr.Zero, worker, "WorkerW", null);
            if (worker != IntPtr.Zero && IsWindowVisible(worker) &&
                FindWindowEx(worker, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
            {
                iconHost = worker;
                break;
            }
        } while (worker != IntPtr.Zero);

        if (iconHost == IntPtr.Zero)
            return IntPtr.Zero;

        var next = FindWindowEx(IntPtr.Zero, iconHost, "WorkerW", null);
        return next != IntPtr.Zero && IsWindowVisible(next) ? next : IntPtr.Zero;
    }

    private static IntPtr FindDesktopListView()
    {
        var progman = FindWindow("Progman", "Program Manager");
        var defView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
        if (defView == IntPtr.Zero)
        {
            var worker = IntPtr.Zero;
            do
            {
                worker = FindWindowEx(IntPtr.Zero, worker, "WorkerW", null);
                defView = FindWindowEx(worker, IntPtr.Zero, "SHELLDLL_DefView", null);
            } while (worker != IntPtr.Zero && defView == IntPtr.Zero);
        }
        if (defView == IntPtr.Zero)
            return IntPtr.Zero;
        var list = FindWindowEx(defView, IntPtr.Zero, "SysListView32", "FolderView");
        return list != IntPtr.Zero ? list : FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);
    }

    private static double DpiScale(Window window)
    {
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(window);
        return dpi.DpiScaleX <= 0 ? 1 : dpi.DpiScaleX;
    }

    private const int GWL_STYLE = -16;
    private const int WS_CHILD = 0x40000000;
    private const int WS_POPUP = unchecked((int)0x80000000);
    private const uint RDW_INVALIDATE = 0x0001;
    private const uint RDW_ERASE = 0x0004;
    private const uint RDW_ALLCHILDREN = 0x0080;
    private const uint RDW_UPDATENOW = 0x0100;
    private const uint RDW_FRAME = 0x0400;
    private static readonly IntPtr HwndTopmost = new(-1);
    private static readonly IntPtr HwndNoTopmost = new(-2);
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const int SW_HIDE = 0;
    private const int SW_SHOW = 5;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string? lpszWindow);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    private static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

    [DllImport("user32.dll")]
    private static extern IntPtr GetParent(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern bool ScreenToClient(IntPtr hWnd, ref POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern bool RedrawWindow(IntPtr hWnd, IntPtr lprcUpdate, IntPtr hrgnUpdate, uint flags);
}
