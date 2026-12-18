namespace StellaPolaris;

/// <summary>Kleines Eingabefenster für die Pi-Adresse.</summary>
public class AdresseDialog : Form
{
    readonly TextBox box = new TextBox();

    public string Wert => box.Text;

    public AdresseDialog(string aktuell)
    {
        Text = "Adresse des Pi";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(440, 150);
        Font = new Font("Segoe UI", 10f);

        var info = new Label
        {
            Left = 14, Top = 12, Width = 412, Height = 56,
            Text = "IP-Adresse oder Name des Pi, z. B. 192.168.178.59 oder stellaastro.local.\r\n" +
                   "Der Port 8080 wird automatisch ergänzt. Leer lassen = automatisch suchen."
        };
        box.Left = 14; box.Top = 74; box.Width = 412;
        box.Text = aktuell ?? "";
        var ok = new Button { Text = "OK", Left = 250, Top = 108, Width = 86, DialogResult = DialogResult.OK };
        var abbr = new Button { Text = "Abbrechen", Left = 342, Top = 108, Width = 86, DialogResult = DialogResult.Cancel };
        Controls.AddRange(new Control[] { info, box, ok, abbr });
        AcceptButton = ok;
        CancelButton = abbr;
    }
}
