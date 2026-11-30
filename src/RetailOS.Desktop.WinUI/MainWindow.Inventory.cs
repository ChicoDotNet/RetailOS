using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Application.Inventory;
using RetailOS.Domain.Inventory;
using RetailOS.Persistence.Local;
using RetailOS.Persistence.Local.Inventory;

namespace RetailOS.Desktop.WinUI;

public sealed partial class MainWindow
{
    private InventoryPurchasingService? inventory;
    private AdvancedPurchasingService? advancedPurchasing;
    private AccountsPayableService? accountsPayable;
    private SupplierReturnService? supplierReturns;
    private bool inventoryBusy;
    private bool inventoryCanManage;
    private string? inventorySessionToken;
    private Guid? pendingReceiptId;
    private string? pendingReceiptKey;
    private Guid? pendingAdjustmentId;
    private string? pendingAdjustmentKey;
    private DateTimeOffset? pendingAdjustmentAt;
    private ProductEntry? inventoryProduct;
    private PurchaseOrderInfo? selectedPurchaseOrder;
    private ProductEntry? supplierTermsProduct;
    private SupplierInvoiceInfo? selectedPayable;

    private sealed record PurchaseOrderDisplay(PurchaseOrderInfo Order)
    {
        public string Label => $"{Order.Number} · {Order.SupplierName} · {Order.Status}";
    }
    private sealed record ReceiptDisplay(PurchaseReceiptInfo Receipt)
    {
        public string Label => $"{Receipt.ReceivedAtUtc.LocalDateTime:g} · {Receipt.Id.ToString("N")[..8].ToUpperInvariant()} · {Receipt.Lines.Count} producto(s)";
    }
    private sealed record ReceiptLineDisplay(PurchaseReceiptLineInfo Line)
    {
        public string Label => $"{Line.Sku} · {Line.ProductName} · recibido {Line.StockQuantity:G29} {Line.StockUnit}";
    }
    private sealed record SupplierReturnDisplay(SupplierReturnInfo Return)
    {
        public string Label => $"{Return.OccurredAtUtc.LocalDateTime:g} · {Return.QuantityDelta:G29} · {Return.Reason}";
    }
    private sealed record PayableDisplay(SupplierInvoiceInfo Invoice)
    {
        public string Label => $"{Invoice.Reference} · {Invoice.SupplierName} · vence {Invoice.DueAtUtc.LocalDateTime:d} · saldo {Invoice.Balance:C2} · {Invoice.Status}";
    }
    private sealed record SupplierTermsDisplay(SupplierProductTermsInfo Terms)
    {
        public string Label => $"{(Terms.Preferred ? "★ " : "")}{Terms.SupplierName} · {Terms.UnitCostPerPurchaseUnit:C2} · mín. {Terms.MinimumOrderQuantity:G29} · {Terms.LeadTimeDays} días · v{Terms.Version}" +
            (Terms.Active ? "" : " · inactiva");
    }
    private sealed record StockMovementDisplay(StockMovementInfo Movement)
    {
        public string Label => $"{Movement.Kind} · {Movement.QuantityDelta:+0.###;-0.###;0} {Movement.Unit} · {Movement.OccurredAtUtc.LocalDateTime:g}" +
            (string.IsNullOrWhiteSpace(Movement.Reason) ? "" : $" · {Movement.Reason}");
    }

    private void OnInventoryIdentityChanged(AuthenticatedSession? session)
    {
        var nextToken = session?.Token;
        if (!string.Equals(inventorySessionToken, nextToken, StringComparison.Ordinal))
        {
            inventorySessionToken = nextToken;
            pendingReceiptId = pendingAdjustmentId = null;
            pendingReceiptKey = pendingAdjustmentKey = null;
            pendingAdjustmentAt = null;
        }
        inventoryCanManage = session is not null &&
            LocalPermissions.Allows(session.Role, LocalPermission.ManagePurchasing) &&
            LocalPermissions.Allows(session.Role, LocalPermission.RecordInventory);
        InventoryItem.Visibility = inventoryCanManage ? Visibility.Visible : Visibility.Collapsed;
        InventorySignIn.Visibility = session is null ? Visibility.Visible : Visibility.Collapsed;
        InventoryWorkspace.Visibility = inventoryCanManage ? Visibility.Visible : Visibility.Collapsed;
        if (!inventoryCanManage)
        {
            inventoryProduct = null;
            supplierTermsProduct = null;
            selectedPurchaseOrder = null;
            selectedPayable = null;
            SupplierList.ItemsSource = null;
            PurchaseSupplierInput.ItemsSource = null;
            PurchaseOrderList.ItemsSource = null;
            StockLedgerList.ItemsSource = null;
            SupplierTermsList.ItemsSource = null;
            PayableList.ItemsSource = null;
            SupplierReturnReceiptInput.ItemsSource = SupplierReturnProductInput.ItemsSource = SupplierReturnHistoryList.ItemsSource = null;
            SupplierTermsProductText.Text = "";
            PayableDetails.Text = PayableReconciliationText.Text = "";
            StockResult.Text = "";
        }
        if (session is null) InventoryFeedback.Text = "Inicia sesión como propietario o encargado para administrar compras e inventario.";
    }

