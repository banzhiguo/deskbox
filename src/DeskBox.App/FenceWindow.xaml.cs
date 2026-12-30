using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DeskBox;

public partial class FenceWindow : Window
{
    private readonly Organizer _organizer;
    private readonly string _categoryId;
    private readonly string _title;
    private System.Windows.Point _dragStart;
    private DesktopItem? _dragItem;
    private bool _collapsed;
    private double _expandedHeight;
    private bool _moving;
    private int _moveOffsetX;
    private int _moveOffsetY;

    internal FenceWindow(Organizer organizer, string categoryId, string title)
    {
        _organizer = organizer;
        _categoryId = categoryId;
        _title = title;
        InitializeComponent();
        TitleText.Text = title;
        _expandedHeight = Height;
    }

    internal string CategoryId => _categoryId;

    internal void Bind(IReadOnlyList<DesktopItem> items, FenceState state)
    {
        ItemList.ItemsSource = items;
        TitleText.Text = $"{_title} ({items.Count})";
        Left = state.Left;
        Top = state.Top;
        if (IsLoaded)
            DesktopShell.MoveOnDesktop(this, (int)state.Left, (int)state.Top);
        Width = state.Width > 0 ? state.Width : 400;
        _expandedHeight = state.Height > 44 ? state.Height : 390;
        Height = _expandedHeight;
        SetCollapsed(state.Collapsed);
    }

    internal FenceState? Capture()
    {
        var items = (ItemList.ItemsSource as IEnumerable<DesktopItem>)?.Select(i => i.Path).ToList() ?? [];
        if (!IsVisible)
            return null;
        DesktopShell.GetScreenRect(this, out var left, out var top, out var width, out var height);
        if (width < 100 || height < 40)
            return null;
        return new FenceState
        {
            Id = _categoryId,
            Title = _title,
            Left = left,
            Top = top,
            Width = width,
            Height = _collapsed ? _expandedHeight : height,
            Collapsed = _collapsed,
            ItemOrder = items,
        };
    }

    private void Title_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        var menu = new ContextMenu();
        menu.Items.Add(MakeItem("退出桌匣", () => _organizer.RequestExit()));
        if (sender is FrameworkElement fe)
        {
            fe.ContextMenu = menu;
            menu.IsOpen = true;
        }
        e.Handled = true;
    }

    private void Title_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            SetCollapsed(!_collapsed);
            _organizer.SaveLayout();
            return;
        }
        DesktopShell.GetScreenRect(this, out var left, out var top, out _, out _);
        var mouse = ToDip(PointToScreen(e.GetPosition(this)));
        _moveOffsetX = mouse.X - left;
        _moveOffsetY = mouse.Y - top;
        _moving = true;
        CaptureMouse();
    }

    protected override void OnMouseMove(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_moving || e.LeftButton != MouseButtonState.Pressed)
            return;
        var mouse = ToDip(PointToScreen(e.GetPosition(this)));
        DesktopShell.MoveOnDesktop(this, mouse.X - _moveOffsetX, mouse.Y - _moveOffsetY);
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
    }

    private (int X, int Y) ToDip(System.Windows.Point screen)
    {
        var scale = System.Windows.Media.VisualTreeHelper.GetDpi(this).DpiScaleX;
        if (scale <= 0) scale = 1;
        return ((int)Math.Round(screen.X / scale), (int)Math.Round(screen.Y / scale));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!_moving)
            return;
        _moving = false;
        ReleaseMouseCapture();
        _organizer.SaveLayout();
    }

    private void Collapse_Click(object sender, RoutedEventArgs e)
    {
        SetCollapsed(!_collapsed);
        _organizer.SaveLayout();
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => _organizer.RequestExit();

    private void BodyScroll_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        BodyScroll.ScrollToVerticalOffset(BodyScroll.VerticalOffset - e.Delta);
        e.Handled = true;
    }

    private void SetCollapsed(bool collapsed)
    {
        if (collapsed && !_collapsed)
            _expandedHeight = Height;
        _collapsed = collapsed;
        BodyScroll.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
        Height = collapsed ? 44 : _expandedHeight;
        CollapseButton.Content = collapsed ? "▸" : "▾";
        ResizeMode = collapsed ? ResizeMode.NoResize : ResizeMode.CanResizeWithGrip;
    }

    private void Item_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.Tag is not DesktopItem item)
            return;
        if (e.ClickCount == 2)
        {
            OpenItem(item);
            e.Handled = true;
            return;
        }
        _dragItem = item;
        _dragStart = e.GetPosition(this);
    }

    private void Item_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_dragItem is null || e.LeftButton != MouseButtonState.Pressed)
            return;
        var pos = e.GetPosition(this);
        if (Math.Abs(pos.X - _dragStart.X) < 6 && Math.Abs(pos.Y - _dragStart.Y) < 6)
            return;
        var data = new System.Windows.DataObject("DeskBoxItem", _dragItem.Path);
        DragDrop.DoDragDrop(this, data, System.Windows.DragDropEffects.Move);
        _dragItem = null;
    }

    private void Item_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.Tag is not DesktopItem item)
            return;
        var menu = new ContextMenu();
        menu.Items.Add(MakeItem("打开", () => OpenItem(item)));
        menu.Items.Add(MakeItem("打开文件位置", () => Reveal(item)));
        menu.Items.Add(MakeItem("移到其他分类", null, CategoryRules.Defaults
            .Where(c => c.Id != _categoryId)
            .Select(c => MakeItem(c.Title, () => _organizer.MoveItem(item.Path, c.Id)))));
        fe.ContextMenu = menu;
        menu.IsOpen = true;
        e.Handled = true;
    }

    private void Window_DragOver(object sender, System.Windows.DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent("DeskBoxItem") ? System.Windows.DragDropEffects.Move : System.Windows.DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, System.Windows.DragEventArgs e)
    {
        if (e.Data.GetData("DeskBoxItem") is string path)
            _organizer.MoveItem(path, _categoryId);
    }

    private void Window_Deactivated(object? sender, EventArgs e) => DesktopShell.SendToDesktop(this);

    private void Window_LayoutChanged(object? sender, EventArgs e)
    {
        if (IsLoaded)
            _organizer.SaveLayout();
    }

    private static MenuItem MakeItem(string header, Action? action, IEnumerable<MenuItem>? children = null)
    {
        var item = new MenuItem { Header = header };
        if (action is not null)
            item.Click += (_, _) => action();
        if (children is not null)
        {
            foreach (var child in children)
                item.Items.Add(child);
        }
        return item;
    }

    private static void OpenItem(DesktopItem item)
    {
        try
        {
            Process.Start(new ProcessStartInfo(item.Path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(ex.Message, "桌匣");
        }
    }

    private static void Reveal(DesktopItem item)
    {
        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{item.Path}\"") { UseShellExecute = true });
    }
}
