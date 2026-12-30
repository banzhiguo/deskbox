using System.Text.Json;

namespace DeskBox;

internal sealed class LayoutStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _path;

    public AppState State { get; private set; } = new();

    public LayoutStore()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DeskBox");
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, "state.json");
        Load();
    }

    public void Load()
    {
        if (!File.Exists(_path))
            return;
        try
        {
            var loaded = JsonSerializer.Deserialize<AppState>(File.ReadAllText(_path));
            if (loaded is not null)
            {
                loaded.Pins = new Dictionary<string, string>(loaded.Pins, StringComparer.OrdinalIgnoreCase);
                State = loaded;
            }
        }
        catch
        {
            State = new AppState();
        }
    }

    public void Save()
    {
        File.WriteAllText(_path, JsonSerializer.Serialize(State, JsonOptions));
    }
}
