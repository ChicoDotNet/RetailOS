using System.Globalization;
using RetailOS.Application.Sales;
using RetailOS.Desktop.WinForms.Branch;

namespace RetailOS.Desktop.WinForms;

/// <summary>Local cash shift training dialog. Never captures a payment or posts a sale.</summary>
internal sealed class CashShiftDialog : Form
{
    private readonly ICashShiftClient service;
    private readonly CultureInfo culture = CultureInfo.GetCultureInfo("es-MX");
    private readonly Label summary = new() { AutoSize = true, MaximumSize = new Size(580, 0), Text = "Consultando turno…" };
    private readonly Label feedback = new() { AutoSize = true, MaximumSize = new Size(580, 0) };
    private readonly TextBox opening = new() { Width = 100, Text = "0", AccessibleName = "Fondo inicial MXN" };
    private readonly TextBox amount = new() { Width = 100, Text = "0", AccessibleName = "Importe del movimiento MXN" };
    private readonly TextBox reason = new() { Width = 260, MaxLength = 250, AccessibleName = "Motivo del movimiento" };
    private readonly TextBox counted = new() { Width = 100, Text = "0", AccessibleName = "Efectivo contado MXN" };
    private readonly Button refresh = new() { Text = "Consultar turno", AutoSize = true };
    private readonly Button open = new() { Text = "Abrir turno", AutoSize = true };
    private readonly Button cashIn = new() { Text = "Registrar entrada", AutoSize = true };
    private readonly Button cashOut = new() { Text = "Registrar salida", AutoSize = true };
    private readonly Button close = new() { Text = "Cerrar turno", AutoSize = true };
    private CashShiftInfo? current;
    private Guid openingId = Guid.NewGuid();
    private decimal? pendingOpening;
    private DrawerMovementCommand? pendingMovement;
    private bool busy;
    private bool canOpen;

    internal CashShiftDialog(CashShiftService service, string token)
        : this(new LocalCashShiftClient(service, token)) { }

