using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using RetailOS.Application.Inventory;

namespace RetailOS.Desktop.WinUI;

public sealed partial class MainWindow
{
    private SupplierPayableService? supplierPayables;
    private SupplierPayableDraft? pendingSupplierPayable;
    private SupplierPaymentDraft? pendingSupplierPayment;

    private sealed record ReceiptDisplay(PurchaseReceiptInfo Receipt)
    {
        public string Label => $"{Receipt.RecordedAtUtc.LocalDateTime:g} · {Receipt.Id:D} · {Receipt.NetTotal:C2}";
    }
    private sealed record PayableDisplay(SupplierPayableInfo Account)
    {
        public string Label => $"{Account.SupplierName} · {Account.Reference} · saldo {Account.Balance:C2} · vence {Account.DueDate:yyyy-MM-dd}";
    }

    private void ResetPayableWorkspace()
    {
        pendingSupplierPayable = null; pendingSupplierPayment = null;
        ResetSupplierReturnWorkspace();
        PurchaseReceiptList.ItemsSource = null; PayableAdditionalReceipts.ItemsSource = null; PurchaseReceiptDetails.Text = "";
        PayableReceiptSelection.Text = "Selecciona una recepción de la orden anterior.";
        PayableList.ItemsSource = null; PayableTotals.Text = ""; PayableDetails.Text = "";
        PayableReference.Text = PayableIssueDate.Text = PayableDueDate.Text = PayableAmount.Text = "";
        PayablePaymentAmount.Text = PayablePaymentDate.Text = PayablePaymentMethod.Text = PayablePaymentReference.Text = "";
    }

