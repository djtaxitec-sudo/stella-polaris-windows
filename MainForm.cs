using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace StellaPolaris;

public class MainForm : Form
{
    // Tastatur im Seiteninhalt: F11 = Vollbild, F10 oder Strg+M = Menü
    const string KeyScript =
        "document.addEventListener('keydown',function(e){" +
        "if(e.key==='F11'){e.preventDefault();window.chrome.webview.postMessage('f11');}" +
        "else if(e.key==='F10'||(e.ctrlKey&&(e.key==='m'||e.key==='M'))){e.preventDefault();window.chrome.webview.postMessage('menu');}" +
        "},true);" +
        // dunkle, dünne Scrollbalken statt der weißen Standardleisten
        "document.addEventListener('DOMContentLoaded',function(){var s=document.createElement('style');" +
        "s.textContent='*{scrollbar-width:thin;scrollbar-color:#3b4a63 transparent}';document.head.appendChild(s);});";

    readonly Prefs prefs = Prefs.Load();
    readonly WebView2 web = new WebView2();
    readonly Panel offline = new Panel();
    readonly PictureBox logo = new PictureBox();
    readonly Panel unten = new Panel();
    readonly Label offText = new Label();
    readonly Button bSuchen = new Button();
    readonly Button bAdresse = new Button();
    readonly Button bEnde = new Button();
    readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer();
    readonly NotifyIcon tray = new NotifyIcon();
    readonly ContextMenuStrip menu = new ContextMenuStrip();
    readonly Watcher watcher = new Watcher();
    readonly CancellationTokenSource cts = new CancellationTokenSource();
    readonly List<string> verlauf = new List<string>();

    DateTime? offlineSeit;
    bool suche;
    bool vollbild;
    FormWindowState vorherStatus = FormWindowState.Normal;
    Rectangle vorherRahmen;
    int tickZaehler;
    int vollZaehler;
    string basis = "";
    string piVersion = "";
    bool webBereit;
    CancellationTokenSource tonCts;

    static string AppVersion()
    {
        var v = Assembly.GetExecutingAssembly().GetName().Version;
        return v == null ? "?" : v.ToString(3);
    }

    public MainForm()
    {
        Text = "Stella Polaris";
        BackColor = Color.Black;
        ClientSize = new Size(1280, 800);
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;
        Font = new Font("Segoe UI", 10f);

        web.Dock = DockStyle.Fill;
        web.BackColor = Color.Black;
        Controls.Add(web);

        BaueOffline();
        Controls.Add(offline);
        offline.Visible = false;

        tray.Icon = SystemIcons.Information;
        tray.Text = "Stella Polaris";
        tray.Visible = true;
        tray.BalloonTipClicked += (_, _) => { StopTon(); ZeigeFenster(); };

        tick.Interval = 1000;
        tick.Tick += (_, _) => Tick();
        tick.Start();

        watcher.Meldung += (t, x, s) => BeginInvoke(new Action(() => Melden(t, x, s, false)));
        watcher.PiVersion += v => piVersion = v;
        watcher.Verloren += () => BeginInvoke(new Action(() => ZeigeOffline()));
    }

    void BaueOffline()
    {
        offline.Dock = DockStyle.Fill;
        offline.BackColor = Color.Black;

        logo.Dock = DockStyle.Fill;
        logo.SizeMode = PictureBoxSizeMode.Zoom;
        logo.BackColor = Color.Black;
        try
        {
            var name = Assembly.GetExecutingAssembly().GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith("logo.png", StringComparison.OrdinalIgnoreCase));
            if (name != null)
            {
                using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
                if (s != null) logo.Image = Image.FromStream(s);
            }
        }
        catch { }

        unten.Dock = DockStyle.Bottom;
        unten.Height = 150;
        unten.BackColor = Color.FromArgb(10, 14, 22);