    internal CashShiftDialog(ICashShiftClient service)
    {
        this.service = service;
        Text = "RetailOS · Turno de caja · Entrenamiento I12";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(650, 480);
        Size = new Size(690, 540);
        Font = new Font("Segoe UI", 10);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, AutoScroll = true, Padding = new Padding(18) };
        root.Controls.Add(new Label { Text = "Caja local de entrenamiento", Font = new Font("Segoe UI", 18, FontStyle.Bold), AutoSize = true });
        root.Controls.Add(new Label { Text = "Solo datos de prueba. No registra ventas ni realiza cargos bancarios.", AutoSize = true });
        root.Controls.Add(summary);
        root.Controls.Add(refresh);
        root.Controls.Add(Row(new Label { Text = "Fondo inicial", AutoSize = true }, opening, open));
        root.Controls.Add(Row(new Label { Text = "Importe", AutoSize = true }, amount, new Label { Text = "Motivo", AutoSize = true }, reason));
        root.Controls.Add(Row(cashIn, cashOut));
        root.Controls.Add(Row(new Label { Text = "Efectivo contado", AutoSize = true }, counted, close));
        root.Controls.Add(feedback);
        Controls.Add(root);
        refresh.Click += async (_, _) => await RunAsync(RefreshAsync);
        open.Click += async (_, _) => await OpenAsync();
        cashIn.Click += async (_, _) => await MoveAsync(false);
        cashOut.Click += async (_, _) => await MoveAsync(true);
        close.Click += async (_, _) => await CloseAsync();
        FormClosing += (_, e) => { if (busy) e.Cancel = true; };
        Shown += async (_, _) => await RunAsync(RefreshAsync);
        SetControls();
    }
    private static FlowLayoutPanel Row(params Control[] items)
    {
        var row = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, WrapContents = true };
        row.Controls.AddRange(items);
        return row;
    }
    private bool ReadAmount(TextBox field, out decimal value) =>
        decimal.TryParse(field.Text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite,
            culture, out value) && value >= 0 && decimal.Round(value, 2) == value;
    private void SetControls()
    {
        var active = current is { ClosedAtUtc: null };
        refresh.Enabled = !busy;
        opening.Enabled = open.Enabled = !busy && canOpen;
        amount.Enabled = reason.Enabled = cashIn.Enabled = cashOut.Enabled = counted.Enabled = close.Enabled = !busy && active;
    }
    private async Task RunAsync(Func<Task> operation)
    {
        if (busy || IsDisposed) return;
        busy = true; SetControls(); UseWaitCursor = true;
        feedback.Text = "Procesando…";
        try { await operation(); }
        catch (Exception ex)
        {
            canOpen = false;
            feedback.Text = "No se pudo confirmar el resultado. Consulta el turno antes de repetir; no registres una nueva operación a ciegas.";
            System.Diagnostics.Trace.TraceWarning("RetailOS cash shift operation failed: {0}", ex.GetType().Name);
        }
        finally { busy = false; UseWaitCursor = false; if (!IsDisposed) SetControls(); }
    }
    private async Task RefreshAsync()
    {
        var result = await Task.Run(() => service.CurrentAsync());
        if (result.Status == CashShiftStatus.NotFound)
        {
            current = null; canOpen = true;
            summary.Text = "Sin turno abierto en este dispositivo.";
            feedback.Text = "Puedes registrar un fondo inicial de prueba.";
            return;
        }
        Apply(result);
    }
    private void Apply(CashShiftResult result)
    {
        if (result.Value is { } value)
        {
            current = value; canOpen = value.ClosedAtUtc is not null;
            summary.Text = $"Turno {value.Id.ToString("N")[..8]} · {(value.ClosedAtUtc is null ? "Abierto" : "Cerrado")}\n" +
                $"Fondo: {value.OpeningFloat.ToString("C2", culture)} · Entradas: {value.CashIn.ToString("C2", culture)} · Salidas: {value.CashOut.ToString("C2", culture)}\n" +
                $"Efectivo esperado: {value.Expected.ToString("C2", culture)}" +
                (value.Difference is decimal variance ? $" · Diferencia: {variance.ToString("C2", culture)}" : "");
        }
        if (result.Status == CashShiftStatus.Denied)
        {
            current = null; canOpen = false; summary.Text = "Turno no disponible para esta sesión.";
        }
        feedback.Text = result.Status switch
        {
            CashShiftStatus.Success => "Operación confirmada.",
            CashShiftStatus.AlreadyRecorded => "Ya estaba registrada; no se duplicó.",
            CashShiftStatus.Denied => "Sesión sin permiso o turno de otro usuario. No se modificó.",
            CashShiftStatus.Invalid => "Datos inválidos. Revisa importe y motivo.",
            CashShiftStatus.InsufficientCash => "La salida excedería el efectivo disponible.",
            CashShiftStatus.NotFound => "No se encontró el turno.",
            _ => "Conflicto. Consulta el turno antes de reintentar."
        };
    }
    private Task OpenAsync()
    {
        if (!ReadAmount(opening, out var value)) { feedback.Text = "Ingresa un fondo no negativo en centavos."; return Task.CompletedTask; }
        if (pendingOpening is decimal previous && previous != value)
        { feedback.Text = "Hay una apertura sin confirmar. Consulta el turno o repite el mismo fondo."; return Task.CompletedTask; }
        pendingOpening = value;
        return RunAsync(async () =>
        {
            var result = await Task.Run(() => service.OpenAsync(openingId, value));
            Apply(result);
            if (result.Status is CashShiftStatus.Success or CashShiftStatus.AlreadyRecorded)
            { pendingOpening = null; openingId = Guid.NewGuid(); }
        });
    }
    private Task MoveAsync(bool outgoing)
    {
        if (current is not { ClosedAtUtc: null } shift || !ReadAmount(amount, out var value) || value <= 0 || string.IsNullOrWhiteSpace(reason.Text))
        { feedback.Text = "Ingresa importe positivo y motivo."; return Task.CompletedTask; }
        var delta = outgoing ? -value : value;
        var detail = reason.Text.Trim();
        if (pendingMovement is { } previous && (previous.ShiftId != shift.Id || previous.Delta != delta || previous.Reason != detail))
        { feedback.Text = "Hay un movimiento sin confirmar. Repite exactamente sus datos o revisa el turno."; return Task.CompletedTask; }
        var command = pendingMovement ??= new DrawerMovementCommand(Guid.NewGuid(), shift.Id, delta, detail);
        return RunAsync(async () =>
        {
            var result = await Task.Run(() => service.MoveAsync(command));
            Apply(result);
            if (result.Status is CashShiftStatus.Success or CashShiftStatus.AlreadyRecorded or CashShiftStatus.Invalid or CashShiftStatus.InsufficientCash)
            {
                pendingMovement = null;
                if (result.Status is CashShiftStatus.Success or CashShiftStatus.AlreadyRecorded) { amount.Text = "0"; reason.Clear(); }
            }
        });
    }
    private Task CloseAsync()
    {
        if (current is not { ClosedAtUtc: null } shift || !ReadAmount(counted, out var value))
        { feedback.Text = "Ingresa efectivo contado en centavos."; return Task.CompletedTask; }
        if (pendingMovement is not null) { feedback.Text = "Confirma el movimiento pendiente antes de cerrar."; return Task.CompletedTask; }
        if (MessageBox.Show(this, "El cierre conserva la diferencia entre efectivo esperado y contado. ¿Cerrar este turno de prueba?",
            "Confirmar corte", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
        { feedback.Text = "Cierre cancelado."; return Task.CompletedTask; }
        return RunAsync(async () => Apply(await Task.Run(() => service.CloseAsync(shift.Id, value))));
    }
}