    private void InventorySignIn_Click(object sender, RoutedEventArgs args)
        => Navigation.SelectedItem = Navigation.MenuItems.OfType<NavigationViewItem>().First(x => Equals(x.Tag, "settings"));

    private async Task<InventoryPurchasingService?> GetInventoryAsync()
    {
        if (identity is null) return null;
        if (inventory is not null) return inventory;
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RetailOS", "Data", "store.db");
        var store = new LocalStore(path);
        await Task.Run(() => store.InitializeAsync());
        inventory = new InventoryPurchasingService(identity, new LocalInventoryPurchasing(store));
        return inventory;
    }

    private async Task<AdvancedPurchasingService?> GetAdvancedPurchasingAsync()
    {
        if (identity is null) return null;
        if (advancedPurchasing is not null) return advancedPurchasing;
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RetailOS", "Data", "store.db");
        var store = new LocalStore(path);
        await Task.Run(() => store.InitializeAsync());
        advancedPurchasing = new AdvancedPurchasingService(identity, new LocalAdvancedPurchasing(store));
        return advancedPurchasing;
    }

    private async Task<SupplierReturnService?> GetSupplierReturnsAsync()
    {
        if (identity is null) return null;
        if (supplierReturns is not null) return supplierReturns;
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RetailOS", "Data", "store.db");
        var store = new LocalStore(path);
        await Task.Run(() => store.InitializeAsync());
        supplierReturns = new SupplierReturnService(identity, new LocalSupplierReturns(store));
        return supplierReturns;
    }

    private async Task<AccountsPayableService?> GetAccountsPayableAsync()
    {
        if (identity is null) return null;
        if (accountsPayable is not null) return accountsPayable;
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RetailOS", "Data", "store.db");
        var store = new LocalStore(path);
        await Task.Run(() => store.InitializeAsync());
        accountsPayable = new AccountsPayableService(identity, new LocalAccountsPayable(store));
        return accountsPayable;
    }

    private async Task RunInventoryAsync(Func<InventoryPurchasingService, string, Task> work)
    {
        if (inventoryBusy || identity is null || sessionToken is null || !inventoryCanManage) return;
        var token = sessionToken;
        inventoryBusy = true;
        InventoryProgress.IsActive = true;
        InventoryProgress.Visibility = Visibility.Visible;
        InventoryWorkspace.IsHitTestVisible = false;
        try
        {
            var service = await GetInventoryAsync();
            if (service is not null && token == sessionToken) await work(service, token);
        }
        catch (ArgumentException)
        {
            if (token == sessionToken) InventoryFeedback.Text = "Revisa cantidades, unidades, proveedor y motivo del movimiento.";
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Write("Inventory operation failed: " + ex.GetType().Name);
            if (token == sessionToken) InventoryFeedback.Text = "No se pudo confirmar la operación local. Reintenta y consulta el saldo antes de repetir.";
        }
        finally
        {
            inventoryBusy = false;
            InventoryProgress.IsActive = false;
            InventoryProgress.Visibility = Visibility.Collapsed;
            InventoryWorkspace.IsHitTestVisible = true;
        }
    }

    private Task RefreshInventorySafeAsync() => RunInventoryAsync(RefreshInventoryAsync);

