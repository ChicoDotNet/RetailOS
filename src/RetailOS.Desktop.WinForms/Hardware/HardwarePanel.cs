using System.ComponentModel;
using System.Globalization;
using RetailOS.Application.Hardware;
using RetailOS.Desktop.WinForms.Hardware;

namespace RetailOS.Desktop.WinForms;

/// <summary>Explicit user-initiated hardware diagnostics; no automatic weighing, printing, drawer pulse or cutter.</summary>
internal sealed class HardwarePanel : UserControl
{
    private readonly ComboBox ports = new() { Width = 140, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Puerto COM de báscula" };
    private readonly ComboBox baud = new() { Width = 130, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Velocidad serial" };
    private readonly TextBox capacity = new() { Width = 100, Text = "15", AccessibleName = "Capacidad máxima en kilogramos" };
    private readonly Button refreshPorts = new() { Text = "Actualizar puertos", AutoSize = true };
    private readonly Button readScale = new() { Text = "Leer báscula", AutoSize = true };
    private readonly Button cancelRead = new() { Text = "Cancelar lectura", AutoSize = true, Enabled = false };
    private readonly Label scaleResult = new() { AutoSize = true, Text = "Sin lectura. El protocolo de ejemplo no está asociado a una marca." };
    private readonly ComboBox printers = new() { Width = 320, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Impresora instalada" };
    private readonly ComboBox columns = new() { Width = 100, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Ancho de impresión" };
    private readonly Button refreshPrinters = new() { Text = "Actualizar impresoras", AutoSize = true };
    private readonly Button printTest = new() { Text = "Imprimir diagnóstico", AutoSize = true };
    private readonly Label printerResult = new() { AutoSize = true, Text = "No se ha enviado ningún trabajo de impresión.", MaximumSize = new Size(850, 0) };
    private readonly Label notice = new() { AutoSize = true, MaximumSize = new Size(900, 0),
        Text = "Diagnóstico experimental. La lectura serial utiliza un perfil sintético ST/US/OL, NT, kg/g; no asumas compatibilidad con tu báscula sin conocer su manual. La impresión RAW requiere una térmica compatible con ESC/POS. No abre cajones ni corta papel." };
    private CancellationTokenSource? readCts;
    private bool busy;

    public bool IsBusy => busy;
    /// <summary>Initializes hardware diagnostics for the local workstation.</summary>
    public HardwarePanel()
    {
        Dock = DockStyle.Fill;
        AutoScroll = true;
        Padding = new Padding(16);
        var root = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, RowCount = 3 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var scaleGroup = new GroupBox { Text = "Báscula serial · Solo lectura", Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(12) };
        var scaleLayout = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1 };
        baud.Items.AddRange(new object[] { 1200, 2400, 4800, 9600, 19200, 38400, 57600, 115200 });
        baud.SelectedItem = 9600;
        var scaleControls = Flow(new Label { Text = "Puerto COM", AutoSize = true }, ports,
            refreshPorts, new Label { Text = "Baud", AutoSize = true }, baud,
            new Label { Text = "Capacidad kg", AutoSize = true }, capacity, readScale, cancelRead);
        scaleLayout.Controls.Add(scaleControls);
        scaleLayout.Controls.Add(scaleResult);
        scaleGroup.Controls.Add(scaleLayout);

        var printerGroup = new GroupBox { Text = "Impresora térmica · Trabajo de prueba", Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(12) };
        var printerLayout = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1 };
        columns.Items.AddRange(new object[] { "32 columnas", "48 columnas" });
        columns.SelectedIndex = 0;
        printerLayout.Controls.Add(Flow(printers, refreshPrinters, columns, printTest));
        printerLayout.Controls.Add(printerResult);
        printerGroup.Controls.Add(printerLayout);

        root.Controls.Add(new Label { Text = "Herramientas de diagnóstico de hardware", Font = new Font(Font.FontFamily, 18, FontStyle.Bold), AutoSize = true, Margin = new Padding(0, 0, 0, 12) });
        root.Controls.Add(scaleGroup);
        root.Controls.Add(printerGroup);
        root.Controls.Add(notice);
        Controls.Add(root);

        refreshPorts.Click += (_, _) => RefreshPorts();
        refreshPrinters.Click += (_, _) => RefreshPrinters();
        readScale.Click += async (_, _) => await ReadScaleAsync();
        cancelRead.Click += (_, _) => readCts?.Cancel();
        printTest.Click += async (_, _) => await PrintTestAsync();
        baud.SelectedIndexChanged += (_, _) => scaleResult.Text = "Parámetros modificados. Ejecuta una nueva lectura.";
        RefreshPorts();
        RefreshPrinters();
    }

    private static FlowLayoutPanel Flow(params Control[] controls)
    {
        var result = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Margin = new Padding(0, 6, 0, 6) };
        result.Controls.AddRange(controls);
        return result;
    }

    /// <summary>Cancels the current serial-scale diagnostic read.</summary>
    public void CancelRead() => readCts?.Cancel();

    private void RefreshPorts()
    {
        try
        {
            var selected = ports.SelectedItem as string;
            ports.DataSource = SerialScaleDiagnostics.ListPorts().ToArray();
            if (selected is not null) ports.SelectedItem = selected;
            scaleResult.Text = ports.Items.Count == 0 ? "Windows no reporta puertos COM disponibles." : "Selecciona el puerto conectado a la báscula.";
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            scaleResult.Text = "No se pudieron enumerar los puertos COM.";
            System.Diagnostics.Trace.TraceWarning("RetailOS COM enumeration failed: {0}", ex.GetType().Name);
        }
    }

    private void RefreshPrinters()
    {
        try
        {
            var selected = printers.SelectedItem as string;
            printers.DataSource = RawPrinterTransport.ListPrinters().ToArray();
            if (selected is not null) printers.SelectedItem = selected;
            printerResult.Text = printers.Items.Count == 0 ? "Windows no reporta impresoras instaladas." : "Selecciona una impresora térmica compatible.";
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            printerResult.Text = "No se pudieron enumerar las impresoras.";
            System.Diagnostics.Trace.TraceWarning("RetailOS printer enumeration failed: {0}", ex.GetType().Name);
        }
    }

    private async Task ReadScaleAsync()
    {
        if (busy || ports.SelectedItem is not string port || baud.SelectedItem is not int speed ||
            !decimal.TryParse(capacity.Text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var maxKg) || maxKg <= 0)
        { scaleResult.Text = "Selecciona puerto y velocidad; capacidad debe ser un número positivo en kg (ej. 15)."; return; }
        busy = true;
        readCts = new CancellationTokenSource();
        readScale.Enabled = refreshPorts.Enabled = baud.Enabled = capacity.Enabled = false;
        cancelRead.Enabled = true;
        scaleResult.Text = "Esperando una trama válida (máximo 3 segundos de lectura)…";
        try
        {
            var frame = await SerialScaleDiagnostics.ReadAsync(port, speed, maxKg, readCts.Token);
            scaleResult.Text = frame.Status switch
            {
                ScaleStatus.StableNet when frame.Kilograms is > 0 => $"Lectura neta estable: {frame.Kilograms.Value.ToString("0.000", CultureInfo.InvariantCulture)} kg. No se ha agregado al carrito.",
                ScaleStatus.Unstable => "La báscula reportó peso inestable. No se acepta.",
                ScaleStatus.Overload => "Sobrecarga o capacidad excedida. No se acepta.",
                ScaleStatus.Unsupported => "La trama no es de peso neto (NT). No se acepta.",
                _ => "Trama inválida o lectura cero. No se acepta."
            };
        }
        catch (OperationCanceledException) { scaleResult.Text = "Lectura cancelada."; }
        catch (TimeoutException) { scaleResult.Text = "No llegó una trama completa en el tiempo permitido."; }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            scaleResult.Text = "No se pudo leer el puerto. Comprueba cable, driver, velocidad y que ninguna otra aplicación lo esté usando.";
            System.Diagnostics.Trace.TraceWarning("RetailOS scale read failed: {0}", ex.GetType().Name);
        }
        finally
        {
            readCts.Dispose(); readCts = null; busy = false;
            if (!IsDisposed) readScale.Enabled = refreshPorts.Enabled = baud.Enabled = capacity.Enabled = true;
            if (!IsDisposed) cancelRead.Enabled = false;
        }
    }

