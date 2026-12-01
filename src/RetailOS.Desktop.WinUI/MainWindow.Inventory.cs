using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Application.Inventory;
using RetailOS.Domain.Inventory;
using RetailOS.Domain.Purchasing;
using RetailOS.Persistence.Local;
using RetailOS.Persistence.Local.Inventory;

namespace RetailOS.Desktop.WinUI;

public sealed partial class MainWindow
{
    private InventoryPurchasingService? inventory;
    private bool inventoryBusy;
    private bool inventoryCanManage;
    private string? inventorySessionToken;
    private Guid? pendingAdjustmentId;
    private string? pendingAdjustmentKey;
    private DateTimeOffset? pendingAdjustmentAt;
    private ProductEntry? inventoryProduct;
    private PurchaseOrderInfo? selectedPurchaseOrder;
    private readonly List<PurchaseDraftDisplay> purchaseDraft = [];
    private PurchaseOrderDraft? pendingPurchaseOrder;
    private ReceiptCommand? pendingPurchaseReceipt;

    private sealed record PurchaseDraftDisplay(PurchaseOrderLineDraft Draft, string Label);
    private sealed record ReceiveLineDisplay(PurchaseOrderLineInfo Line)
    {
        public string Label => $"{Line.Sku} · {Line.ProductName} · pendiente {Line.OrderedQuantity - Line.ReceivedQuantity:G29} {Line.PurchaseUnit}";
    }

    private sealed record PurchaseOrderDisplay(PurchaseOrderInfo Order)
    {
        public string Label => $"{Order.Number} · {Order.SupplierName} · {Order.Status}";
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
            pendingAdjustmentId = null;
            pendingAdjustmentKey = null;
            pendingAdjustmentAt = null;
            purchaseDraft.Clear(); pendingPurchaseOrder = null; pendingPurchaseReceipt = null;
            RenderPurchaseDraft();
            ResetPayableWorkspace();
            ResetSourcingWorkspace();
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
            selectedPurchaseOrder = null;
            SupplierList.ItemsSource = null;
            PurchaseSupplierInput.ItemsSource = null;
            PurchaseOrderList.ItemsSource = null;
            StockLedgerList.ItemsSource = null;
            PurchaseCostHistoryList.ItemsSource = null;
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
        supplierPayables = new SupplierPayableService(identity, new LocalSupplierPayables(store));
        supplierReturns = new SupplierReturnService(identity, new LocalSupplierReturns(store));
        sourcing = new SupplierSourcingService(identity, new LocalSupplierSourcing(store));
        procurement = new ProcurementService(identity, new LocalProcurement(store));
        return inventory;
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
        var sourceSupplier = (SourcingSupplier.SelectedItem as SupplierInfo)?.Id;
        SourcingSupplier.ItemsSource = suppliers.Value;
        SourcingSupplier.SelectedItem = suppliers.Value.FirstOrDefault(x => x.Id == sourceSupplier) ?? suppliers.Value.FirstOrDefault();
        PurchaseSupplierInput.ItemsSource = suppliers.Value;
        PurchaseSupplierInput.SelectedItem = suppliers.Value.FirstOrDefault(x => x.Id == selectedSupplier) ?? suppliers.Value.FirstOrDefault();
        var selectedOrder = selectedPurchaseOrder?.Id;
        var display = orders.Value.Select(x => new PurchaseOrderDisplay(x)).ToArray();
        PurchaseOrderList.ItemsSource = display;
        PurchaseOrderList.SelectedItem = display.FirstOrDefault(x => x.Order.Id == selectedOrder);
        InventoryFeedback.Text = $"{suppliers.Value.Count} proveedores · {orders.Value.Count} órdenes recientes · almacén principal por sucursal.";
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

    private bool TryInventoryNumber(string value, out decimal number) =>
        decimal.TryParse(value, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign |
            NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, culture, out number);

    private void RenderPurchaseDraft()
    {
        PurchaseDraftList.ItemsSource = purchaseDraft.ToArray();
        PurchaseDraftTotal.Text = $"Total neto: {purchaseDraft.Sum(x => x.Draft.Quantity * x.Draft.UnitCostPerPurchaseUnit).ToString("C2", culture)}";
    }