    private async Task RefreshInventoryAsync(InventoryPurchasingService service, string token)
    {
        var suppliers = await Task.Run(() => service.ListSuppliersAsync(token));
        var orders = await Task.Run(() => service.ListOrdersAsync(token));
        if (token != sessionToken) return;
        if (suppliers.Status == InventoryStatus.Denied || orders.Status == InventoryStatus.Denied)
        {
            identity?.Logout(token);
            sessionToken = null;
            OnInventoryIdentityChanged(null);
            await RefreshIdentitySafeAsync();
            return;
        }
        if (suppliers.Value is null || orders.Value is null)
        {
            InventoryFeedback.Text = "No se pudieron consultar proveedores y órdenes.";
            return;
        }
        var selectedSupplier = (PurchaseSupplierInput.SelectedItem as SupplierInfo)?.Id;
        SupplierList.ItemsSource = suppliers.Value;
        PurchaseSupplierInput.ItemsSource = suppliers.Value;
        SupplierTermsSupplierInput.ItemsSource = suppliers.Value;
        PayableSupplierInput.ItemsSource = suppliers.Value;
        PurchaseSupplierInput.SelectedItem = suppliers.Value.FirstOrDefault(x => x.Id == selectedSupplier) ?? suppliers.Value.FirstOrDefault();
        if (PayableSupplierInput.SelectedItem is not SupplierInfo payableSupplier || !suppliers.Value.Any(x => x.Id == payableSupplier.Id))
            PayableSupplierInput.SelectedItem = suppliers.Value.FirstOrDefault();
        var selectedOrder = selectedPurchaseOrder?.Id;
        var display = orders.Value.Select(x => new PurchaseOrderDisplay(x)).ToArray();
        PurchaseOrderList.ItemsSource = display;
        PurchaseOrderList.SelectedItem = display.FirstOrDefault(x => x.Order.Id == selectedOrder);
        InventoryFeedback.Text = $"{suppliers.Value.Count} proveedores · {orders.Value.Count} órdenes recientes · almacén principal por sucursal.";
        if (supplierTermsProduct is not null)
        {
            var advanced = await GetAdvancedPurchasingAsync();
            if (advanced is not null && token == sessionToken) await RefreshSupplierTermsAsync(advanced, token);
        }
        var payables = await GetAccountsPayableAsync();
        if (payables is not null && token == sessionToken) await RefreshPayablesAsync(payables, token);
        if (selectedPurchaseOrder is not null && token == sessionToken)
            await RefreshSupplierReturnReceiptsAsync(service, token);
    }

