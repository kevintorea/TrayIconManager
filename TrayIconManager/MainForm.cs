using Microsoft.Win32;

namespace TrayIconManager;

internal sealed class MainForm : Form
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "TrayIconManager";

    private readonly ListView _list = new();
    private readonly ImageList _images = new();
    private readonly Label _status = new();
    private readonly Button _refresh = new();
    private readonly Button _toArrow = new();
    private readonly Button _toBar = new();
    private readonly Button _remove = new();
    private readonly Button _restore = new();
    private readonly Button _close = new();
    private readonly CheckBox _autostart = new();
    private readonly NumericUpDown _delay = new();
    private readonly GroupBox _settingsBox = new();
    private readonly HashSet<string> _hidden = HiddenStore.Load();

    public MainForm()
    {
        Text = "Tray Icon Manager";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(890, 560);
        Size = new Size(900, 590);
        Font = new Font("Segoe UI", 9F);
        BackColor = Color.FromArgb(248, 249, 251);

        var heading = new Label
        {
            Text = "Iconos del área de notificación",
            Font = new Font("Segoe UI Semibold", 16F),
            AutoSize = true,
            Location = new Point(18, 16)
        };
        var description = new Label
        {
            Text = "Selecciona iconos y pulsa \"Quitar icono\". Con \"Iniciar con Windows\" se quitarán solos al arrancar (ver Ajustes de inicio).",
            AutoSize = true,
            ForeColor = Color.DimGray,
            Location = new Point(20, 49)
        };

        _images.ImageSize = new Size(20, 20);
        _images.ColorDepth = ColorDepth.Depth32Bit;

        _list.Location = new Point(18, 82);
        _list.Size = new Size(846, 330);
        _list.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        _list.View = View.Details;
        _list.FullRowSelect = true;
        _list.MultiSelect = true;
        _list.HideSelection = false;
        _list.SmallImageList = _images;
        _list.Columns.Add("Aplicación / ejecutable", 220);
        _list.Columns.Add("Texto del icono", 250);
        _list.Columns.Add("Visibilidad", 190);
        _list.Columns.Add("Se quita al iniciar", 150);

        SetupButton(_refresh, "Actualizar lista", 18, 424, 130, () => RefreshEntries());
        SetupButton(_toArrow, "Mover a la flecha ^", 158, 424, 170, () => ApplyToSelected(false));
        SetupButton(_toBar, "Mostrar en la barra", 338, 424, 170, () => ApplyToSelected(true));
        SetupButton(_remove, "Quitar icono y recordarlo", 18, 464, 200, RemoveSelected);
        SetupButton(_restore, "Volver a mostrar icono", 228, 464, 180, RestoreSelected);
        SetupButton(_close, "Cerrar aplicación", 418, 464, 150, CloseSelected);

        MigrateAutostart();
        _autostart.Text = "Iniciar con Windows";
        _autostart.AutoSize = true;
        _autostart.Location = new Point(14, 24);
        _autostart.Checked = GetAutostart();
        _autostart.CheckedChanged += (_, _) => SetAutostart(_autostart.Checked);

        var delayLabel = new Label { Text = "Espera:", AutoSize = true, Location = new Point(14, 56) };
        _delay.Minimum = 0;
        _delay.Maximum = 3600;
        _delay.Width = 70;
        _delay.Location = new Point(70, 52);
        _delay.Value = AppSettings.LoadDelaySeconds();
        _delay.ValueChanged += (_, _) => AppSettings.SaveDelaySeconds((int)_delay.Value);
        var unitLabel = new Label { Text = "segundos", AutoSize = true, Location = new Point(146, 56) };

        _settingsBox.Text = "Ajustes de inicio";
        _settingsBox.SetBounds(580, 418, 284, 88);
        _settingsBox.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        _settingsBox.Controls.AddRange([_autostart, delayLabel, _delay, unitLabel]);

        _status.Text = "Preparado.";
        _status.AutoEllipsis = true;
        _status.SetBounds(18, 510, 846, 22);
        _status.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        _status.ForeColor = Color.DimGray;

        Controls.AddRange([heading, description, _list, _refresh, _toArrow, _toBar,
                           _remove, _restore, _close, _settingsBox, _status]);

        Shown += (_, _) => RefreshEntries();
    }

    private static void SetupButton(Button b, string text, int x, int y, int width, Action onClick)
    {
        b.Text = text;
        b.SetBounds(x, y, width, 34);
        b.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        b.Click += (_, _) => onClick();
    }

    // ---- Inicio con Windows ----------------------------------------------------------

    private static bool GetAutostart()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        return key?.GetValue(RunValueName) is string;
    }

    private static void SetAutostart(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            if (key is null) return;
            if (enable)
                key.SetValue(RunValueName, $"\"{Environment.ProcessPath}\" --startup");
            else
                key.DeleteValue(RunValueName, throwOnMissingValue: false);
        }
        catch
        {
            // Sin permisos: no se cambia.
        }
    }

    // Si la versión anterior dejó el arranque con --background, lo pasa a --startup.
    private static void MigrateAutostart()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            if (key?.GetValue(RunValueName) is string v &&
                v.Contains("--background", StringComparison.OrdinalIgnoreCase))
                key.SetValue(RunValueName, $"\"{Environment.ProcessPath}\" --startup");
        }
        catch
        {
            // Se ignora.
        }
    }

    // ---- Lista -----------------------------------------------------------------------

    private static Bitmap LoadIcon(string exePath)
    {
        try
        {
            if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
            {
                using var icon = Icon.ExtractAssociatedIcon(exePath);
                if (icon is not null)
                    return icon.ToBitmap();
            }
        }
        catch
        {
            // Usa el icono genérico.
        }
        return SystemIcons.Application.ToBitmap();
    }

    private List<TrayEntry> SelectedEntries() =>
        _list.SelectedItems.Cast<ListViewItem>().Select(r => r.Tag).OfType<TrayEntry>().ToList();

    private void RefreshEntries(string? statusOverride = null)
    {
        try
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            _images.Images.Clear();

            var entries = TrayRegistry.Read();
            var index = 0;

            foreach (var entry in entries)
            {
                var imageKey = index.ToString();
                using (var bmp = LoadIcon(entry.ExecutablePath))
                    _images.Images.Add(imageKey, bmp);

                var item = new ListViewItem(entry.DisplayName, imageKey) { Tag = entry };
                item.SubItems.Add(entry.Tip);
                item.SubItems.Add(entry.PreferenceText);
                item.SubItems.Add(_hidden.Contains(entry.ExecutablePath) ? "Sí" : "");
                _list.Items.Add(item);
                index++;
            }

            _status.Text = statusOverride
                ?? $"Detectados {entries.Count} iconos. Selecciona filas y pulsa una acción.";
        }
        catch (Exception ex)
        {
            _status.Text = "No se pudo consultar la bandeja: " + ex.Message;
            MessageBox.Show(this,
                "No se pudo leer la lista de iconos.\r\n\r\n" + ex.Message,
                "Tray Icon Manager", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            _list.EndUpdate();
        }
    }

    private void NothingSelected() =>
        MessageBox.Show(this, "Selecciona al menos un icono.", "Tray Icon Manager",
            MessageBoxButtons.OK, MessageBoxIcon.Information);

    // ---- Acciones --------------------------------------------------------------------

    private void ApplyToSelected(bool visible)
    {
        var entries = SelectedEntries();
        if (entries.Count == 0) { NothingSelected(); return; }

        var changed = 0;
        var errors = new List<string>();
        foreach (var entry in entries)
        {
            try
            {
                TrayRegistry.SetVisible(entry.KeyName, visible);
                changed++;
            }
            catch (Exception ex)
            {
                errors.Add(entry.DisplayName + ": " + ex.Message);
            }
        }

        RefreshEntries(visible
            ? $"Icono(s) mostrados en la barra: {changed}."
            : $"Icono(s) movidos a la flecha ^: {changed}.");

        if (errors.Count > 0)
            MessageBox.Show(this, string.Join("\r\n", errors), "Algunos cambios fallaron",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private void RemoveSelected()
    {
        var entries = SelectedEntries();
        if (entries.Count == 0) { NothingSelected(); return; }

        foreach (var entry in entries)
            if (!string.IsNullOrWhiteSpace(entry.ExecutablePath))
                _hidden.Add(entry.ExecutablePath);
        HiddenStore.Save(_hidden);

        var errors = new List<string>();
        foreach (var entry in entries)
        {
            try
            {
                if (entry.Uid is null)
                    errors.Add(entry.DisplayName + ": este icono no tiene UID en el registro.");
                else if (TrayActions.IsRunning(entry))
                    TrayActions.TryRemoveIcon(entry);
            }
            catch (Exception ex)
            {
                errors.Add(entry.DisplayName + ": " + ex.Message);
            }
        }

        RefreshEntries(_autostart.Checked
            ? $"Icono(s) quitados y guardados: se quitarán solos {_delay.Value} s después de iniciar Windows."
            : "Icono(s) quitados y guardados. Marca \"Iniciar con Windows\" para que se quiten solos al arrancar.");

        if (errors.Count > 0)
            MessageBox.Show(this, string.Join("\r\n", errors), "Tray Icon Manager",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private void RestoreSelected()
    {
        var entries = SelectedEntries();
        if (entries.Count == 0) { NothingSelected(); return; }

        foreach (var entry in entries)
            _hidden.Remove(entry.ExecutablePath);
        HiddenStore.Save(_hidden);

        var posted = 0;
        foreach (var entry in entries)
        {
            try { posted += TrayActions.RestoreIcon(entry); }
            catch { }
        }

        RefreshEntries(posted > 0
            ? "Ya no se quitarán al iniciar. Se ha pedido a la aplicación que vuelva a poner su icono; si no aparece, ciérrala y ábrela de nuevo."
            : "Ya no se quitarán al iniciar. La aplicación no está abierta: su icono aparecerá cuando la abras.");
    }

    private void CloseSelected()
    {
        var entries = SelectedEntries();
        if (entries.Count == 0) { NothingSelected(); return; }

        var names = string.Join(", ", entries.Select(e => e.DisplayName).Distinct());
        if (MessageBox.Show(this,
                "Se cerrarán estas aplicaciones (puedes perder datos sin guardar):\r\n\r\n" + names,
                "Cerrar aplicación", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK)
            return;

        var closed = entries.Sum(TrayActions.CloseApplication);
        _status.Text = $"Procesos cerrados: {closed}.";
    }
}
