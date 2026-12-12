using System.Diagnostics;
using System.Runtime.InteropServices;

namespace TrayIconManager;

internal static class TrayActions
{
    private const uint NIM_DELETE = 2;
    private static readonly IntPtr HWND_MESSAGE = new(-3);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATA
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public uint uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIcon(uint dwMessage, ref NOTIFYICONDATA data);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc proc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string? cls, string? title);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string name);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private static Process[] ProcessesOf(TrayEntry entry)
    {
        if (string.IsNullOrWhiteSpace(entry.ExecutablePath))
            return [];
        return Process.GetProcessesByName(Path.GetFileNameWithoutExtension(entry.ExecutablePath));
    }

    public static bool IsRunning(TrayEntry entry) => ProcessesOf(entry).Length > 0;

    // Todas las ventanas (visibles, ocultas y "message-only") de los procesos de la entrada.
    private static List<IntPtr> WindowsOf(TrayEntry entry)
    {
        var pids = ProcessesOf(entry).Select(p => (uint)p.Id).ToHashSet();
        var windows = new List<IntPtr>();
        if (pids.Count == 0)
            return windows;

        EnumWindows((h, _) =>
        {
            GetWindowThreadProcessId(h, out var pid);
            if (pids.Contains(pid)) windows.Add(h);
            return true;
        }, IntPtr.Zero);

        var prev = IntPtr.Zero;
        while (true)
        {
            prev = FindWindowEx(HWND_MESSAGE, prev, null, null);
            if (prev == IntPtr.Zero) break;
            GetWindowThreadProcessId(prev, out var pid);
            if (pids.Contains(pid)) windows.Add(prev);
        }
        return windows;
    }

    /// <summary>Pide a Explorer que borre el icono (NIM_DELETE). La aplicación sigue en marcha.</summary>
    public static int TryRemoveIcon(TrayEntry entry)
    {
        if (entry.Uid is null)
            throw new InvalidOperationException("Este icono no tiene UID en el registro.");

        var sent = 0;
        foreach (var hwnd in WindowsOf(entry))
        {
            var data = new NOTIFYICONDATA
            {
                cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATA>(),
                hWnd = hwnd,
                uID = entry.Uid.Value,
                szTip = "",
                szInfo = "",
                szInfoTitle = ""
            };
            if (Shell_NotifyIcon(NIM_DELETE, ref data))
                sent++;
        }
        return sent;
    }

    /// <summary>
    /// Envía el mensaje "TaskbarCreated" a las ventanas de la aplicación. Es el mismo aviso que
    /// Windows manda cuando Explorer se reinicia, y la mayoría de apps responden volviendo a
    /// registrar su icono. Devuelve a cuántas ventanas se envió.
    /// </summary>
    public static int RestoreIcon(TrayEntry entry)
    {
        var msg = RegisterWindowMessage("TaskbarCreated");
        var posted = 0;
        foreach (var hwnd in WindowsOf(entry))
            if (PostMessage(hwnd, msg, IntPtr.Zero, IntPtr.Zero))
                posted++;
        return posted;
    }

    /// <summary>Cierra todos los procesos del ejecutable. Devuelve cuántos se cerraron.</summary>
    public static int CloseApplication(TrayEntry entry)
    {
        var closed = 0;
        foreach (var p in ProcessesOf(entry))
        {
            try
            {
                p.Kill();
                closed++;
            }
            catch
            {
                // Sin permisos (proceso elevado) o ya cerrado.
            }
        }
        return closed;
    }

    /// <summary>Quita el icono de todas las apps de la lista que estén en ejecución.</summary>
    public static void ApplyHiddenList(ISet<string> hidden)
    {
        foreach (var entry in TrayRegistry.Read())
        {
            if (entry.Uid is null || !hidden.Contains(entry.ExecutablePath))
                continue;
            try
            {
                if (IsRunning(entry))
                    TryRemoveIcon(entry);
            }
            catch
            {
                // Siguiente icono.
            }
        }
    }
}
