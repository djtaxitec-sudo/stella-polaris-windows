namespace StellaPolaris;

static class Program
{
    [STAThread]
    static void Main()
    {
        using var mutex = new Mutex(true, "StellaPolarisWindowsApp", out bool neu);
        if (!neu)
        {
            MessageBox.Show("Stella Polaris läuft schon.", "Stella Polaris");
            return;
        }
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}