    private async Task PrintTestAsync()
    {
        if (busy || printers.SelectedItem is not string selected) { printerResult.Text = "Selecciona una impresora instalada."; return; }
        var confirm = MessageBox.Show(this,
            $"Se enviará un trabajo RAW de diagnóstico a:\n\n{selected}\n\nLa impresora debe admitir ESC/POS. No se abre cajón ni se corta papel. El spooler puede aceptar el trabajo sin confirmar la impresión física. ¿Continuar?",
            "Confirmar impresión de prueba", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (confirm != DialogResult.Yes) return;
        busy = true; printTest.Enabled = refreshPrinters.Enabled = printers.Enabled = false;
        printerResult.Text = "Enviando una sola prueba al spooler de Windows…";
        try
        {
            var width = columns.SelectedIndex == 1 ? 48 : 32;
            var transport = new RawPrinterTransport(selected);
            await PrinterDiagnostics.PrintAsync(transport, Environment.MachineName, width);
            printerResult.Text = "Windows aceptó el trabajo. Verifica físicamente la impresión; no se garantiza que el modelo interprete ESC/POS.";
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            printerResult.Text = "No se pudo confirmar el envío. Revisa la cola y la conexión antes de reintentar para evitar duplicados.";
            System.Diagnostics.Trace.TraceWarning("RetailOS diagnostic print failed: {0}", ex.GetType().Name);
        }
        finally
        {
            busy = false;
            if (!IsDisposed) printTest.Enabled = refreshPrinters.Enabled = printers.Enabled = true;
        }
    }
}
