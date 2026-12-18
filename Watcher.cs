using System.Text.Json;

namespace StellaPolaris;

/// <summary>Fragt alle 10 Sekunden /api/app/status ab und meldet neue Alarme, wie der Hintergrunddienst der Android-App.</summary>
public class Watcher
{
    public string Basis { get; set; }

    /// <summary>titel, text, stufe</summary>
    public event Action<string, string, string> Meldung;
    public event Action<string> PiVersion;
    /// <summary>Der Pi antwortet seit ca. 40 s nicht mehr.</summary>
    public event Action Verloren;

    long last = -1;
    int fehler;
    bool verlorenGemeldet;
    bool laeuft;
    bool nichtErreichbarGemeldet;

    public async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var basis = Basis;
                if (!string.IsNullOrEmpty(basis)) await EinmalAsync(basis, ct);
                await Task.Delay(10000, ct);
            }
            catch (OperationCanceledException) { return; }
            catch { }
        }
    }

    async Task EinmalAsync(string basis, CancellationToken ct)
    {
        var text = await Finder.StatusAsync(basis, 4000, last < 0 ? 0 : last, ct);
        if (text == null)
        {
            fehler++;
            if (fehler >= 4 && !verlorenGemeldet)
            {
                verlorenGemeldet = true;
                Verloren?.Invoke();
            }
            if (fehler >= 6 && laeuft && !nichtErreichbarGemeldet)
            {
                nichtErreichbarGemeldet = true;
                Meldung?.Invoke("Pi nicht erreichbar",
                    "Stella antwortet seit über einer Minute nicht, während ein Lauf aktiv war.", "alarm");
            }
            return;
        }
        fehler = 0;
        verlorenGemeldet = false;
        nichtErreichbarGemeldet = false;
        try
        {
            using var doc = JsonDocument.Parse(text);
            var j = doc.RootElement;
            if (j.TryGetProperty("version", out var v)) PiVersion?.Invoke(v.GetString() ?? "");
            laeuft = j.TryGetProperty("laeuft", out var l) && l.ValueKind == JsonValueKind.True;
            long neu = j.TryGetProperty("letzte_id", out var li) && li.TryGetInt64(out var n) ? n : 0;
            if (last < 0 || neu < last)
            {
                // erster Abruf oder Pi neu gestartet: nur merken, nichts nachmelden
                last = neu;
                return;
            }
            if (j.TryGetProperty("meldungen", out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                foreach (var e in arr.EnumerateArray())
                {
                    string Feld(string name) =>
                        e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : "";
                    Meldung?.Invoke(Feld("titel"), Feld("text"), Feld("stufe"));
                }
            }
            last = neu;
        }
        catch { }
    }
}