    private async void PurchaseReceiptHistory_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || selectedPurchaseOrder is not { } order) return;
        await RunInventoryAsync(async (service, token) =>
        {
            var result = await Task.Run(() => service.ListReceiptsAsync(token, order.Id));
            if (token != sessionToken || selectedPurchaseOrder?.Id != order.Id) return;
            PurchaseReceiptList.ItemsSource = result.Value?.Select(x => new ReceiptDisplay(x)).ToArray();
            InventoryFeedback.Text = InventoryMessage(result.Status, $"{result.Value?.Count ?? 0} recepciones registradas.");
        });
    }

    private void PurchaseReceiptSelection_Changed(object sender, SelectionChangedEventArgs args)
    {
        if (!initialized) return;
        ResetReturnSelection();
        PayableAdditionalReceipts.ItemsSource = null;
        if (PurchaseReceiptList.SelectedItem is not ReceiptDisplay row)
        { PurchaseReceiptDetails.Text = ""; PayableReceiptSelection.Text = "Selecciona una recepción de la orden anterior."; return; }
        var receipt = row.Receipt;
        var names = selectedPurchaseOrder?.Lines.ToDictionary(x => x.Id, x => x.Sku + " · " + x.ProductName);
        SupplierReturnLine.ItemsSource = receipt.Lines.Select(x => new ReturnLineDisplay(x, names?.GetValueOrDefault(x.OrderLineId) ?? x.ProductId.ToString("D"))).ToArray();
        SupplierReturnLine.SelectedIndex = receipt.Lines.Count > 0 ? 0 : -1;
        PurchaseReceiptDetails.Text = string.Join("\n", receipt.Lines.Select(x =>
            $"{names?.GetValueOrDefault(x.OrderLineId) ?? x.ProductId.ToString("D")} · {x.PurchaseQuantity:G29} {x.PurchaseUnit} · neto {x.NetTotal.ToString("C2", culture)}"));
        PayableReceiptSelection.Text = $"Recepción {receipt.Id:D} · neto recibido {receipt.NetTotal.ToString("C2", culture)}";
        PayableAdditionalReceipts.ItemsSource = (PurchaseReceiptList.ItemsSource as ReceiptDisplay[] ?? [])
            .Where(x => x.Receipt.Id != receipt.Id).ToArray();
        if (pendingSupplierPayable is null)
            PayableAmount.Text = receipt.NetTotal.ToString("0.00", culture);
    }

    private void PayableAdditionalReceipts_Changed(object sender, SelectionChangedEventArgs args)
    {
        if (!initialized || pendingSupplierPayable is not null || PurchaseReceiptList.SelectedItem is not ReceiptDisplay primary) return;
        var net = primary.Receipt.NetTotal + PayableAdditionalReceipts.SelectedItems.OfType<ReceiptDisplay>().Sum(x => x.Receipt.NetTotal);
        PayableAmount.Text = net.ToString("0.00", culture);
    }

    private static bool TryPurchaseDate(string value, out DateOnly date) =>
        DateOnly.TryParseExact(value.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    private async void PayableCreate_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy) return;
        if (PurchaseReceiptList.SelectedItem is not ReceiptDisplay row ||
            !TryPurchaseDate(PayableIssueDate.Text, out var issue) || !TryPurchaseDate(PayableDueDate.Text, out var due) ||
            !TryInventoryNumber(PayableAmount.Text, out var amount))
        { InventoryFeedback.Text = "Selecciona recepción, fechas ISO e importe neto exacto."; return; }
        var extra = PayableAdditionalReceipts.SelectedItems.OfType<ReceiptDisplay>().Select(x => x.Receipt.Id).OrderBy(x => x).ToArray();
        var draft = new SupplierPayableDraft(pendingSupplierPayable?.Id ?? Guid.NewGuid(), row.Receipt.Id,
            PayableReference.Text.Trim().ToUpperInvariant(), issue, due, amount, extra);
        if (pendingSupplierPayable is { } pending &&
            (pending != (draft with { AdditionalReceiptIds = pending.AdditionalReceiptIds }) ||
             !(pending.AdditionalReceiptIds ?? []).SequenceEqual(extra)))
        { InventoryFeedback.Text = "Hay una cuenta pendiente de confirmar. Repite los datos originales sin modificarlos."; return; }
        await RunInventoryAsync(async (service, token) =>
        {
            if (supplierPayables is not { } accounting) return;
            pendingSupplierPayable = draft;
            var result = await Task.Run(() => accounting.RecordAsync(token, draft));
            if (token != sessionToken) return;
            pendingSupplierPayable = null; // The response is definitive; exceptions retain the exact command.
            if (result.Status is InventoryStatus.Success or InventoryStatus.AlreadyRecorded)
            {
                PayableReference.Text = PayableIssueDate.Text = PayableDueDate.Text = "";
                PayableAdditionalReceipts.SelectedItems.Clear();
                await RefreshPayablesAsync(accounting, token, result.Value!.Id);
            }
            InventoryFeedback.Text = InventoryMessage(result.Status, "Cuenta neta conciliada; no se ejecutó ningún pago.");
        });
    }

    private async void PayableRefresh_Click(object sender, RoutedEventArgs args)
    {
        await RunInventoryAsync(async (service, token) =>
        {
            if (supplierPayables is { } accounting)
                await RefreshPayablesAsync(accounting, token, (PayableList.SelectedItem as PayableDisplay)?.Account.Id);
        });
    }

    private async Task RefreshPayablesAsync(SupplierPayableService accounting, string token, Guid? selected)
    {
        var result = await Task.Run(() => accounting.ListAsync(token));
        if (token != sessionToken) return;
        if (result.Value is not { } values)
        { InventoryFeedback.Text = InventoryMessage(result.Status, "Cuentas consultadas."); return; }
        var rows = values.Select(x => new PayableDisplay(x)).ToArray();
        PayableList.ItemsSource = rows;
        PayableList.SelectedItem = rows.FirstOrDefault(x => x.Account.Id == selected);
        var today = DateOnly.FromDateTime(DateTime.Today);
        PayableTotals.Text = $"Saldo neto: {values.Sum(x => x.Balance).ToString("C2", culture)} · vencido al {today:yyyy-MM-dd}: " +
            values.Where(x => x.DueDate < today).Sum(x => x.Balance).ToString("C2", culture);
    }

    private void PayableSelection_Changed(object sender, SelectionChangedEventArgs args)
    {
        if (!initialized) return;
        if (PayableList.SelectedItem is not PayableDisplay row) { PayableDetails.Text = ""; return; }
        var account = row.Account;
        PayableDetails.Text = $"Factura {account.Reference} · neto {account.NetAmount.ToString("C2", culture)} · pagado {account.Paid.ToString("C2", culture)} · créditos {account.Credited.ToString("C2", culture)} · saldo {account.Balance.ToString("C2", culture)}"
            + "\nRecepciones: " + string.Join(", ", account.ReceiptIds.Select(x => x.ToString("D")))
            + "\n" + string.Join("\n", account.Payments.Select(x => $"{x.PaidOn:yyyy-MM-dd} · {x.Method} · {x.Reference} · {x.Amount.ToString("C2", culture)}"))
            + "\n" + string.Join("\n", (account.Credits ?? []).Select(x => $"Crédito {x.IssueDate:yyyy-MM-dd} · {x.Reference} · {x.Amount.ToString("C2", culture)}"));
    }

    private async void PayablePayment_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || PayableList.SelectedItem is not PayableDisplay row ||
            !TryPurchaseDate(PayablePaymentDate.Text, out var paidOn) || !TryInventoryNumber(PayablePaymentAmount.Text, out var amount))
        { InventoryFeedback.Text = "Selecciona cuenta, fecha e importe de abono ya realizado."; return; }
        var draft = new SupplierPaymentDraft(pendingSupplierPayment?.Id ?? Guid.NewGuid(), row.Account.Id, amount,
            paidOn, PayablePaymentMethod.Text.Trim(), PayablePaymentReference.Text.Trim());
        if (pendingSupplierPayment is not null && pendingSupplierPayment != draft)
        { InventoryFeedback.Text = "Hay un abono sin confirmar. Repite sus datos originales; no vuelvas a pagar."; return; }
        var dialog = new ContentDialog { XamlRoot = ShellRoot.XamlRoot, Title = "Registrar abono externo",
            Content = $"Confirma que el abono de {amount.ToString("C2", culture)} ya ocurrió fuera de RetailOS. No se ordenará una transferencia ni se retirará efectivo de caja.",
            PrimaryButtonText = "Registrar abono", CloseButtonText = "Cancelar", DefaultButton = ContentDialogButton.Close };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        await RunInventoryAsync(async (service, token) =>
        {
            if (supplierPayables is not { } accounting) return;
            pendingSupplierPayment = draft;
            var result = await Task.Run(() => accounting.PayAsync(token, draft));
            if (token != sessionToken) return;
            pendingSupplierPayment = null;
            if (result.Status is InventoryStatus.Success or InventoryStatus.AlreadyRecorded)
            {
                PayablePaymentAmount.Text = PayablePaymentDate.Text = PayablePaymentMethod.Text = PayablePaymentReference.Text = "";
                await RefreshPayablesAsync(accounting, token, draft.PayableId);
            }
            InventoryFeedback.Text = InventoryMessage(result.Status, "Abono externo registrado; no se movió caja ni inventario.");
        });
    }
}
