using System.Windows;
using System.Windows.Threading;

namespace DeskBox;

internal sealed class Organizer
{
    private readonly LayoutStore _store;
    private readonly List<FenceWindow> _fences = [];
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly DispatcherTimer _refreshTimer;
    private readonly DispatcherTimer _focusTimer;
    private List<DesktopItem> _items = [];
    private bool _saving;
    private bool? _fencesShown;

    public Organizer(LayoutStore store)
    {
        _store = store;
        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _refreshTimer.Tick += (_, _) =>
        {
            _refreshTimer.Stop();
            if (_store.State.Organizing)
                Refresh();
        };
        _focusTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        _focusTimer.Tick += (_, _) => SyncFenceVisibility();
        _focusTimer.Start();
    }

    public bool Organizing => _store.State.Organizing;

    public void RecoverIconsIfNeeded()
    {
        if (_store.State.IconsHidden && !_store.State.Organizing)
            ShowDesktopIcons();
    }

    public void StartWatching()
    {
        foreach (var root in DesktopScanner.DesktopRoots().Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(root))
                continue;
            var watcher = new FileSystemWatcher(root)
            {
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite,
                EnableRaisingEvents = true,
            };
            watcher.Created += OnDesktopChanged;
            watcher.Deleted += OnDesktopChanged;
            watcher.Renamed += OnDesktopChanged;
            _watchers.Add(watcher);
        }
    }

    public void SetOrganizing(bool enabled)
    {
        _store.State.Organizing = enabled;
        if (enabled)
            Refresh();
        else
            StopFences();
        _store.Save();
    }

    public void Refresh()
    {
        _items = DesktopScanner.Scan(_store.State.Pins);
        EnsureFenceStates();
        var byCategory = CategoryRules.Defaults.ToDictionary(
            c => c.Id,
            c => OrderItems(_items.Where(i => i.CategoryId == c.Id), c.Id));

        if (_fences.Count == 0)
            CreateFences(byCategory);
        else
        {
            foreach (var fence in _fences)
            {
                var state = _store.State.Fences.First(f => f.Id == fence.CategoryId);
                fence.Bind(byCategory[fence.CategoryId], state);
                DesktopShell.MoveOnDesktop(fence, (int)state.Left, (int)state.Top);
            }
        }

        foreach (var fence in _fences)
            DesktopShell.SendToDesktop(fence);
        SyncFenceVisibility();
        SaveLayout();
    }

    public void MoveItem(string path, string categoryId)
    {
        _store.State.Pins[path] = categoryId;
        var item = _items.FirstOrDefault(i => i.Path.Equals(path, StringComparison.OrdinalIgnoreCase));
        if (item is not null)
            item.CategoryId = categoryId;
        Refresh();
    }

    public void SaveLayout()
    {
        if (_saving || _fences.Count == 0)
            return;
        _saving = true;
        try
        {
            var captured = _fences.Select(f => f.Capture()).Where(f => f is not null).Cast<FenceState>().ToList();
            if (captured.Count == _fences.Count)
                _store.State.Fences = captured;
            _store.Save();
        }
        finally
        {
            _saving = false;
        }
    }

    public void RequestExit() => System.Windows.Application.Current.Shutdown();

    public void Shutdown()
    {
        SaveLayout();
        _focusTimer.Stop();
        StopFences();
        ShowDesktopIcons();
        DesktopShell.RefreshDesktop(false);
        foreach (var watcher in _watchers)
            watcher.Dispose();
        _watchers.Clear();
    }

    private void CreateFences(Dictionary<string, List<DesktopItem>> byCategory)
    {
        var work = SystemParameters.WorkArea;
        var left = work.Left + 24;
        var top = work.Top + 24;
        foreach (var def in CategoryRules.Defaults)
        {
            var state = _store.State.Fences.First(f => f.Id == def.Id);
            if (state.Left == 0 && state.Top == 0)
            {
                state.Left = left;
                state.Top = top;
                top += state.Height + 16;
                if (top + state.Height > work.Bottom)
                {
                    top = work.Top + 24;
                    left += state.Width + 16;
                }
            }
            var fence = new FenceWindow(this, def.Id, def.Title);
            fence.Bind(byCategory[def.Id], state);
            _fences.Add(fence);
        }
    }

    private void EnsureFenceStates()
    {
        foreach (var def in CategoryRules.Defaults)
        {
            var existing = _store.State.Fences.FirstOrDefault(f => f.Id == def.Id);
            if (existing is null)
                _store.State.Fences.Add(new FenceState { Id = def.Id, Title = def.Title });
            else if (existing.Width < 100 || existing.Height < 40 ||
                     (existing.Width <= 360 && existing.Height <= 340))
            {
                existing.Width = 400;
                existing.Height = 390;
                existing.Left = 0;
                existing.Top = 0;
            }
            else
            {
                var work = SystemParameters.WorkArea;
                if (existing.Left < work.Left || existing.Top < work.Top ||
                    existing.Left + existing.Width > work.Right ||
                    existing.Top + existing.Height > work.Bottom)
                {
                    existing.Left = 0;
                    existing.Top = 0;
                }
            }
        }
    }

    private List<DesktopItem> OrderItems(IEnumerable<DesktopItem> items, string categoryId)
    {
        var list = items.ToList();
        var order = _store.State.Fences.FirstOrDefault(f => f.Id == categoryId)?.ItemOrder ?? [];
        return list
            .OrderBy(i =>
            {
                var index = order.FindIndex(p => p.Equals(i.Path, StringComparison.OrdinalIgnoreCase));
                return index < 0 ? int.MaxValue : index;
            })
            .ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private void SyncFenceVisibility()
    {
        if (!_store.State.Organizing || _fences.Count == 0)
            return;
        var show = DesktopShell.ShouldShowFences();
        foreach (var fence in _fences)
        {
            if (show)
            {
                if (!fence.IsVisible)
                    fence.Show();
                DesktopShell.KeepAboveDesktop(fence, true);
            }
            else if (fence.IsVisible)
            {
                fence.Hide();
                DesktopShell.KeepAboveDesktop(fence, false);
            }
        }
        if (show)
            HideDesktopIcons();
        else
            ShowDesktopIcons();
        if (_fencesShown != show)
        {
            _fencesShown = show;
            DesktopShell.RefreshDesktop(show);
        }
    }

    private void StopFences()
    {
        foreach (var fence in _fences)
            fence.Close();
        _fences.Clear();
        ShowDesktopIcons();
    }

    private void HideDesktopIcons()
    {
        if (!DesktopShell.SetDesktopIconsVisible(false) || _store.State.IconsHidden)
            return;
        _store.State.IconsHidden = true;
        _store.Save();
    }

    private void ShowDesktopIcons()
    {
        DesktopShell.SetDesktopIconsVisible(true);
        if (!_store.State.IconsHidden)
            return;
        _store.State.IconsHidden = false;
        _store.Save();
    }

    private void OnDesktopChanged(object sender, FileSystemEventArgs e)
    {
        System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            _refreshTimer.Stop();
            _refreshTimer.Start();
        });
    }
}
