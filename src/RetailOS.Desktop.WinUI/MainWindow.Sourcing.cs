using System.Globalization;
using Microsoft.UI.Xaml;
using RetailOS.Application.Inventory;

namespace RetailOS.Desktop.WinUI;

public sealed partial class MainWindow
{
    private SupplierSourcingService? sourcing;
    private SupplierOfferDraft? pendingOffer;

    private sealed record OfferDisplay(SupplierOfferInfo Offer, string Label);

    private void ResetSourcingWorkspace()
    {
        pendingOffer = null;
        ResetProcurementWorkspace();
        SourcingList.ItemsSource = null; SourcingSupplier.ItemsSource = null;
        SourcingSku.Text = SourcingReference.Text = SourcingCost.Text = SourcingFrom.Text = SourcingUntil.Text = SourcingDate.Text = "";
        SourcingMinimum.Text = SourcingQuantity.Text = "1"; SourcingLeadDays.Text = "0";
        SourcingSummary.Text = ""; SourcingWithdrawalReason.Text = "";
        ReplenishmentSummary.Text = ""; ReorderPointInput.Text = TargetStockInput.Text = ""; PurchaseIncrementInput.Text = "1";
    }

    private async void SourcingRecord_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || SourcingSupplier.SelectedItem is not SupplierInfo supplier ||
            !TryInventoryNumber(SourcingCost.Text, out var cost) || !TryInventoryNumber(SourcingMinimum.Text, out var minimum) ||
            !TryPurchaseDate(SourcingFrom.Text, out var from) || !TryPurchaseDate(SourcingUntil.Text, out var until) ||
            !int.TryParse(SourcingLeadDays.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var days))
        { InventoryFeedback.Text = "Captura proveedor, costo, mínimo, vigencia y plazo en días."; return; }
        var sku = SourcingSku.Text.Trim();
        var reference = SourcingReference.Text.Trim().ToUpperInvariant();
        await RunInventoryAsync(async (service, token) =>
        {
            if (sourcing is not { } source) return;
            var product = await FindInventoryProductAsync(token, sku);
            if (token != sessionToken) return;
            if (product is null) { InventoryFeedback.Text = "Identifica un producto activo por SKU o código."; return; }
            var draft = new SupplierOfferDraft(pendingOffer?.Id ?? Guid.NewGuid(), product.Product.Id, product.Version,
                supplier.Id, reference, cost, minimum, from, until, days);
            if (pendingOffer is not null && pendingOffer != draft)
            { InventoryFeedback.Text = "Hay una cotización sin confirmar; reintenta sus datos originales."; return; }
            pendingOffer = draft;
            var result = await Task.Run(() => source.RecordAsync(token, draft));
            if (token != sessionToken) return;
            pendingOffer = null;
            if (result.Status is InventoryStatus.Success or InventoryStatus.AlreadyRecorded)
            {
                SourcingReference.Text = SourcingCost.Text = "";
                SourcingList.ItemsSource = null; SourcingSummary.Text = "";
            }
            InventoryFeedback.Text = InventoryMessage(result.Status, "Cotización registrada; no se creó orden ni deuda.");
        });
    }

    private bool SourcingComparisonInput(out decimal quantity, out DateOnly date)
    {
        date = DateOnly.FromDateTime(DateTime.Today);
        return TryInventoryNumber(SourcingQuantity.Text, out quantity) && quantity > 0 &&
            (string.IsNullOrWhiteSpace(SourcingDate.Text) || TryPurchaseDate(SourcingDate.Text, out date));
    }

    private async void SourcingCompare_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || !SourcingComparisonInput(out var quantity, out var date))
        { InventoryFeedback.Text = "Indica cantidad positiva y fecha válida."; return; }
        var sku = SourcingSku.Text.Trim();
        await RunInventoryAsync(async (service, token) =>
        {
            if (sourcing is not { } source) return;
            var product = await FindInventoryProductAsync(token, sku);
            if (token != sessionToken) return;
            if (product is null) { SourcingList.ItemsSource = null; InventoryFeedback.Text = "Producto no encontrado."; return; }
            var result = await Task.Run(() => source.CompareAsync(token, product.Product.Id, quantity, date));
            if (token != sessionToken) return;
            SourcingList.ItemsSource = result.Value?.Select(x => new OfferDisplay(x,
                $"{x.SupplierName} · {x.Reference} · {x.UnitCost.ToString("C2", culture)}/{x.PurchaseUnit} · {x.LeadDays} días · vence {x.ValidUntil:yyyy-MM-dd}")).ToArray();
            SourcingSummary.Text = $"{result.Value?.Count ?? 0} proveedores elegibles para {quantity:G29} {product.Product.PurchaseUnit.Symbol} al {date:yyyy-MM-dd}. Orden por costo neto, después plazo; no incluye flete.";
            InventoryFeedback.Text = InventoryMessage(result.Status, "Comparación consultada.");
        });
    }

    private async void SourcingHistory_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy) return;
        var sku = SourcingSku.Text.Trim();
        await RunInventoryAsync(async (service, token) =>
        {
            if (sourcing is not { } source) return;
            var product = await FindInventoryProductAsync(token, sku);
            if (token != sessionToken) return;
            if (product is null) { SourcingList.ItemsSource = null; InventoryFeedback.Text = "Producto no encontrado."; return; }
            var result = await Task.Run(() => source.ListAsync(token, product.Product.Id));
            if (token != sessionToken) return;
            SourcingList.ItemsSource = result.Value?.Select(x => new OfferDisplay(x,
                $"{x.SupplierName} · {x.Reference} · {x.UnitCost.ToString("C2", culture)}/{x.PurchaseUnit} · mínimo {x.MinimumQuantity:G29} · {x.ValidFrom:yyyy-MM-dd}–{x.ValidUntil:yyyy-MM-dd} · v{x.ProductVersion}" + (x.WithdrawnAtUtc is null ? "" : $" · RETIRADA: {x.WithdrawalReason}"))).ToArray();
            SourcingSummary.Text = "Historial (incluye vencidas y versiones previas); compara nuevamente antes de preparar una partida.";
            InventoryFeedback.Text = InventoryMessage(result.Status, "Historial consultado.");
        });
    }

    private async void SourcingPrepare_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || pendingPurchaseOrder is not null || purchaseDraft.Count != 0 ||
            SourcingList.SelectedItem is not OfferDisplay selected || !SourcingComparisonInput(out var quantity, out var date))
        { InventoryFeedback.Text = "Selecciona una oferta y cantidad; el borrador de orden debe estar vacío."; return; }
        var sku = SourcingSku.Text.Trim();
        await RunInventoryAsync(async (service, token) =>
        {
            if (sourcing is not { } source) return;
            var product = await FindInventoryProductAsync(token, sku);
            if (token != sessionToken) return;
            if (product is null) { InventoryFeedback.Text = "Producto no encontrado."; return; }
            var eligible = await Task.Run(() => source.CompareAsync(token, product.Product.Id, quantity, date));
            if (token != sessionToken) return;
            var offer = eligible.Value?.SingleOrDefault(x => x.Id == selected.Offer.Id);
            if (offer is null || date != DateOnly.FromDateTime(DateTime.Today))
            { InventoryFeedback.Text = "Selecciona una cotización elegible para hoy y vuelve a comparar."; return; }
            var supplier = (PurchaseSupplierInput.ItemsSource as IReadOnlyList<SupplierInfo>)?.FirstOrDefault(x => x.Id == offer.SupplierId);
            if (supplier is null) { InventoryFeedback.Text = "Actualiza el catálogo de proveedores."; return; }
            PurchaseSupplierInput.SelectedItem = supplier;
            PurchaseSkuInput.Text = product.Product.Sku;
            PurchaseQtyInput.Text = quantity.ToString(culture);
            PurchaseCostInput.Text = offer.UnitCost.ToString("G29", culture);
            InventoryFeedback.Text = "Partida prellenada. Confirma cantidad, proveedor y costo en Orden de compra; todavía no se agregó ni creó ninguna orden.";
        });
    }

    private async void ReplenishmentCalculate_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || !TryInventoryNumber(ReorderPointInput.Text, out var point) ||
            !TryInventoryNumber(TargetStockInput.Text, out var target) || !TryInventoryNumber(PurchaseIncrementInput.Text, out var increment))
        { InventoryFeedback.Text = "Indica punto de pedido, objetivo e incremento de compra."; return; }
        var sku = SourcingSku.Text.Trim();
        await RunInventoryAsync(async (service, token) =>
        {
            if (sourcing is not { } source) return;
            var product = await FindInventoryProductAsync(token, sku);
            if (token != sessionToken) return;
            if (product is null) { ReplenishmentSummary.Text = ""; InventoryFeedback.Text = "Producto no encontrado."; return; }
            var result = await Task.Run(() => source.SuggestAsync(token, product.Product.Id, point, target, increment));
            if (token != sessionToken) return;
            if (result.Value is not { } suggestion)
            { ReplenishmentSummary.Text = ""; InventoryFeedback.Text = InventoryMessage(result.Status, "Sugerencia consultada."); return; }
            ReplenishmentSummary.Text = $"Existencia {suggestion.OnHand:G29} {suggestion.StockUnit} · entrada compatible pendiente {suggestion.Incoming:G29} · posición {suggestion.Position:G29}. " +
                (suggestion.RequiresReview ? "Hay partidas abiertas de versiones incompatibles. Revisa antes de comprar."
                : $"Sugerencia {suggestion.PurchaseQuantity:G29} {suggestion.PurchaseUnit} · posición proyectada {suggestion.ProjectedStock:G29} {suggestion.StockUnit}.");
            if (!suggestion.RequiresReview && suggestion.PurchaseQuantity > 0)
                SourcingQuantity.Text = suggestion.PurchaseQuantity.ToString(culture);
            InventoryFeedback.Text = "Sugerencia orientativa; no se creó orden.";
        });
    }

    private async void SourcingWithdraw_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || SourcingList.SelectedItem is not OfferDisplay selected ||
            selected.Offer.WithdrawnAtUtc is not null || string.IsNullOrWhiteSpace(SourcingWithdrawalReason.Text))
        { InventoryFeedback.Text = "Selecciona una cotización no retirada e indica el motivo."; return; }
        var reason = SourcingWithdrawalReason.Text.Trim();
        await RunInventoryAsync(async (service, token) =>
        {
            if (sourcing is not { } source) return;
            var result = await Task.Run(() => source.WithdrawAsync(token, selected.Offer.Id, reason));
            if (token != sessionToken) return;
            if (result.Status is InventoryStatus.Success or InventoryStatus.AlreadyRecorded)
            {
                SourcingWithdrawalReason.Text = "";
                SourcingList.ItemsSource = null;
                SourcingSummary.Text = "Cotización retirada; consulta nuevamente el historial o compara ofertas.";
            }
            InventoryFeedback.Text = InventoryMessage(result.Status, "Cotización retirada con historial conservado.");
        });
    }
}
