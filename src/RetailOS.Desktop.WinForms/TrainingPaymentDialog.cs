using System.Globalization;
using RetailOS.Domain.Sales;

namespace RetailOS.Desktop.WinForms;

/// <summary>Simulated tender capture only. Never sends a bank request or asks for a card number.</summary>
internal sealed class TrainingPaymentDialog : Form
{
    private readonly CultureInfo culture = CultureInfo.GetCultureInfo("es-MX");
    private readonly TextBox cash = new() { Width = 140, AccessibleName = "Efectivo recibido" };
    private readonly TextBox card = new() { Width = 140, Text = "0", AccessibleName = "Importe tarjeta simulada" };
    private readonly TextBox transfer = new() { Width = 140, Text = "0", AccessibleName = "Importe transferencia simulada" };
    private readonly TextBox cardReference = new() { Width = 240, MaxLength = 100, PlaceholderText = "TEST-TARJETA-001", AccessibleName = "Referencia sintética tarjeta" };
    private readonly TextBox transferReference = new() { Width = 240, MaxLength = 100, PlaceholderText = "TEST-TRANSFER-001", AccessibleName = "Referencia sintética transferencia" };
    private readonly Label feedback = new() { AutoSize = true, MaximumSize = new Size(530, 0) };
    private readonly decimal total;
    public decimal CashReceived { get; private set; }
    public IReadOnlyList<Tender>? Tenders { get; private set; }

    internal TrainingPaymentDialog(decimal total)
    {
        this.total = total;
        Text = "Cobro de entrenamiento · MXN";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(590, 420);
        MinimumSize = new Size(590, 420);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 10);
        cash.Text = total.ToString("0.00", culture);
        var ok = new Button { Text = "Registrar venta de prueba", AutoSize = true };
        var cancel = new Button { Text = "Cancelar", AutoSize = true, DialogResult = DialogResult.Cancel };
        var root = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(15) };
        root.Controls.Add(new Label { Text = "Solo entrenamiento: no cobra tarjetas ni transferencias. No introduzcas PAN, CVV, cuentas ni datos reales. Usa referencias TEST- sintéticas. Modifica caja e inventario de prueba.", AutoSize = true, MaximumSize = new Size(530, 0) });
        root.Controls.Add(new Label { Text = $"TOTAL NETO: {total.ToString("C2", culture)}", Font = new Font("Segoe UI", 19, FontStyle.Bold), AutoSize = true });
        root.Controls.Add(Row("Efectivo recibido", cash));
        root.Controls.Add(Row("Tarjeta simulada", card, cardReference));
        root.Controls.Add(Row("Transferencia simulada", transfer, transferReference));
        var balance = new Button { Text = "Ajustar efectivo al saldo", AutoSize = true };
        balance.Click += (_, _) =>
        {
            if (Read(card, out var c) && Read(transfer, out var t))
            {
                try { cash.Text = Math.Max(0, total - checked(c + t)).ToString("0.00", culture); }
                catch (OverflowException) { feedback.Text = "Importe fuera de rango."; }
            }
        };
        root.Controls.Add(balance);
        var actions = new FlowLayoutPanel { AutoSize = true }; actions.Controls.AddRange([ok, cancel]);
        root.Controls.Add(actions); root.Controls.Add(feedback); Controls.Add(root);
        AcceptButton = ok; CancelButton = cancel;
        ok.Click += (_, _) => Confirm();
        cash.TextChanged += (_, _) => Preview();
        card.TextChanged += (_, _) => Preview();
        transfer.TextChanged += (_, _) => Preview();
        cardReference.TextChanged += (_, _) => Preview();
        transferReference.TextChanged += (_, _) => Preview();
        Preview();
    }
    private static FlowLayoutPanel Row(string title, params Control[] fields)
    {
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        row.Controls.Add(new Label { Text = title, Width = 155, Margin = new Padding(3, 6, 3, 3) });
        row.Controls.AddRange(fields);
        return row;
    }
    private bool Read(TextBox box, out decimal value) => decimal.TryParse(box.Text, NumberStyles.AllowDecimalPoint |
        NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, culture, out value) && value >= 0 && decimal.Round(value, 2) == value;
    private static bool IsTestReference(string value) => value.StartsWith("TEST-", StringComparison.OrdinalIgnoreCase) &&
        value.Length is >= 6 and <= 100 && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');
    private bool TrySettlement(out decimal cashAmount, out IReadOnlyList<Tender> tenders, out CashSettlement? settlement)
    {
        cashAmount = 0; tenders = []; settlement = null;
        if (!Read(cash, out cashAmount) || !Read(card, out var c) || !Read(transfer, out var t))
        { feedback.Text = "Introduce importes no negativos en centavos."; return false; }
        var cr = cardReference.Text.Trim(); var tr = transferReference.Text.Trim();
        if ((c > 0 && !IsTestReference(cr)) || (t > 0 && !IsTestReference(tr)))
        { feedback.Text = "Usa referencias sintéticas TEST- para pagos externos."; return false; }
        var items = new List<Tender>();
        if (cashAmount > 0) items.Add(new(TenderKind.Cash, cashAmount));
        if (c > 0) items.Add(new(TenderKind.Card, c, cr));
        if (t > 0) items.Add(new(TenderKind.Transfer, t, tr));
        try { settlement = CashSettlement.Calculate(total, items); }
        catch (Exception ex) when (ex is ArgumentException or OverflowException)
        { feedback.Text = "Los pagos no liquidan el total o tienen referencias repetidas. El cambio solo puede provenir del efectivo."; return false; }
        tenders = items.ToArray();
        feedback.Text = $"Cambio: {settlement.Change.ToString("C2", culture)} · Efectivo neto: {settlement.NetCash.ToString("C2", culture)}";
        return true;
    }
    private void Preview() => TrySettlement(out _, out _, out _);
    private void Confirm()
    {
        if (!TrySettlement(out var received, out var tenders, out _)) return;
        CashReceived = received;
        Tenders = tenders.All(x => x.Kind == TenderKind.Cash) ? null : tenders;
        DialogResult = DialogResult.OK;
    }
}
