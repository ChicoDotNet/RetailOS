using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using RetailOS.Application.Inventory;

namespace RetailOS.Desktop.WinUI;

public sealed partial class MainWindow
{
    private SupplierReturnService? supplierReturns;
    private SupplierReturnDraft? pendingSupplierReturn;
    private SupplierCreditDraft? pendingSupplierCredit;

    private sealed record ReturnLineDisplay(PurchaseReceiptLineInfo Line, string ProductLabel)
    {
        public string Label => $"{ProductLabel} · recibido {Line.PurchaseQuantity:G29} {Line.PurchaseUnit}";
    }
    private sealed record ReturnDisplay(SupplierReturnInfo Return)
    {
        public string Label => $"{Return.RecordedAtUtc.LocalDateTime:g} · {Return.Quantity:G29} {Return.PurchaseUnit} · neto {Return.NetAmount:C2} · {Return.Reason}";
    }

    private void ResetReturnSelection()
    {
        SupplierReturnLine.ItemsSource = null;
        SupplierReturnList.ItemsSource = null;
        SupplierReturnSummary.Text = "";
        if (pendingSupplierReturn is null) SupplierReturnQuantity.Text = SupplierReturnReason.Text = "";
        if (pendingSupplierCredit is null) SupplierCreditAmount.Text = "";
    }

    private void ResetSupplierReturnWorkspace()
    {
        pendingSupplierReturn = null; pendingSupplierCredit = null;
        ResetReturnSelection();
        SupplierCreditReference.Text = SupplierCreditDate.Text = "";
    }

    private async Task LoadSupplierReturnsAsync(SupplierReturnService service, string token, Guid receiptId, Guid? select = null)
    {
        var result = await Task.Run(() => service.ListAsync(token, receiptId));
        if (token != sessionToken || (PurchaseReceiptList.SelectedItem as ReceiptDisplay)?.Receipt.Id != receiptId) return;
        var rows = result.Value?.Select(x => new ReturnDisplay(x)).ToArray();
        SupplierReturnList.ItemsSource = rows;
        SupplierReturnList.SelectedItem = rows?.FirstOrDefault(x => x.Return.Id == select);
        SupplierReturnSummary.Text = result.Value is null ? "" : $"{result.Value.Count} devoluciones · neto devuelto {result.Value.Sum(x => x.NetAmount).ToString("C2", culture)}. No equivale a crédito aplicado.";
        InventoryFeedback.Text = InventoryMessage(result.Status, "Historial de devoluciones consultado.");
    }

