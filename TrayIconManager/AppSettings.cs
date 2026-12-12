namespace TrayIconManager;

/// <summary>Ajustes simples guardados en %AppData%\TrayIconManager\settings.txt (clave=valor).</summary>
internal static class AppSettings
{
    public const int DefaultDelaySeconds = 60;
    private const string DelayKey = "DelaySeconds";

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "TrayIconManager", "settings.txt");

    /// <summary>Segundos que espera el modo --startup antes de ocultar los iconos.</summary>
    public static int LoadDelaySeconds()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    var parts = line.Split('=', 2);
                    if (parts.Length == 2 &&
                        parts[0].Trim().Equals(DelayKey, StringComparison.OrdinalIgnoreCase) &&
                        int.TryParse(parts[1].Trim(), out var value))
                        return Math.Clamp(value, 0, 3600);
                }
            }
        }
        catch
        {
            // Si no se puede leer, se usa el valor por defecto.
        }
        return DefaultDelaySeconds;
    }

    public static void SaveDelaySeconds(int seconds)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, $"{DelayKey}={Math.Clamp(seconds, 0, 3600)}{Environment.NewLine}");
        }
        catch
        {
            // Sin permisos de escritura: el ajuste no se guarda.
        }
    }
}
