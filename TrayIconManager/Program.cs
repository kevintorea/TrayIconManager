namespace TrayIconManager;

internal static class Program
{
    // Modo --startup: espera (ajuste "Espera" de la ventana), quita los iconos de la lista y se cierra.
    private const int RetryCount = 8;             // reintentos tras la espera
    private const int RetryIntervalMs = 2000;     // 8 x 2 s = ~16 s más

    [STAThread]
    private static void Main(string[] args)
    {
        var startup = args.Any(a =>
            a.Equals("--startup", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("--background", StringComparison.OrdinalIgnoreCase)); // compatibilidad con la versión anterior

        if (startup)
        {
            RunStartup();
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }

    private static void RunStartup()
    {
        var hidden = HiddenStore.Load();
        if (hidden.Count == 0)
            return;

        Thread.Sleep(TimeSpan.FromSeconds(AppSettings.LoadDelaySeconds()));

        for (var i = 0; i < RetryCount; i++)
        {
            try { TrayActions.ApplyHiddenList(hidden); }
            catch { }
            Thread.Sleep(RetryIntervalMs);
        }
        // Al terminar Main, el proceso se cierra solo.
    }
}