        offText.Dock = DockStyle.Top;
        offText.Height = 70;
        offText.TextAlign = ContentAlignment.MiddleCenter;
        offText.ForeColor = Color.White;
        offText.Font = new Font("Segoe UI", 13f);
        offText.Text = "Suche den Pi …";

        foreach (var b in new[] { bSuchen, bAdresse, bEnde })
        {
            b.Height = 44;
            b.Width = 200;
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = Color.FromArgb(24, 32, 48);
            b.ForeColor = Color.White;
            b.FlatAppearance.BorderColor = Color.FromArgb(80, 210, 200);
            b.Font = new Font("Segoe UI", 11f);
            unten.Controls.Add(b);
        }
        bSuchen.Text = "Jetzt neu suchen";
        bAdresse.Text = "Adresse ändern";
        bEnde.Text = "Beenden";
        bSuchen.Click += (_, _) => _ = SucheAsync(true);
        bAdresse.Click += (_, _) => AdresseAendern();
        bEnde.Click += (_, _) => Close();
        unten.Resize += (_, _) => LegeButtonsAus();

        unten.Controls.Add(offText);
        offline.Controls.Add(logo);
        offline.Controls.Add(unten);
        unten.BringToFront();
        LegeButtonsAus();
    }

    void LegeButtonsAus()
    {
        int gesamt = 3 * 200 + 2 * 16;
        int x = Math.Max(10, (unten.ClientSize.Width - gesamt) / 2);
        int y = 86;
        foreach (var b in new[] { bSuchen, bAdresse, bEnde })
        {
            b.Left = x;
            b.Top = y;
            x += 216;
        }
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (prefs.StartFullscreen) SetVollbild(true);
        ZeigeOffline();           // zeigt "Suche den Pi …", bis etwas gefunden ist
        offlineSeit = null;
        offText.Text = "Suche den Pi …";
        _ = watcher.RunAsync(cts.Token);
        try
        {
            await InitWebAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Die Anzeige-Komponente „WebView2“ konnte nicht gestartet werden.\r\n\r\n" +
                "Unter Windows 11 und aktuellem Windows 10 ist sie vorhanden. Sonst bitte „Microsoft Edge WebView2 Runtime“ " +
                "von Microsoft installieren (kostenlos).\r\n\r\nTechnische Meldung: " + ex.Message,
                "Stella Polaris", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
            return;
        }
        await SucheAsync(true);
    }

    async Task InitWebAsync()
    {
        Directory.CreateDirectory(Prefs.DataDir);
        var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Prefs.DataDir, "WebView2"));
        await web.EnsureCoreWebView2Async(env);
        var cw = web.CoreWebView2;
        var s = cw.Settings;
        s.AreDevToolsEnabled = false;
        s.AreDefaultContextMenusEnabled = false;
        s.IsStatusBarEnabled = false;
        s.IsZoomControlEnabled = false;
        s.IsSwipeNavigationEnabled = false;
        cw.ContainsFullScreenElementChanged += (_, _) => SetVollbild(cw.ContainsFullScreenElement);
        cw.WebMessageReceived += (_, e) =>
        {
            string m = null;
            try { m = e.TryGetWebMessageAsString(); } catch { }
            if (m == "f11") SetVollbild(!vollbild);
            else if (m == "menu") ZeigeMenu();
        };
        cw.NewWindowRequested += (_, e) =>
        {
            e.Handled = true;
            var uri = e.Uri ?? "";
            if (basis.Length > 0 && uri.StartsWith(basis, StringComparison.OrdinalIgnoreCase)) cw.Navigate(uri);
            else if (uri.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); } catch { }
            }
        };
        cw.NavigationCompleted += (_, e) =>
        {
            if (!e.IsSuccess && e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled && basis.Length > 0)
                ZeigeOffline();
        };
        await cw.AddScriptToExecuteOnDocumentCreatedAsync(KeyScript);
        webBereit = true;
    }

    // ---------- Suche und Verbindung ----------

    async Task SucheAsync(bool voll)
    {
        if (suche || !webBereit) return;
        suche = true;
        try
        {
            var gefunden = await Finder.FindAsync(prefs.Address, voll, cts.Token);
            if (gefunden != null) Verbinde(gefunden);
            else ZeigeOffline();
        }
        catch (OperationCanceledException) { }
        catch { ZeigeOffline(); }
        finally { suche = false; }
    }

    void Verbinde(string adresse)
    {
        basis = adresse;
        watcher.Basis = adresse;
        if (prefs.Address != adresse)
        {
            prefs.Address = adresse;
            prefs.Save();
        }
        offlineSeit = null;
        offline.Visible = false;
        web.CoreWebView2.Navigate(adresse);
        web.Focus();
    }

    void ZeigeOffline()
    {
        if (offlineSeit == null)
        {
            offlineSeit = DateTime.Now;
            tickZaehler = 0;
            vollZaehler = 0;
        }
        offline.Visible = true;
        offline.BringToFront();
        AktualisiereOfflineText();
    }

    void AktualisiereOfflineText()
    {
        if (offlineSeit == null) return;
        var d = DateTime.Now - offlineSeit.Value;
        string dauer = d.TotalMinutes >= 1 ? $"{(int)d.TotalMinutes} min {d.Seconds} s" : $"{d.Seconds} s";
        string adr = string.IsNullOrEmpty(prefs.Address) ? "keine Adresse gespeichert" : prefs.Address;
        offText.Text = $"Kein Pi gefunden. Ohne Verbindung seit {offlineSeit.Value:HH:mm:ss} ({dauer}).\r\n" +
                       $"Gespeichert: {adr} · Die Suche läuft weiter automatisch.";
    }

    void Tick()
    {
        if (offlineSeit == null) return;
        AktualisiereOfflineText();
        tickZaehler++;
        if (tickZaehler % 15 == 0)
        {
            // alle 15 s schnell prüfen, das ganze Netz nur jedes 8. Mal (ca. alle 2 min)
            bool voll = vollZaehler % 8 == 0;
            vollZaehler++;
            _ = SucheAsync(voll);
        }
    }

    void AdresseAendern()
    {
        using var dlg = new AdresseDialog(prefs.Address);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        prefs.Address = Finder.Normalize(dlg.Wert);
        prefs.Save();
        _ = SucheAsync(true);
    }

    // ---------- Vollbild ----------

    void SetVollbild(bool an)
    {
        if (an == vollbild) return;
        vollbild = an;
        if (an)
        {
            vorherStatus = WindowState;
            vorherRahmen = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Normal;
            WindowState = FormWindowState.Maximized;
        }
        else
        {
            FormBorderStyle = FormBorderStyle.Sizable;
            WindowState = vorherStatus;
            if (vorherStatus == FormWindowState.Normal && vorherRahmen.Width > 0) Bounds = vorherRahmen;
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.F11) { SetVollbild(!vollbild); return true; }
        if (keyData == Keys.F10 || keyData == (Keys.Control | Keys.M)) { ZeigeMenu(); return true; }
        if (keyData == Keys.F5 && webBereit && basis.Length > 0 && !offline.Visible)
        {
            web.CoreWebView2.Reload();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // ---------- Menü ----------

    void ZeigeMenu()
    {
        menu.Items.Clear();
        var kopf = menu.Items.Add($"Stella Polaris · Windows-App {AppVersion()}" +
                                  (piVersion.Length > 0 ? $" · Pi {piVersion}" : ""));
        kopf.Enabled = false;
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Neu laden (F5)", null, (_, _) =>
        {
            if (basis.Length > 0 && webBereit) { offline.Visible = false; offlineSeit = null; web.CoreWebView2.Navigate(basis); }
            else _ = SucheAsync(true);
        });
        menu.Items.Add("Pi suchen", null, (_, _) => _ = SucheAsync(true));
        menu.Items.Add("Adresse ändern …", null, (_, _) => AdresseAendern());
        menu.Items.Add(vollbild ? "Vollbild beenden (F11)" : "Vollbild (F11)", null, (_, _) => SetVollbild(!vollbild));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Alarm testen", null, (_, _) =>
            Melden("Alarm-Test", "So meldet sich ein Alarm von Stella. Mit „Ton aus“ im Menü stoppst du den Ton.", "alarm", true));
        menu.Items.Add("Ton aus", null, (_, _) => StopTon());
        menu.Items.Add("Letzte Meldungen …", null, (_, _) =>
            MessageBox.Show(verlauf.Count == 0 ? "Seit dem Start gab es keine Meldungen." : string.Join("\r\n\r\n", verlauf),
                "Meldungen", MessageBoxButtons.OK, MessageBoxIcon.Information));
        var ton = new ToolStripMenuItem("Alarmton abspielen") { Checked = prefs.AlarmSound, CheckOnClick = true };
        ton.CheckedChanged += (_, _) => { prefs.AlarmSound = ton.Checked; prefs.Save(); };
        menu.Items.Add(ton);
        var start = new ToolStripMenuItem("Beim Start im Vollbild") { Checked = prefs.StartFullscreen, CheckOnClick = true };
        start.CheckedChanged += (_, _) => { prefs.StartFullscreen = start.Checked; prefs.Save(); };
        menu.Items.Add(start);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Beenden (Alt+F4)", null, (_, _) => Close());
        menu.Show(this, new Point(16, 16));
    }

    // ---------- Meldungen und Alarme ----------

    [StructLayout(LayoutKind.Sequential)]
    struct FLASHWINFO
    {
        public uint cbSize;
        public IntPtr hwnd;
        public uint dwFlags;
        public uint uCount;
        public uint dwTimeout;
    }

    [DllImport("user32.dll")]
    static extern bool FlashWindowEx(ref FLASHWINFO f);

    void Melden(string titel, string text, string stufe, bool test)
    {
        bool alarm = stufe == "alarm";
        verlauf.Insert(0, $"{DateTime.Now:dd.MM. HH:mm:ss} · {stufe}\r\n{titel}\r\n{text}");
        if (verlauf.Count > 50) verlauf.RemoveAt(verlauf.Count - 1);

        tray.BalloonTipTitle = string.IsNullOrEmpty(titel) ? "Stella Polaris" : titel;
        tray.BalloonTipText = string.IsNullOrEmpty(text) ? " " : text;
        tray.BalloonTipIcon = alarm ? ToolTipIcon.Warning : ToolTipIcon.Info;
        tray.ShowBalloonTip(15000);

        if (alarm)
        {
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            try
            {
                var f = new FLASHWINFO { cbSize = (uint)Marshal.SizeOf<FLASHWINFO>(), hwnd = Handle, dwFlags = 15, uCount = 8, dwTimeout = 0 };
                FlashWindowEx(ref f);
            }
            catch { }
            StartTon();
        }
        else if (prefs.AlarmSound)
        {
            System.Media.SystemSounds.Asterisk.Play();
        }
    }

    void StartTon()
    {
        StopTon();
        if (!prefs.AlarmSound) return;
        var c = new CancellationTokenSource();
        tonCts = c;
        _ = Task.Run(async () =>
        {
            for (int i = 0; i < 12 && !c.IsCancellationRequested; i++)
            {
                System.Media.SystemSounds.Exclamation.Play();
                try { await Task.Delay(2500, c.Token); } catch { break; }
            }
        });
    }

    void StopTon()
    {
        try { tonCts?.Cancel(); } catch { }
        tonCts = null;
    }

    void ZeigeFenster()
    {
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        StopTon();
        try { cts.Cancel(); } catch { }
        tray.Visible = false;
        tray.Dispose();
        base.OnFormClosing(e);
    }
}