    private async void PurchaseDraftAdd_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy) return;
        if (pendingPurchaseOrder is not null)
        { InventoryFeedback.Text = "Hay una orden sin confirmar. Reintenta el mismo borrador antes de editarlo."; return; }
        var code = PurchaseSkuInput.Text.Trim();
        if (code.Length == 0 || !TryInventoryNumber(PurchaseQtyInput.Text, out var quantity) || quantity <= 0 ||
            !TryInventoryNumber(PurchaseCostInput.Text, out var cost) || cost < 0)
        { InventoryFeedback.Text = "Ingresa código, cantidad positiva y costo neto no negativo."; return; }
        await RunInventoryAsync(async (service, token) =>
        {
            var product = await FindInventoryProductAsync(token, code);
            if (token != sessionToken) return;
            if (product is null || product.Product.Kind != RetailOS.Domain.Catalog.ProductKind.Stocked)
            { InventoryFeedback.Text = "Selecciona un producto activo con inventario."; return; }
            if (purchaseDraft.Count >= 200 || purchaseDraft.Any(x => x.Draft.ProductId == product.Product.Id))
            { InventoryFeedback.Text = "Máximo 200 productos distintos; quita la partida anterior para modificarla."; return; }
            var line = new PurchaseOrderLineDraft(product.Product.Id, product.Version, quantity, cost);
            _ = checked(purchaseDraft.Sum(x => x.Draft.Quantity * x.Draft.UnitCostPerPurchaseUnit) + quantity * cost);
            purchaseDraft.Add(new(line, $"{product.Product.Sku} · {product.Product.Name} · {quantity:G29} {product.Product.PurchaseUnit.Symbol} × {cost.ToString("C2", culture)}"));
            RenderPurchaseDraft();
            PurchaseSkuInput.Text = PurchaseCostInput.Text = ""; PurchaseQtyInput.Text = "1";
            InventoryFeedback.Text = "Partida agregada al borrador; todavía no se creó la orden.";
        });
    }

    private void PurchaseDraftRemove_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || pendingPurchaseOrder is not null) return;
        if (PurchaseDraftList.SelectedItem is PurchaseDraftDisplay row)
        { purchaseDraft.Remove(row); RenderPurchaseDraft(); }
    }

    private async void PurchaseOrderCreate_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy) return;
        if (pendingPurchaseOrder is null)
        {
            if (PurchaseSupplierInput.SelectedItem is not SupplierInfo supplier || purchaseDraft.Count == 0)
            { InventoryFeedback.Text = "Selecciona proveedor y agrega al menos una partida al borrador."; return; }
            pendingPurchaseOrder = new PurchaseOrderDraft(supplier.Id, purchaseDraft.Select(x => x.Draft).ToArray(), Guid.NewGuid());
        }
        var draft = pendingPurchaseOrder;
        await RunInventoryAsync(async (service, token) =>
        {
            var result = await Task.Run(() => service.CreateOrderAsync(token, draft));
            if (token != sessionToken) return;
            InventoryFeedback.Text = InventoryMessage(result.Status, "Orden de compra creada.");
            if (result.Status is InventoryStatus.Success or InventoryStatus.AlreadyRecorded)
            {
                pendingPurchaseOrder = null; purchaseDraft.Clear(); RenderPurchaseDraft();
                await RefreshInventoryAsync(service, token);
                PurchaseOrderList.SelectedItem = (PurchaseOrderList.ItemsSource as PurchaseOrderDisplay[])?.FirstOrDefault(x => x.Order.Id == result.Value!.Id);
                InventoryFeedback.Text = InventoryMessage(result.Status, "Orden de compra creada.");
            }
            else if (result.Status is InventoryStatus.Invalid or InventoryStatus.NotFound or InventoryStatus.VersionConflict or InventoryStatus.Denied)
                pendingPurchaseOrder = null;
        });
    }

    private void PurchaseOrderSelection_Changed(object sender, SelectionChangedEventArgs args)
    {
        if (!initialized) return;
        selectedPurchaseOrder = (PurchaseOrderList.SelectedItem as PurchaseOrderDisplay)?.Order;
        PurchaseReceiveLineInput.ItemsSource = null;
        PurchaseReceiveQtyInput.Text = "";
        PurchaseReceiptList.ItemsSource = null;
        PurchaseReceiptDetails.Text = "";
        PayableReceiptSelection.Text = "Selecciona una recepción de la orden anterior.";
        if (selectedPurchaseOrder is null) { PurchaseOrderDetails.Text = ""; return; }
        var order = selectedPurchaseOrder;
        PurchaseOrderDetails.Text = string.Join("\n", order.Lines.Select(x =>
            $"{x.Sku} · {x.ProductName} · {x.ReceivedQuantity:G29}/{x.OrderedQuantity:G29} {x.PurchaseUnit} · {x.UnitCostPerPurchaseUnit.ToString("C2", culture)}"))
            + $"\nTotal neto ordenado: {order.Lines.Sum(x => x.OrderedQuantity * x.UnitCostPerPurchaseUnit).ToString("C2", culture)}"
            + (order.CancellationReason is null ? "" : $"\nCancelada: {order.CancellationReason}");
        if (order.Status is PurchaseOrderStatus.Open or PurchaseOrderStatus.PartiallyReceived)
        {
            var rows = order.Lines.Where(x => x.ReceivedQuantity < x.OrderedQuantity).Select(x => new ReceiveLineDisplay(x)).ToArray();
            PurchaseReceiveLineInput.ItemsSource = rows;
            PurchaseReceiveLineInput.SelectedIndex = rows.Length > 0 ? 0 : -1;
        }
    }

    private void PurchaseReceiveLine_Changed(object sender, SelectionChangedEventArgs args)
    {
        if (!initialized) return;
        PurchaseReceiveQtyInput.Text = PurchaseReceiveLineInput.SelectedItem is ReceiveLineDisplay row
            ? (row.Line.OrderedQuantity - row.Line.ReceivedQuantity).ToString(culture) : "";
    }

    private async void PurchaseReceive_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy) return;
        if (pendingPurchaseReceipt is not null) { await RetryPendingReceiptAsync(); return; }
        if (selectedPurchaseOrder is not { } order || PurchaseReceiveLineInput.SelectedItem is not ReceiveLineDisplay row ||
            !TryInventoryNumber(PurchaseReceiveQtyInput.Text, out var quantity) || quantity <= 0 ||
            quantity > row.Line.OrderedQuantity - row.Line.ReceivedQuantity)
        { InventoryFeedback.Text = "Selecciona una partida y una cantidad positiva no mayor a la pendiente."; return; }
        await SendReceiptAsync(new(Guid.NewGuid(), order.Id, [new(row.Line.Id, quantity)], DateTimeOffset.UtcNow));
    }

    private async void PurchaseReceiveAll_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy) return;
        if (pendingPurchaseReceipt is not null) { await RetryPendingReceiptAsync(); return; }
        if (selectedPurchaseOrder is not { } order || order.Status is not (PurchaseOrderStatus.Open or PurchaseOrderStatus.PartiallyReceived)) return;
        var lines = order.Lines.Where(x => x.ReceivedQuantity < x.OrderedQuantity)
            .Select(x => new ReceiptLineDraft(x.Id, x.OrderedQuantity - x.ReceivedQuantity)).ToArray();
        if (lines.Length == 0) return;
        var dialog = new ContentDialog { XamlRoot = ShellRoot.XamlRoot, Title = "Confirmar recepción completa",
            Content = $"Registrar las cantidades pendientes de las {lines.Length} partidas de {order.Number}. Solo confirma mercancía físicamente recibida.",
            PrimaryButtonText = "Registrar recepción", CloseButtonText = "Cancelar", DefaultButton = ContentDialogButton.Close };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        await SendReceiptAsync(new(Guid.NewGuid(), order.Id, lines, DateTimeOffset.UtcNow));
    }

    private async Task RetryPendingReceiptAsync()
    {
        if (pendingPurchaseReceipt is not { } pending) return;
        var dialog = new ContentDialog { XamlRoot = ShellRoot.XamlRoot, Title = "Recepción pendiente de confirmar",
            Content = $"Se reintentará exclusivamente la recepción original {pending.ReceiptId:D} de la orden {pending.OrderId:D}, con sus cantidades originales.",
            PrimaryButtonText = "Reintentar original", CloseButtonText = "Volver", DefaultButton = ContentDialogButton.Close };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary && pendingPurchaseReceipt == pending)
            await SendReceiptAsync(pending);
    }

    private Task SendReceiptAsync(ReceiptCommand command)
    {
        pendingPurchaseReceipt ??= command;
        return RunInventoryAsync(async (service, token) =>
        {
            var result = await Task.Run(() => service.ReceiveAsync(token, command));
            if (token != sessionToken) return;
            InventoryFeedback.Text = InventoryMessage(result.Status, "Recepción registrada y existencias actualizadas.");
            if (result.Status is InventoryStatus.Success or InventoryStatus.AlreadyRecorded)
            {
                pendingPurchaseReceipt = null;
                await RefreshInventoryAsync(service, token);
                InventoryFeedback.Text = InventoryMessage(result.Status, "Recepción registrada y existencias actualizadas.");
            }
            else if (result.Status is InventoryStatus.Invalid or InventoryStatus.NotFound or InventoryStatus.Conflict or InventoryStatus.Denied)
                pendingPurchaseReceipt = null;
        });
    }

    private async void PurchaseCancel_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || pendingPurchaseReceipt is not null ||
            selectedPurchaseOrder is not { Status: PurchaseOrderStatus.Open } order ||
            string.IsNullOrWhiteSpace(PurchaseCancelReason.Text))
        { InventoryFeedback.Text = "Selecciona una orden abierta sin recepciones e indica el motivo."; return; }
        var why = PurchaseCancelReason.Text.Trim();
        var dialog = new ContentDialog { XamlRoot = ShellRoot.XamlRoot, Title = "Cancelar orden de compra",
            Content = $"Cancelar {order.Number}. No cambia existencias ni elimina el historial.",
            PrimaryButtonText = "Cancelar orden", CloseButtonText = "Conservar orden", DefaultButton = ContentDialogButton.Close };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        await RunInventoryAsync(async (service, token) =>
        {
            var result = await Task.Run(() => service.CancelOrderAsync(token, order.Id, why));
            if (token != sessionToken) return;
            if (result.Status is InventoryStatus.Success or InventoryStatus.AlreadyRecorded)
            {
                PurchaseCancelReason.Text = "";
                await RefreshInventoryAsync(service, token);
            }
            InventoryFeedback.Text = InventoryMessage(result.Status, "Orden cancelada. Historial conservado.");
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
        var costs = await Task.Run(() => service.ListPurchaseCostsAsync(token, product.Product.Id, 100));
        if (token != sessionToken) return;
        if (stock.Value is null) { StockResult.Text = InventoryMessage(stock.Status, "Existencias disponibles."); return; }
        StockResult.Text = $"{stock.Value.Sku} · {stock.Value.ProductName}\nExistencia: {stock.Value.Quantity:G29} {stock.Value.Unit}\n{stock.Value.Warehouse}";
        StockLedgerList.ItemsSource = ledger.Value?.Select(x => new StockMovementDisplay(x)).ToArray();
        PurchaseCostHistoryList.ItemsSource = costs.Value?.Select(x =>
            $"{x.RecordedAtUtc.LocalDateTime:g} · {x.SupplierName} · {x.PurchaseQuantity:G29} {x.PurchaseUnit} × {x.UnitCostPerPurchaseUnit.ToString("C2", culture)} · {x.UnitCostPerStockUnit.ToString("0.####", culture)} MXN/unidad histórica de almacén · v{x.ProductVersion}").ToArray();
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
