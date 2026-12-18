using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace StellaPolaris;

/// <summary>Sucht den Pi: gespeicherte Adresse, Hotspot, stellaastro.local, sonst alle Adressen im eigenen Netz auf Port 8080.</summary>
public static class Finder
{
    static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };

    /// <summary>Macht aus "192.168.178.59" oder "stellaastro.local:8080" eine volle Adresse mit http:// und Port.</summary>
    public static string Normalize(string eingabe)
    {
        var t = (eingabe ?? "").Trim().TrimEnd('/');
        if (t.Length == 0) return "";
        if (!t.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !t.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            t = "http://" + t;
        var ohne = t.Substring(t.IndexOf("://", StringComparison.Ordinal) + 3);
        if (!ohne.Contains(':')) t += ":8080";
        return t;
    }

    /// <summary>Fragt /api/app/status ab. Gibt den Text zurück, wenn dort wirklich Stella antwortet, sonst null.</summary>
    public static async Task<string> StatusAsync(string basis, int timeoutMs, long seit, CancellationToken ct)
    {
        try
        {
            using var c = CancellationTokenSource.CreateLinkedTokenSource(ct);
            c.CancelAfter(timeoutMs);
            using var r = await Http.GetAsync($"{basis}/api/app/status?seit={seit}", c.Token);
            if (!r.IsSuccessStatusCode) return null;
            var t = await r.Content.ReadAsStringAsync(c.Token);
            return t.Contains("Stella Polaris") ? t : null;
        }
        catch
        {
            return null;
        }
    }

    public static async Task<bool> CheckAsync(string basis, CancellationToken ct, int timeoutMs = 1500)
        => await StatusAsync(basis, timeoutMs, 0, ct) != null;

    static List<string> LocalPrefixes()
    {
        var aus = new List<string>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    var b = ua.Address.GetAddressBytes();
                    bool privat = b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168);
                    if (!privat) continue;
                    var p = $"{b[0]}.{b[1]}.{b[2]}";
                    if (!aus.Contains(p)) aus.Add(p);
                }
            }
        }
        catch { }
        return aus;
    }

    /// <summary>Gibt die Adresse zurück oder null. voll = auch das ganze eigene Netz durchsuchen.</summary>
    public static async Task<string> FindAsync(string gespeichert, bool voll, CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(gespeichert) && await CheckAsync(gespeichert, ct)) return gespeichert;
        foreach (var b in new[] { "http://10.42.0.1:8080", "http://stellaastro.local:8080" })
            if (await CheckAsync(b, ct)) return b;
        if (!voll) return null;

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(40));
        string gefunden = null;
        using var sem = new SemaphoreSlim(48);
        var jobs = new List<Task>();
        foreach (var prefix in LocalPrefixes())
        {
            for (int n = 1; n <= 254; n++)
            {
                var basis = $"http://{prefix}.{n}:8080";
                jobs.Add(Task.Run(async () =>
                {
                    try { await sem.WaitAsync(cts.Token); } catch { return; }
                    try
                    {
                        if (cts.IsCancellationRequested) return;
                        if (await StatusAsync(basis, 450, 0, cts.Token) != null)
                        {
                            gefunden = basis;
                            cts.Cancel();
                        }
                    }
                    catch { }
                    finally { sem.Release(); }
                }));
            }
        }
        try { await Task.WhenAll(jobs); } catch { }
        return gefunden;
    }
}
