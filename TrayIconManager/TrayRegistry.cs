using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace TrayIconManager;

internal sealed class TrayEntry
{
    public required string KeyName { get; init; }
    public required string ExecutablePath { get; init; }
    public required string Tip { get; init; }
    public int? IsPromoted { get; init; }
    public uint? Uid { get; init; }

    public string DisplayName =>
        string.IsNullOrWhiteSpace(ExecutablePath) ? KeyName : Path.GetFileName(ExecutablePath);

    public string PreferenceText => IsPromoted switch
    {
        1 => "Visible en la barra",
        0 => "Oculto (flecha ^)",
        _ => "Predeterminado"
    };
}

/// <summary>
/// Lee y modifica la visibilidad de los iconos de la bandeja usando el mismo almacén
/// que Configuración > Personalización > Barra de tareas > Otros iconos de la bandeja:
/// HKCU\Control Panel\NotifyIconSettings\{id}  ->  IsPromoted (1 = visible, 0 = oculto).
/// </summary>
internal static class TrayRegistry
{
    private const string BasePath = @"Control Panel\NotifyIconSettings";

    public static List<TrayEntry> Read()
    {
        var result = new List<TrayEntry>();

        using var root = Registry.CurrentUser.OpenSubKey(BasePath);
        if (root is null)
            throw new InvalidOperationException(
                "No existe la clave HKCU\\" + BasePath + ". Esta versión de Windows no guarda " +
                "las preferencias de la bandeja ahí (se necesita Windows 11).");

        foreach (var name in root.GetSubKeyNames())
        {
            try
            {
                using var key = root.OpenSubKey(name);
                if (key is null) continue;

                var raw = key.GetValue("ExecutablePath") as string ?? "";
                var tip = key.GetValue("InitialTooltip") as string ?? "";
                int? promoted = key.GetValue("IsPromoted") is int i ? i : null;
                uint? uid = key.GetValue("UID") is int u ? unchecked((uint)u) : null;

                result.Add(new TrayEntry
                {
                    KeyName = name,
                    ExecutablePath = ResolveKnownFolder(raw),
                    Tip = tip,
                    IsPromoted = promoted,
                    Uid = uid
                });
            }
            catch
            {
                // Ignora subclaves ilegibles y sigue con el resto.
            }
        }

        return result
            .OrderBy(x => x.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Tip, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static void SetVisible(string keyName, bool visible)
    {
        using var key = Registry.CurrentUser.OpenSubKey(BasePath + "\\" + keyName, writable: true)
            ?? throw new InvalidOperationException("La clave del icono ya no existe: " + keyName);
        key.SetValue("IsPromoted", visible ? 1 : 0, RegistryValueKind.DWord);
    }

    // Windows guarda rutas como "{GUID de carpeta conocida}\subruta\app.exe".
    private static string ResolveKnownFolder(string path)
    {
        if (path.Length > 38 && path[0] == '{')
        {
            var end = path.IndexOf('}');
            if (end > 0 && Guid.TryParse(path.AsSpan(1, end - 1), out var id) &&
                SHGetKnownFolderPath(id, 0, IntPtr.Zero, out var ptr) == 0)
            {
                try
                {
                    var folder = Marshal.PtrToStringUni(ptr);
                    if (!string.IsNullOrEmpty(folder))
                        return Path.Combine(folder, path[(end + 1)..].TrimStart('\\'));
                }
                finally
                {
                    Marshal.FreeCoTaskMem(ptr);
                }
            }
        }
        return path;
    }

    [DllImport("shell32.dll")]
    private static extern int SHGetKnownFolderPath(
        [MarshalAs(UnmanagedType.LPStruct)] Guid rfid, uint dwFlags, IntPtr hToken, out IntPtr ppszPath);
}
