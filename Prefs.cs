using System.Text.Json;

namespace StellaPolaris;

/// <summary>Einstellungen, gespeichert in %LOCALAPPDATA%\StellaPolaris\settings.json</summary>
public class Prefs
{
    public string Address { get; set; } = "";
    public bool StartFullscreen { get; set; } = true;
    public bool AlarmSound { get; set; } = true;

    public static string DataDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StellaPolaris");

    static string FilePath => Path.Combine(DataDir, "settings.json");

    public static Prefs Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<Prefs>(File.ReadAllText(FilePath)) ?? new Prefs();
        }
        catch { }
        return new Prefs();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(DataDir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }
}
