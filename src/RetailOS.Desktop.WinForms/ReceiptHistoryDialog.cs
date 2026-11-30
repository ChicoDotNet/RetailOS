using System.Globalization;
using RetailOS.Application.Sales;
using RetailOS.Application.Branch;
using RetailOS.Desktop.WinForms.Branch;

namespace RetailOS.Desktop.WinForms;

/// <summary>Read confirmed training receipts and issue one compensating full cash refund.</summary>
internal sealed class ReceiptHistoryDialog : Form
{
    private readonly IReceiptClient checkout;
    private readonly RefundService? refunds;
    private readonly string? token;
    private readonly CultureInfo culture = CultureInfo.GetCultureInfo("es-MX");
    private readonly ListBox sales = new() { Dock = DockStyle.Fill, DisplayMember = "Label", AccessibleName = "Ventas de entrenamiento" };
    private readonly TextBox details = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, AccessibleName = "Detalle del comprobante" };
    private readonly TextBox reason = new() { Width = 250, MaxLength = 250, AccessibleName = "Motivo de devolución" };
    private readonly CheckBox restock = new() { Text = "Toda la mercancía es apta para reingreso", AutoSize = true, Checked = false };
    private readonly Button refund = new() { Text = "Devolver venta completa", AutoSize = true };
    private readonly Button refresh = new() { Text = "Actualizar historial", AutoSize = true };
    private readonly TextBox lookupId = new() { Width = 300, MaxLength = 36, AccessibleName = "Folio completo de la venta" };
    private readonly Button lookup = new() { Text = "Consultar folio", AutoSize = true };
    private readonly Label feedback = new() { AutoSize = true, MaximumSize = new Size(780, 0), Text = "Consultando historial…" };
    private readonly Dictionary<Guid, TrainingRefundReceipt> confirmed = new();
    private WindowsPendingSaleStore? journal;
    private Uri? journalEndpoint;
    private Guid journalTerminalId;
    private string? journalUsername;
    private RefundCommand? pending;
    private bool busy;
    private bool loaded;

    private sealed record SaleChoice(TrainingReceipt Receipt, string Label);

    internal ReceiptHistoryDialog(CheckoutService checkout, RefundService? refunds, string token)
        : this(new LocalReceiptClient(checkout, token), refunds, token) { }

    internal ReceiptHistoryDialog(BranchServiceClient client)
        : this(new RemoteReceiptClient(client), null, null) { }

    internal ReceiptHistoryDialog(BranchServiceClient client, WindowsPendingSaleStore store,
        Uri endpoint, Guid terminalId, string username)
        : this(new RemoteReceiptClient(client), null, null)
    {
        journal = store;
        journalEndpoint = endpoint;
        journalTerminalId = terminalId;
        journalUsername = username;
    }

    private ReceiptHistoryDialog(IReceiptClient checkout, RefundService? refunds, string? token)
    {
        this.checkout = checkout; this.refunds = refunds; this.token = token;
        Text = "RetailOS · Historial y devoluciones · Entrenamiento";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(730, 520);
        Size = new Size(950, 580);
        Font = new Font("Segoe UI", 10);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Padding = new Padding(14) };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(new Label { Text = "Ventas locales de entrenamiento · efectivo, sin impuestos ni CFDI", AutoSize = true }, 0, 0);
        var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        split.Controls.Add(sales, 0, 0); split.Controls.Add(details, 1, 0);
        root.Controls.Add(split, 0, 1);
        root.Controls.Add(Row(refresh, new Label { Text = "Motivo", AutoSize = true }, reason), 0, 2);
        root.Controls.Add(Row(new Label { Text = "Folio de venta", AutoSize = true }, lookupId, lookup), 0, 3);
        root.Controls.Add(Row(restock, refund), 0, 4);
        root.Controls.Add(feedback, 0, 5);
        Controls.Add(root);
        sales.SelectedIndexChanged += (_, _) => RenderSelection();
        refresh.Click += async (_, _) => await RunAsync(RefreshAsync);
        lookup.Click += async (_, _) => await RunAsync(LookupAsync);
        refund.Click += async (_, _) => await RefundAsync();
        FormClosing += (_, e) => { if (busy) e.Cancel = true; };
        Shown += async (_, _) => await RunAsync(RefreshAsync);
        SetControls();
    }

    private static FlowLayoutPanel Row(params Control[] children)
    {
        var row = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
        row.Controls.AddRange(children);
        return row;
    }
    private string Money(decimal value) => value.ToString("C2", culture);
    private TrainingReceipt? Selected => (sales.SelectedItem as SaleChoice)?.Receipt;
    private void SetControls()
    {
        refresh.Enabled = lookup.Enabled = lookupId.Enabled = !busy; sales.Enabled = !busy && loaded;
        var selected = Selected;
        var allow = !busy && loaded && refunds is not null && selected is not null && !confirmed.ContainsKey(selected.SaleId);
        refund.Enabled = reason.Enabled = restock.Enabled = allow;
    }
    private async Task RunAsync(Func<Task> action)
    {
        if (busy || IsDisposed) return;
        busy = true; SetControls(); UseWaitCursor = true;
        feedback.Text = "Procesando…";
        try { await action(); }
        catch (Exception ex)
        {
            loaded = false;
            feedback.Text = "Resultado no confirmado. Actualiza el historial antes de repetir. No entregues efectivo dos veces.";
            System.Diagnostics.Trace.TraceWarning("RetailOS receipt history failed: {0}", ex.GetType().Name);
        }
        finally { busy = false; UseWaitCursor = false; if (!IsDisposed) SetControls(); }
    }
    private async Task RefreshAsync()
    {
        var selected = Selected?.SaleId;
        var list = await Task.Run(() => checkout.PendingAsync());
        var returned = refunds is null ? Array.Empty<TrainingRefundReceipt>() : await Task.Run(() => refunds.ListAsync(token!));
        confirmed.Clear();
        foreach (var item in returned) confirmed[item.SaleId] = item;
        if (pending is not null && confirmed.ContainsKey(pending.SaleId)) pending = null;
        sales.DataSource = list.Select(x => new SaleChoice(x,
            $"{x.AtUtc.LocalDateTime:g} · {x.SaleId.ToString("N")[..8]} · {Money(x.Total)}" +
            (confirmed.ContainsKey(x.SaleId) ? " · DEVUELTA" : ""))).ToArray();
        if (selected is Guid id && sales.DataSource is SaleChoice[] choices)
            sales.SelectedItem = choices.FirstOrDefault(x => x.Receipt.SaleId == id);
        loaded = true;
        RenderSelection();
        feedback.Text = refunds is null ? "Solo consulta. Se requiere un usuario autorizado para devolver." :
            $"{list.Count} ventas consultadas. Las devoluciones requieren el turno original abierto.";
        if (journal is not null && journalEndpoint is not null && journalUsername is not null)
        {
            var unresolved = journal.List(journalEndpoint, journalTerminalId, journalUsername);
            if (unresolved.Count > 0)
            {
                if (string.IsNullOrWhiteSpace(lookupId.Text)) lookupId.Text = unresolved[0].SaleId.ToString("D");
                feedback.Text += $" {unresolved.Count} folio(s) de cobro pendiente(s) de aclaración; consulta el GUID completo antes de vender nuevamente.";
            }
        }
    }
    private async Task LookupAsync()
    {
        if (!Guid.TryParse(lookupId.Text.Trim(), out var id) || id == Guid.Empty)
        { feedback.Text = "Escribe el folio completo (GUID) mostrado por la caja."; return; }
        var receipt = await checkout.FindAsync(id);
        if (receipt is null)
        { feedback.Text = "No hay una venta confirmada con ese folio para este usuario y caja."; return; }
        var choices = (sales.DataSource as SaleChoice[] ?? []).ToList();
        if (!choices.Any(x => x.Receipt.SaleId == id))
            choices.Insert(0, new SaleChoice(receipt, $"{receipt.AtUtc.LocalDateTime:g} · {receipt.SaleId.ToString("N")[..8]} · {Money(receipt.Total)} · RECUPERADA"));
        sales.DataSource = choices.ToArray();
        sales.SelectedItem = choices.Single(x => x.Receipt.SaleId == id);
        loaded = true;
        RenderSelection();
        if (journal is not null && journalEndpoint is not null && journalUsername is not null &&
            journal.List(journalEndpoint, journalTerminalId, journalUsername).Any(x => x.SaleId == id))
            journal.Remove(id);
        feedback.Text = "Cobro confirmado en el servidor. No lo repitas: este folio ya está registrado.";
    }

    private void RenderSelection()
    {
        if (Selected is not { } sale) { details.Clear(); SetControls(); return; }
        var text = new System.Text.StringBuilder();
        text.AppendLine("COMPROBANTE DE ENTRENAMIENTO — NO FISCAL");
        text.AppendLine($"Venta: {sale.SaleId}");
        text.AppendLine($"Fecha: {sale.AtUtc.LocalDateTime:g}");
        foreach (var line in sale.Lines)
            text.AppendLine($"{line.Sku} · {line.Name} · {line.Quantity:G29} {line.Unit} × {Money(line.UnitPrice)} = {Money(line.Net)}");
        text.AppendLine($"TOTAL NETO: {Money(sale.Total)}");
        text.AppendLine($"Recibido: {Money(sale.CashReceived)} · Cambio: {Money(sale.Change)}");
        if (confirmed.TryGetValue(sale.SaleId, out var returned))
        {
            text.AppendLine($"DEVUELTA: {Money(returned.Total)}");
            text.AppendLine($"Folio devolución: {returned.RefundId}");
            text.AppendLine($"Reingreso: {(returned.Restock ? "Sí" : "No")} · {returned.Reason}");
        }
        details.Text = text.ToString();
        SetControls();
    }
    private Task RefundAsync()
    {
        if (refunds is null || Selected is not { } sale || string.IsNullOrWhiteSpace(reason.Text))
        { feedback.Text = "Selecciona una venta e indica el motivo."; return Task.CompletedTask; }
        var why = reason.Text.Trim();
        var restore = restock.Checked;
        if (pending is not null && (pending.SaleId != sale.SaleId || pending.Reason != why || pending.Restock != restore))
        { feedback.Text = "Hay una devolución sin confirmar. Consulta el historial o repite sus datos exactos."; return Task.CompletedTask; }
        if (MessageBox.Show(this, $"Registrar devolución de entrenamiento de {Money(sale.Total)}. " +
            (restore ? "Se reingresará toda la mercancía. " : "No se reingresará mercancía. ") +
            "No modifica la venta original. ¿Continuar?", "Confirmar devolución", MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
        { feedback.Text = "Devolución cancelada."; return Task.CompletedTask; }
        var command = pending ??= new RefundCommand(Guid.NewGuid(), sale.SaleId, why, restore);
        return RunAsync(async () =>
        {
            var outcome = await Task.Run(() => refunds.CommitAsync(token!, command));
            if (outcome.Status is RefundStatus.Success or RefundStatus.AlreadyRecorded)
            {
                pending = null; reason.Clear(); restock.Checked = false;
                await RefreshAsync();
                feedback.Text = $"Devolución confirmada por {Money(outcome.Receipt!.Total)}. No es un pago bancario.";
                return;
            }
            if (outcome.Status != RefundStatus.Conflict) pending = null;
            feedback.Text = outcome.Status switch
            {
                RefundStatus.Denied => "Usuario o sesión sin autorización para esta venta.",
                RefundStatus.NoOpenOriginalShift => "El turno original ya no está abierto.",
                RefundStatus.InsufficientCash => "Efectivo insuficiente en caja; no se devolvió.",
                RefundStatus.StockChanged => "El catálogo o movimiento original cambió. No se reingresó mercancía.",
                RefundStatus.Invalid => "Revisa el motivo y datos.",
                RefundStatus.NotFound => "No se encontró la venta.",
                _ => "Conflicto o devolución previa. Actualiza el historial antes de repetir."
            };
        });
    }
}
