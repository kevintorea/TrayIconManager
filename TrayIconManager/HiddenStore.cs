namespace TrayIconManager;

/// <summary>Lista persistente de ejecutables cuyos iconos se vigilan y se quitan solos.</summary>
internal static class HiddenStore
{
    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "TrayIconManager", "hidden.txt");

    public static HashSet<string> Load()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (File.Exists(FilePath))
                foreach (var line in File.ReadAllLines(FilePath))
                    if (!string.IsNullOrWhiteSpace(line))
                        set.Add(line.Trim());
        }
        catch
        {
            // Si no se puede leer, empezamos con la lista vacía.
        }
        return set;
    }

    public static void Save(IEnumerable<string> items)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllLines(FilePath, items);
        }
        catch
        {
            // Sin permisos de escritura: se pierde la persistencia, pero el programa sigue.
        }
    }
}
