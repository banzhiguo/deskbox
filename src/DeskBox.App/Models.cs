using System.Windows.Media;

namespace DeskBox;

internal sealed class DesktopItem
{
    public required string Path { get; init; }
    public required string Name { get; init; }
    public required string CategoryId { get; set; }
    public ImageSource? Icon { get; set; }
}

internal sealed class FenceState
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public double Left { get; set; }
    public double Top { get; set; }
    public double Width { get; set; } = 400;
    public double Height { get; set; } = 390;
    public bool Collapsed { get; set; }
    public List<string> ItemOrder { get; set; } = [];
}

internal sealed class AppState
{
    public bool Organizing { get; set; } = true;
    public bool AutoStart { get; set; }
    public bool IconsHidden { get; set; }
    public List<FenceState> Fences { get; set; } = [];
    public Dictionary<string, string> Pins { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