    private async void SupplierCreate_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy) return;
        var draft = new SupplierDraft(SupplierNameInput.Text, SupplierTaxIdInput.Text, SupplierPhoneInput.Text, SupplierEmailInput.Text);
        await RunInventoryAsync(async (service, token) =>
        {
            var result = await Task.Run(() => service.CreateSupplierAsync(token, draft));
            if (token != sessionToken) return;
            InventoryFeedback.Text = InventoryMessage(result.Status, "Proveedor registrado.");
            if (result.Status == InventoryStatus.Success)
            {
                SupplierNameInput.Text = SupplierTaxIdInput.Text = SupplierPhoneInput.Text = SupplierEmailInput.Text = "";
                await RefreshInventoryAsync(service, token);
                PurchaseSupplierInput.SelectedItem = (PurchaseSupplierInput.ItemsSource as IReadOnlyList<SupplierInfo>)?.FirstOrDefault(x => x.Id == result.Value!.Id);
            }
        });
    }

    private async Task RefreshSupplierTermsAsync(AdvancedPurchasingService service, string token)
    {
        if (supplierTermsProduct is null) return;
        var result = await Task.Run(() => service.ListTermsAsync(token, supplierTermsProduct.Product.Id));
        if (token != sessionToken) return;
        if (result.Status != InventoryStatus.Success || result.Value is null)
        { InventoryFeedback.Text = InventoryMessage(result.Status, "Condiciones consultadas."); return; }
        var currentSupplier = (SupplierTermsSupplierInput.SelectedItem as SupplierInfo)?.Id;
        var displays = result.Value.Select(x => new SupplierTermsDisplay(x)).ToArray();
        SupplierTermsList.ItemsSource = displays;
        SupplierTermsList.SelectedItem = displays.FirstOrDefault(x => x.Terms.SupplierId == currentSupplier);
        SupplierTermsProductText.Text = $"{supplierTermsProduct.Product.Sku} · {supplierTermsProduct.Product.Name} · unidad de compra {supplierTermsProduct.Product.PurchaseUnit.Symbol}";
    }

    private async void SupplierTermsLookup_Click(object sender, RoutedEventArgs args)
    {
        var code = SupplierTermsSkuInput.Text.Trim();
        if (!inventoryCanManage || inventoryBusy || code.Length == 0) return;
        await RunInventoryAsync(async (_, token) =>
        {
            supplierTermsProduct = await FindInventoryProductAsync(token, code);
            if (supplierTermsProduct is null) { SupplierTermsProductText.Text = "El código no identifica exactamente un producto activo."; SupplierTermsList.ItemsSource = null; return; }
            var advanced = await GetAdvancedPurchasingAsync();
            if (advanced is not null && token == sessionToken) await RefreshSupplierTermsAsync(advanced, token);
        });
    }

    private void SupplierTermsSelection_Changed(object sender, SelectionChangedEventArgs args)
    {
        if (!initialized || SupplierTermsList.SelectedItem is not SupplierTermsDisplay selected) return;
        var terms = selected.Terms;
        if (SupplierTermsSupplierInput.ItemsSource is IReadOnlyList<SupplierInfo> suppliers)
            SupplierTermsSupplierInput.SelectedItem = suppliers.FirstOrDefault(x => x.Id == terms.SupplierId);
        SupplierTermsVendorSkuInput.Text = terms.SupplierSku ?? "";
        SupplierTermsCostInput.Text = terms.UnitCostPerPurchaseUnit.ToString(culture);
        SupplierTermsMinimumInput.Text = terms.MinimumOrderQuantity.ToString(culture);
        SupplierTermsLeadInput.Text = terms.LeadTimeDays.ToString(CultureInfo.InvariantCulture);
        SupplierTermsPreferredInput.IsChecked = terms.Preferred;
        SupplierTermsActiveInput.IsChecked = terms.Active;
    }

    private async void SupplierTermsSave_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || supplierTermsProduct is null ||
            SupplierTermsSupplierInput.SelectedItem is not SupplierInfo supplier ||
            !TryInventoryNumber(SupplierTermsCostInput.Text, out var cost) || cost < 0 ||
            !TryInventoryNumber(SupplierTermsMinimumInput.Text, out var minimum) || minimum <= 0 ||
            !int.TryParse(SupplierTermsLeadInput.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var lead) || lead is < 0 or > 365)
        { InventoryFeedback.Text = "Consulta un producto y captura proveedor, costo, mínimo y plazo válidos."; return; }
        var current = (SupplierTermsList.ItemsSource as SupplierTermsDisplay[])?.FirstOrDefault(x => x.Terms.SupplierId == supplier.Id)?.Terms;
        var draft = new SupplierProductTermsDraft(supplier.Id, supplierTermsProduct.Product.Id, supplierTermsProduct.Version,
            current?.Version ?? 0, SupplierTermsVendorSkuInput.Text, cost, minimum, lead,
            SupplierTermsPreferredInput.IsChecked == true, SupplierTermsActiveInput.IsChecked == true);
        await RunInventoryAsync(async (_, token) =>
        {
            var advanced = await GetAdvancedPurchasingAsync();
            if (advanced is null) return;
            var result = await Task.Run(() => advanced.SaveTermsAsync(token, draft));
            if (token != sessionToken) return;
            InventoryFeedback.Text = InventoryMessage(result.Status, "Condiciones de proveedor guardadas e historial actualizado.");
            if (result.Status == InventoryStatus.Success) await RefreshSupplierTermsAsync(advanced, token);
        });
    }

    private async void PurchaseUsePreferred_Click(object sender, RoutedEventArgs args)
    {
        var code = PurchaseSkuInput.Text.Trim();
        if (!inventoryCanManage || inventoryBusy || code.Length == 0) return;
        await RunInventoryAsync(async (_, token) =>
        {
            var product = await FindInventoryProductAsync(token, code);
            var advanced = await GetAdvancedPurchasingAsync();
            if (product is null || advanced is null) { InventoryFeedback.Text = "No se encontró el producto."; return; }
            var result = await Task.Run(() => advanced.ListTermsAsync(token, product.Product.Id));
            var preferred = result.Value?.FirstOrDefault(x => x.Active && x.Preferred);
            if (preferred is null) { InventoryFeedback.Text = "Este producto no tiene proveedor preferido activo."; return; }
            if (PurchaseSupplierInput.ItemsSource is IReadOnlyList<SupplierInfo> suppliers)
                PurchaseSupplierInput.SelectedItem = suppliers.FirstOrDefault(x => x.Id == preferred.SupplierId);
            PurchaseCostInput.Text = preferred.UnitCostPerPurchaseUnit.ToString(culture);
            PurchaseQtyInput.Text = preferred.MinimumOrderQuantity.ToString(culture);
            InventoryFeedback.Text = $"Proveedor preferido aplicado: {preferred.SupplierName} · entrega estimada {preferred.LeadTimeDays} días.";
        });
    }

    private async Task RefreshSupplierReturnReceiptsAsync(InventoryPurchasingService service, string token)
    {
        if (selectedPurchaseOrder is null)
        {
            SupplierReturnReceiptInput.ItemsSource = SupplierReturnProductInput.ItemsSource = SupplierReturnHistoryList.ItemsSource = null;
            return;
        }
        var result = await Task.Run(() => service.ListReceiptsAsync(token, selectedPurchaseOrder.Id));
        if (token != sessionToken) return;
        if (result.Status != InventoryStatus.Success || result.Value is null)
        {
            SupplierReturnReceiptInput.ItemsSource = SupplierReturnProductInput.ItemsSource = null;
            return;
        }
        var selected = (SupplierReturnReceiptInput.SelectedItem as ReceiptDisplay)?.Receipt.Id;
        var rows = result.Value.Select(x => new ReceiptDisplay(x)).ToArray();
        SupplierReturnReceiptInput.ItemsSource = rows;
        SupplierReturnReceiptInput.SelectedItem = rows.FirstOrDefault(x => x.Receipt.Id == selected) ?? rows.FirstOrDefault();
        RefreshSupplierReturnProducts();
    }

    private void RefreshSupplierReturnProducts()
    {
        var receipt = (SupplierReturnReceiptInput.SelectedItem as ReceiptDisplay)?.Receipt;
        var previous = (SupplierReturnProductInput.SelectedItem as ReceiptLineDisplay)?.Line.ProductId;
        var rows = receipt?.Lines.Select(x => new ReceiptLineDisplay(x)).ToArray() ?? [];
        SupplierReturnProductInput.ItemsSource = rows;
        SupplierReturnProductInput.SelectedItem = rows.FirstOrDefault(x => x.Line.ProductId == previous) ?? rows.FirstOrDefault();
        if (SupplierReturnProductInput.SelectedItem is ReceiptLineDisplay line)
            SupplierReturnQtyInput.Text = line.Line.StockQuantity.ToString(culture);
    }

    private async void SupplierReturnReceipt_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!initialized) return;
        RefreshSupplierReturnProducts();
        if (SupplierReturnProductInput.SelectedItem is ReceiptLineDisplay line && sessionToken is { } token)
        {
            var returns = await GetSupplierReturnsAsync();
            if (returns is not null)
            {
                var history = await returns.ListAsync(token, line.Line.ProductId);
                if (token == sessionToken && history.Status == InventoryStatus.Success)
                    SupplierReturnHistoryList.ItemsSource = history.Value?.Select(x => new SupplierReturnDisplay(x)).ToArray();
            }
        }
    }

    private async void SupplierReturn_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || selectedPurchaseOrder is null ||
            SupplierReturnReceiptInput.SelectedItem is not ReceiptDisplay receipt ||
            SupplierReturnProductInput.SelectedItem is not ReceiptLineDisplay product ||
            !TryInventoryNumber(SupplierReturnQtyInput.Text, out var quantity) || quantity <= 0 ||
            string.IsNullOrWhiteSpace(SupplierReturnReasonInput.Text))
        { InventoryFeedback.Text = "Selecciona orden, recepción y producto; captura cantidad y motivo."; return; }
        var command = new SupplierReturnCommand(Guid.NewGuid(), selectedPurchaseOrder.SupplierId,
            product.Line.ProductId, product.Line.ProductVersion, quantity, receipt.Receipt.Id,
            SupplierReturnReasonInput.Text.Trim(), DateTimeOffset.UtcNow);
        await RunInventoryAsync(async (inventoryService, token) =>
        {
            var service = await GetSupplierReturnsAsync();
            if (service is null) return;
            var result = await Task.Run(() => service.ReturnAsync(token, command));
            if (token != sessionToken) return;
            InventoryFeedback.Text = InventoryMessage(result.Status, "Devolución a proveedor registrada y existencias descontadas.");
            if (result.Status is InventoryStatus.Success or InventoryStatus.AlreadyRecorded)
            {
                SupplierReturnReasonInput.Text = "";
                await RefreshSupplierReturnReceiptsAsync(inventoryService, token);
                var history = await service.ListAsync(token, product.Line.ProductId);
                if (history.Status == InventoryStatus.Success)
                    SupplierReturnHistoryList.ItemsSource = history.Value?.Select(x => new SupplierReturnDisplay(x)).ToArray();
            }
        });
    }

    private async Task RefreshPayablesAsync(AccountsPayableService service, string token)
    {
        var result = await Task.Run(() => service.ListOpenAsync(token));
        if (token != sessionToken) return;
        if (result.Status != InventoryStatus.Success || result.Value is null)
        { InventoryFeedback.Text = InventoryMessage(result.Status, "Cuentas por pagar consultadas."); return; }
        var selected = selectedPayable?.Id;
        var rows = result.Value.Select(x => new PayableDisplay(x)).ToArray();
        PayableList.ItemsSource = rows;
        PayableList.SelectedItem = rows.FirstOrDefault(x => x.Invoice.Id == selected);
        if (selected is not null && PayableList.SelectedItem is null)
        {
            selectedPayable = null;
            PayableDetails.Text = PayableReconciliationText.Text = "";
        }
    }

    private void PayableSelection_Changed(object sender, SelectionChangedEventArgs args)
    {
        if (!initialized || PayableList.SelectedItem is not PayableDisplay display) return;
        selectedPayable = display.Invoice;
        PayablePaymentAmountInput.Text = display.Invoice.Balance.ToString(culture);
        PayableDetails.Text = $"{display.Invoice.Reference} · total {display.Invoice.Total:C2} · pagado {display.Invoice.Paid:C2} · saldo {display.Invoice.Balance:C2} · vence {display.Invoice.DueAtUtc.LocalDateTime:d}" +
            (display.Invoice.PurchaseOrderId is Guid id ? $" · orden {id.ToString("N")[..8].ToUpperInvariant()}" : " · sin orden vinculada");
        PayableReconciliationText.Text = "";
    }

    private async void PayableCreate_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || PayableSupplierInput.SelectedItem is not SupplierInfo selectedSupplier ||
            !TryInventoryNumber(PayableTotalInput.Text, out var total) || total <= 0 ||
            !int.TryParse(PayableDueDaysInput.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var days) || days is < 0 or > 3650)
        { InventoryFeedback.Text = "Captura proveedor, referencia, total y días de crédito válidos."; return; }
        var supplier = selectedSupplier;
        Guid? orderId = null;
        if (PayableLinkOrderInput.IsChecked == true)
        {
            if (selectedPurchaseOrder is null) { InventoryFeedback.Text = "Selecciona primero una orden de compra para vincularla."; return; }
            supplier = (PayableSupplierInput.ItemsSource as IReadOnlyList<SupplierInfo>)?.FirstOrDefault(x => x.Id == selectedPurchaseOrder.SupplierId) ?? selectedSupplier;
            orderId = selectedPurchaseOrder.Id;
        }
        var issued = DateTimeOffset.Now;
        var draft = new SupplierInvoiceDraft(Guid.NewGuid(), supplier.Id, PayableReferenceInput.Text,
            issued, issued.AddDays(days), total, orderId);
        await RunInventoryAsync(async (_, token) =>
        {
            var service = await GetAccountsPayableAsync();
            if (service is null) return;
            var result = await Task.Run(() => service.CreateInvoiceAsync(token, draft));
            if (token != sessionToken) return;
            InventoryFeedback.Text = InventoryMessage(result.Status, "Cuenta por pagar registrada.");
            if (result.Status == InventoryStatus.Success)
            {
                selectedPayable = result.Value;
                PayableReferenceInput.Text = PayableTotalInput.Text = "";
                await RefreshPayablesAsync(service, token);
            }
        });
    }

    private async void PayablePayment_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || selectedPayable is null ||
            !TryInventoryNumber(PayablePaymentAmountInput.Text, out var amount) || amount <= 0)
        { InventoryFeedback.Text = "Selecciona una cuenta por pagar y captura un importe válido."; return; }
        var method = (PayablePaymentMethodInput.SelectedItem as ComboBoxItem)?.Tag as string ?? "transfer";
        var command = new SupplierPaymentCommand(Guid.NewGuid(), selectedPayable.Id, amount,
            DateTimeOffset.Now, method, PayablePaymentReferenceInput.Text);
        await RunInventoryAsync(async (_, token) =>
        {
            var service = await GetAccountsPayableAsync();
            if (service is null) return;
            var result = await Task.Run(() => service.PayAsync(token, command));
            if (token != sessionToken) return;
            InventoryFeedback.Text = InventoryMessage(result.Status, "Pago a proveedor registrado.");
            if (result.Status == InventoryStatus.Success)
            {
                selectedPayable = result.Value;
                PayablePaymentReferenceInput.Text = "";
                await RefreshPayablesAsync(service, token);
            }
        });
    }

    private async void PayableReconcile_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || selectedPayable is null) return;
        await RunInventoryAsync(async (_, token) =>
        {
            var service = await GetAccountsPayableAsync();
            if (service is null) return;
            var result = await Task.Run(() => service.ReconcileAsync(token, selectedPayable.Id));
            if (token != sessionToken) return;
            if (result.Status != InventoryStatus.Success || result.Value is null)
            { PayableReconciliationText.Text = InventoryMessage(result.Status, "Conciliación consultada."); return; }
            var r = result.Value;
            PayableReconciliationText.Text = $"Orden neta {r.OrderNet:C2} · recibido neto {r.ReceivedNet:C2} · factura {r.InvoiceTotal:C2} · variación factura/recibido {r.InvoiceVsReceivedVariance:C2} · orden pendiente de recibir {r.UnreceivedOrderNet:C2}";
        });
    }

    private bool TryInventoryNumber(string value, out decimal number) =>
        decimal.TryParse(value, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign |
            NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, culture, out number);

    private async void PurchaseOrderCreate_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || PurchaseSupplierInput.SelectedItem is not SupplierInfo supplier)
        { InventoryFeedback.Text = "Selecciona un proveedor activo."; return; }
        var code = PurchaseSkuInput.Text.Trim();
        if (!TryInventoryNumber(PurchaseQtyInput.Text, out var quantity) || quantity <= 0 ||
            !TryInventoryNumber(PurchaseCostInput.Text, out var cost) || cost < 0)
        { InventoryFeedback.Text = "Ingresa cantidad positiva y costo neto no negativo."; return; }
        await RunInventoryAsync(async (service, token) =>
        {
            var catalogService = await GetCatalogAsync();
            if (catalogService is null || token != sessionToken) return;
            var found = await Task.Run(() => catalogService.SearchAsync(token, code, false, 100));
            if (found.Status != CatalogStatus.Success || found.Value is null)
            { InventoryFeedback.Text = "No se encontró el producto."; return; }
            var exact = found.Value.Where(x => x.Product.Sku == code.ToUpperInvariant() ||
                x.Product.Barcodes.Contains(code.ToUpperInvariant(), StringComparer.Ordinal)).ToArray();
            if (exact.Length != 1)
            { InventoryFeedback.Text = "El código debe identificar exactamente un producto activo."; return; }
            var product = exact[0];
            var result = await Task.Run(() => service.CreateOrderAsync(token,
                new PurchaseOrderDraft(supplier.Id, new PurchaseOrderLineDraft[] { new(product.Product.Id, product.Version, quantity, cost) })));
            if (token != sessionToken) return;
            InventoryFeedback.Text = InventoryMessage(result.Status, "Orden de compra creada.");
            if (result.Status == InventoryStatus.Success)
            {
                PurchaseSkuInput.Text = PurchaseQtyInput.Text = PurchaseCostInput.Text = "";
                await RefreshInventoryAsync(service, token);
                PurchaseOrderList.SelectedItem = (PurchaseOrderList.ItemsSource as PurchaseOrderDisplay[])?.FirstOrDefault(x => x.Order.Id == result.Value!.Id);
            }
        });
    }

    private async void PurchaseOrderSelection_Changed(object sender, SelectionChangedEventArgs args)
    {
        if (!initialized) return;
        selectedPurchaseOrder = (PurchaseOrderList.SelectedItem as PurchaseOrderDisplay)?.Order;
        if (selectedPurchaseOrder is null) { PurchaseOrderDetails.Text = ""; return; }
        PurchaseOrderDetails.Text = string.Join("\n", selectedPurchaseOrder.Lines.Select(x =>
            $"{x.Sku} · {x.ProductName} · {x.ReceivedQuantity:G29}/{x.OrderedQuantity:G29} {x.PurchaseUnit} · {x.UnitCostPerPurchaseUnit.ToString("C2", culture)}"));
        PurchaseReceiveQtyInput.Text = selectedPurchaseOrder.Lines.Count == 1
            ? (selectedPurchaseOrder.Lines[0].OrderedQuantity - selectedPurchaseOrder.Lines[0].ReceivedQuantity).ToString(culture) : "1";
        if (!inventoryBusy && inventoryCanManage)
            await RunInventoryAsync(async (service, token) => await RefreshSupplierReturnReceiptsAsync(service, token));
    }

    private async void PurchaseReceive_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || selectedPurchaseOrder is null) return;
        if (selectedPurchaseOrder.Lines.Count != 1)
        { InventoryFeedback.Text = "Este primer formulario recibe órdenes de una línea. La API admite órdenes multilínea."; return; }
        if (!TryInventoryNumber(PurchaseReceiveQtyInput.Text, out var quantity) || quantity <= 0)
        { InventoryFeedback.Text = "Ingresa una cantidad recibida positiva."; return; }
        var order = selectedPurchaseOrder;
        var line = order.Lines[0];
        var receiptKey = $"{order.Id:N}|{line.Id:N}|{quantity.ToString("G29", CultureInfo.InvariantCulture)}";
        if (pendingReceiptKey != receiptKey)
        {
            pendingReceiptKey = receiptKey;
            pendingReceiptId = Guid.NewGuid();
        }
        var command = new ReceiptCommand(pendingReceiptId!.Value, order.Id, new ReceiptLineDraft[] { new(line.Id, quantity) }, DateTimeOffset.UtcNow);
        await RunInventoryAsync(async (service, token) =>
        {
            var result = await Task.Run(() => service.ReceiveAsync(token, command));
            if (token != sessionToken) return;
            InventoryFeedback.Text = InventoryMessage(result.Status, "Recepción registrada y existencias actualizadas.");
            if (result.Status is InventoryStatus.Success or InventoryStatus.AlreadyRecorded)
            {
                pendingReceiptId = null;
                pendingReceiptKey = null;
                await RefreshInventoryAsync(service, token);
            }
        });
    }

    private async Task<ProductEntry?> FindInventoryProductAsync(string token, string code)
    {
        var catalogService = await GetCatalogAsync();
        if (catalogService is null) return null;
        var result = await Task.Run(() => catalogService.SearchAsync(token, code, false, 100));
        if (result.Status != CatalogStatus.Success || result.Value is null) return null;
        var matches = result.Value.Where(x => x.Product.Sku == code.ToUpperInvariant() ||
            x.Product.Barcodes.Contains(code.ToUpperInvariant(), StringComparer.Ordinal)).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    private async void StockLookup_Click(object sender, RoutedEventArgs args)
    {
        var code = StockSkuInput.Text.Trim();
        if (!inventoryCanManage || inventoryBusy || code.Length == 0) return;
        await RunInventoryAsync(async (service, token) =>
        {
            var product = await FindInventoryProductAsync(token, code);
            if (token != sessionToken) return;
            if (product is null) { inventoryProduct = null; StockResult.Text = "El código no identifica exactamente un producto activo."; return; }
            inventoryProduct = product;
            await RefreshStockAsync(service, token, product);
        });
    }

    private async Task RefreshStockAsync(InventoryPurchasingService service, string token, ProductEntry product)
    {
        var stock = await Task.Run(() => service.GetStockAsync(token, product.Product.Id));
        var ledger = await Task.Run(() => service.GetLedgerAsync(token, product.Product.Id));
        if (token != sessionToken) return;
        if (stock.Value is null) { StockResult.Text = InventoryMessage(stock.Status, "Existencias disponibles."); return; }
        StockResult.Text = $"{stock.Value.Sku} · {stock.Value.ProductName}\nExistencia: {stock.Value.Quantity:G29} {stock.Value.Unit}\n{stock.Value.Warehouse}";
        StockLedgerList.ItemsSource = ledger.Value?.Select(x => new StockMovementDisplay(x)).ToArray();
    }

    private async void StockAdjust_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || inventoryProduct is not { } product ||
            StockAdjustmentKindInput.SelectedItem is not ComboBoxItem kindItem ||
            !TryInventoryNumber(StockAdjustmentQtyInput.Text, out var quantity) || quantity <= 0)
        { InventoryFeedback.Text = "Consulta un producto e ingresa una cantidad positiva."; return; }
        decimal? cost = null;
        if (!string.IsNullOrWhiteSpace(StockAdjustmentCostInput.Text))
        {
            if (!TryInventoryNumber(StockAdjustmentCostInput.Text, out var amount) || amount < 0)
            { InventoryFeedback.Text = "El costo debe ser un importe neto no negativo."; return; }
            cost = amount;
        }
        var kind = (kindItem.Tag as string) switch
        {
            "in" => InventoryMovementKind.AdjustmentIn,
            "out" => InventoryMovementKind.AdjustmentOut,
            _ => InventoryMovementKind.Opening
        };
        var reason = StockAdjustmentReasonInput.Text.Trim();
        var adjustmentKey = $"{product.Product.Id:N}|{product.Version}|{kind}|{quantity.ToString("G29", CultureInfo.InvariantCulture)}|{cost?.ToString("G29", CultureInfo.InvariantCulture) ?? ""}|{reason}";
        if (pendingAdjustmentKey != adjustmentKey)
        {
            pendingAdjustmentKey = adjustmentKey;
            pendingAdjustmentId = Guid.NewGuid();
            pendingAdjustmentAt = DateTimeOffset.UtcNow;
        }
        var draft = new StockAdjustmentDraft(pendingAdjustmentId!.Value, product.Product.Id, product.Version, kind,
            quantity, cost, reason, pendingAdjustmentAt!.Value);
        await RunInventoryAsync(async (service, token) =>
        {
            var result = await Task.Run(() => service.AdjustAsync(token, draft));
            if (token != sessionToken) return;
            InventoryFeedback.Text = InventoryMessage(result.Status, "Movimiento registrado.");
            if (result.Status is InventoryStatus.Success or InventoryStatus.AlreadyRecorded)
            {
                pendingAdjustmentId = null;
                pendingAdjustmentKey = null;
                pendingAdjustmentAt = null;
                StockAdjustmentReasonInput.Text = StockAdjustmentCostInput.Text = "";
                await RefreshStockAsync(service, token, product);
            }
        });
    }

    private static string InventoryMessage(InventoryStatus status, string success) => status switch
    {
        InventoryStatus.Success => success,
        InventoryStatus.AlreadyRecorded => "Esta operación ya estaba registrada; no se duplicó.",
        InventoryStatus.Denied => "Tu sesión o permiso ya no está disponible. Inicia sesión nuevamente.",
        InventoryStatus.Duplicate => "Ya existe un proveedor o un inventario inicial para este producto.",
        InventoryStatus.NotFound => "No existe el proveedor, producto u orden solicitada.",
        InventoryStatus.VersionConflict => "El producto cambió. Actualiza el catálogo y vuelve a intentar.",
        InventoryStatus.InsufficientStock => "La operación dejaría existencias negativas; no se registró.",
        InventoryStatus.Conflict => "La operación cambió o ya fue procesada con datos distintos. Consulta el saldo antes de reintentar.",
        _ => "Revisa los datos, unidades y cantidades."
    };
}