    private async void SupplierReturnHistory_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || PurchaseReceiptList.SelectedItem is not ReceiptDisplay receipt) return;
        await RunInventoryAsync(async (service, token) =>
        {
            if (supplierReturns is { } returns) await LoadSupplierReturnsAsync(returns, token, receipt.Receipt.Id);
        });
    }

    private async void SupplierReturnRecord_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || PurchaseReceiptList.SelectedItem is not ReceiptDisplay receipt ||
            SupplierReturnLine.SelectedItem is not ReturnLineDisplay line ||
            !TryInventoryNumber(SupplierReturnQuantity.Text, out var quantity) || quantity <= 0)
        { InventoryFeedback.Text = "Selecciona recepción, partida, cantidad y motivo."; return; }
        var draft = new SupplierReturnDraft(pendingSupplierReturn?.Id ?? Guid.NewGuid(), receipt.Receipt.Id,
            line.Line.OrderLineId, quantity, SupplierReturnReason.Text.Trim());
        if (pendingSupplierReturn is not null && pendingSupplierReturn != draft)
        { InventoryFeedback.Text = "Hay una devolución sin confirmar. Repite exactamente los datos originales."; return; }
        var tokenAtConfirmation = sessionToken;
        var dialog = new ContentDialog { XamlRoot = ShellRoot.XamlRoot, Title = "Confirmar devolución física",
            Content = $"Confirma que ya entregaste al proveedor {quantity:G29} {line.Line.PurchaseUnit}. Se descontará inventario, no deuda.",
            PrimaryButtonText = "Registrar devolución", CloseButtonText = "Cancelar", DefaultButton = ContentDialogButton.Close };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || tokenAtConfirmation != sessionToken) return;
        await RunInventoryAsync(async (service, token) =>
        {
            if (supplierReturns is not { } returns) return;
            pendingSupplierReturn = draft;
            var result = await Task.Run(() => returns.RecordAsync(token, draft));
            if (token != sessionToken) return;
            pendingSupplierReturn = null;
            if (result.Status is InventoryStatus.Success or InventoryStatus.AlreadyRecorded)
            {
                SupplierReturnQuantity.Text = SupplierReturnReason.Text = "";
                await LoadSupplierReturnsAsync(returns, token, draft.ReceiptId, draft.Id);
            }
            InventoryFeedback.Text = InventoryMessage(result.Status, "Devolución física registrada; cuenta por pagar sin cambios.");
        });
    }

    private void SupplierReturnSelection_Changed(object sender, SelectionChangedEventArgs args)
    {
        if (!initialized || pendingSupplierCredit is not null) return;
        SupplierCreditAmount.Text = SupplierReturnList.SelectedItem is ReturnDisplay selected
            ? selected.Return.NetAmount.ToString("0.00", culture) : "";
    }

    private async void SupplierCreditRecord_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || PayableList.SelectedItem is not PayableDisplay account ||
            SupplierReturnList.SelectedItem is not ReturnDisplay selected || !account.Account.ReceiptIds.Contains(selected.Return.ReceiptId) ||
            !TryPurchaseDate(SupplierCreditDate.Text, out var issue) || !TryInventoryNumber(SupplierCreditAmount.Text, out var amount))
        { InventoryFeedback.Text = "Selecciona cuenta y devolución de la misma recepción; captura fecha, referencia e importe."; return; }
        var draft = new SupplierCreditDraft(pendingSupplierCredit?.Id ?? Guid.NewGuid(), account.Account.Id, selected.Return.Id,
            SupplierCreditReference.Text.Trim().ToUpperInvariant(), issue, amount);
        if (pendingSupplierCredit is not null && pendingSupplierCredit != draft)
        { InventoryFeedback.Text = "Hay una nota de crédito sin confirmar. Repite los datos originales."; return; }
        var tokenAtConfirmation = sessionToken;
        var dialog = new ContentDialog { XamlRoot = ShellRoot.XamlRoot, Title = "Confirmar nota de crédito",
            Content = "Confirma que el proveedor ya emitió la nota de crédito por la devolución indicada. No se valida CFDI ni se realiza transferencia.",
            PrimaryButtonText = "Aplicar crédito", CloseButtonText = "Cancelar", DefaultButton = ContentDialogButton.Close };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || tokenAtConfirmation != sessionToken) return;
        await RunInventoryAsync(async (service, token) =>
        {
            if (supplierPayables is not { } accounting) return;
            pendingSupplierCredit = draft;
            var result = await Task.Run(() => accounting.CreditAsync(token, draft));
            if (token != sessionToken) return;
            pendingSupplierCredit = null;
            if (result.Status is InventoryStatus.Success or InventoryStatus.AlreadyRecorded)
            {
                SupplierCreditReference.Text = SupplierCreditDate.Text = SupplierCreditAmount.Text = "";
                await RefreshPayablesAsync(accounting, token, draft.PayableId);
            }
            InventoryFeedback.Text = result.Status == InventoryStatus.Conflict
                ? "Crédito incompatible, duplicado o superior al saldo. Si existe saldo a favor, concilia manualmente; no se modificó la cuenta."
                : InventoryMessage(result.Status, "Nota de crédito aplicada; caja e inventario sin cambios.");
        });
    }
}
