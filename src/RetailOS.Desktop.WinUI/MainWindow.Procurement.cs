using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using RetailOS.Application.Inventory;
using Windows.ApplicationModel.DataTransfer;

namespace RetailOS.Desktop.WinUI;

public sealed partial class MainWindow
{
    private ProcurementService? procurement;
    private ProcurementRequestDraft? pendingProcurement;
    private Guid? procurementLinksProduct;
    private sealed record LinkDisplay(ProductSupplierInfo Link)
    {
        public string Label => $"{Link.SupplierName} · {Link.SupplierSku ?? "sin código externo"}";
    }
    private sealed record RequestDisplay(ProcurementRequestInfo Request)
    {
        public string Label => $"{Request.Sku} · {Request.Quantity:G29} {Request.PurchaseUnit} · {Request.Status} · {Request.ResponseDeadline:yyyy-MM-dd}";
    }

    private void ResetProcurementWorkspace()
    {
        pendingProcurement = null; procurementLinksProduct = null;
        ProcurementLinksList.ItemsSource = null; ProcurementRequestsList.ItemsSource = null;
        ProcurementSupplierSku.Text = ProcurementDeadline.Text = ProcurementPurpose.Text = ProcurementReason.Text = "";
        ProcurementQty.Text = "1"; ProcurementDetails.Text = "";
        ProcurementRepliesList.ItemsSource = null; ProcurementReplySummary.Text = "";
    }

    private async void ProcurementLink_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || SourcingSupplier.SelectedItem is not SupplierInfo supplier)
        { InventoryFeedback.Text = "Selecciona producto y proveedor."; return; }
        var sku = SourcingSku.Text.Trim();
        var externalSku = ProcurementSupplierSku.Text;
        await RunInventoryAsync(async (service, token) =>
        {
            if (procurement is not { } p) return;
            var product = await FindInventoryProductAsync(token, sku);
            if (token != sessionToken) return;
            if (product is null) { InventoryFeedback.Text = "Producto no encontrado."; return; }
            var result = await Task.Run(() => p.LinkAsync(token, new(product.Product.Id, supplier.Id, externalSku)));
            if (token != sessionToken) return;
            if (result.Status is InventoryStatus.Success or InventoryStatus.AlreadyRecorded)
                await LoadProcurementLinksAsync(p, token, product.Product.Id);
            InventoryFeedback.Text = InventoryMessage(result.Status, "Proveedor asociado sin registrar cotización.");
        });
    }

    private async void ProcurementLinks_Click(object sender, RoutedEventArgs args)
    {
        var sku = SourcingSku.Text.Trim();
        await RunInventoryAsync(async (service, token) =>
        {
            if (procurement is not { } p) return;
            var product = await FindInventoryProductAsync(token, sku);
            if (token != sessionToken) return;
            procurementLinksProduct = null; ProcurementLinksList.ItemsSource = null;
            if (product is null) { InventoryFeedback.Text = "Producto no encontrado."; return; }
            await LoadProcurementLinksAsync(p, token, product.Product.Id);
        });
    }

    private async Task LoadProcurementLinksAsync(ProcurementService p, string token, Guid productId)
    {
        var result = await Task.Run(() => p.ListLinksAsync(token, productId));
        if (token != sessionToken) return;
        procurementLinksProduct = result.Value is null ? null : productId;
        ProcurementLinksList.ItemsSource = result.Value?.Select(x => new LinkDisplay(x)).ToArray();
        InventoryFeedback.Text = InventoryMessage(result.Status, $"{result.Value?.Count ?? 0} proveedores asociados; selecciona destinatarios.");
    }

    private async void ProcurementCreate_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || !TryInventoryNumber(ProcurementQty.Text, out var qty) ||
            !TryPurchaseDate(ProcurementDeadline.Text, out var deadline))
        { InventoryFeedback.Text = "Captura cantidad y fecha límite."; return; }
        var ids = ProcurementLinksList.SelectedItems.OfType<LinkDisplay>().Select(x => x.Link.SupplierId).OrderBy(x => x).ToArray();
        var sku = SourcingSku.Text.Trim(); var purpose = ProcurementPurpose.Text.Trim();
        await RunInventoryAsync(async (service, token) =>
        {
            if (procurement is not { } p) return;
            var product = await FindInventoryProductAsync(token, sku);
            if (token != sessionToken) return;
            if (product is null || product.Product.Id != procurementLinksProduct)
            { InventoryFeedback.Text = "Consulta los proveedores del SKU actual antes de seleccionar destinatarios."; return; }
            var draft = new ProcurementRequestDraft(pendingProcurement?.Id ?? Guid.NewGuid(), product.Product.Id,
                product.Version, qty, deadline, purpose, ids);
            if (pendingProcurement is { } prior && (prior.ProductId != draft.ProductId || prior.ProductVersion != draft.ProductVersion ||
                prior.Quantity != qty || prior.ResponseDeadline != deadline || prior.Purpose != purpose ||
                !prior.SupplierIds.SequenceEqual(ids)))
            { InventoryFeedback.Text = "Hay una solicitud sin confirmar. Repite sus datos originales."; return; }
            pendingProcurement = draft;
            var result = await Task.Run(() => p.CreateAsync(token, draft));
            if (token != sessionToken) return;
            pendingProcurement = null;
            if (result.Status is InventoryStatus.Success or InventoryStatus.AlreadyRecorded)
                await LoadProcurementRequestsAsync(p, token, product.Product.Id, draft.Id);
            InventoryFeedback.Text = InventoryMessage(result.Status, "Borrador registrado; no se envió ninguna solicitud.");
        });
    }

    private async void ProcurementList_Click(object sender, RoutedEventArgs args)
    {
        var sku = SourcingSku.Text.Trim();
        await RunInventoryAsync(async (service, token) =>
        {
            if (procurement is not { } p) return;
            var product = await FindInventoryProductAsync(token, sku);
            if (token != sessionToken) return;
            ProcurementRequestsList.ItemsSource = null;
            if (product is null) { InventoryFeedback.Text = "Producto no encontrado."; return; }
            await LoadProcurementRequestsAsync(p, token, product.Product.Id, null);
        });
    }

    private async Task LoadProcurementRequestsAsync(ProcurementService p, string token, Guid productId, Guid? selection)
    {
        var result = await Task.Run(() => p.ListRequestsAsync(token, productId));
        if (token != sessionToken) return;
        var rows = result.Value?.Select(x => new RequestDisplay(x)).ToArray();
        ProcurementRequestsList.ItemsSource = rows;
        ProcurementRequestsList.SelectedItem = rows?.FirstOrDefault(x => x.Request.Id == selection);
        InventoryFeedback.Text = InventoryMessage(result.Status, $"{rows?.Length ?? 0} solicitudes consultadas.");
    }

    private void ProcurementSelection_Changed(object sender, SelectionChangedEventArgs args)
    {
        if (!initialized) return;
        ProcurementRepliesList.ItemsSource = null; ProcurementReplySummary.Text = "";
        if (ProcurementRequestsList.SelectedItem is not RequestDisplay row) { ProcurementDetails.Text = ""; return; }
        var r = row.Request;
        ProcurementDetails.Text = $"Folio {r.Id:D} · {r.ProductName} · {r.Quantity:G29} {r.PurchaseUnit} · v{r.ProductVersion}\n" +
            $"Motivo: {r.Purpose} · fecha límite {r.ResponseDeadline:yyyy-MM-dd}\n" +
            $"Destinatarios: {string.Join(", ", r.Suppliers.Select(x => x.SupplierName))}\n" +
            $"Liberación: {r.ReleaseReason ?? "pendiente"} · cierre/cancelación: {r.CompletionReason ?? "pendiente"}";
    }

    private async void ProcurementRelease_Click(object sender, RoutedEventArgs args) => await TransitionProcurementAsync(ProcurementRequestStatus.Released);
    private async void ProcurementClose_Click(object sender, RoutedEventArgs args) => await TransitionProcurementAsync(ProcurementRequestStatus.Closed);
    private async void ProcurementCancel_Click(object sender, RoutedEventArgs args) => await TransitionProcurementAsync(ProcurementRequestStatus.Cancelled);

    private async Task TransitionProcurementAsync(ProcurementRequestStatus target)
    {
        if (!inventoryCanManage || inventoryBusy || ProcurementRequestsList.SelectedItem is not RequestDisplay row ||
            string.IsNullOrWhiteSpace(ProcurementReason.Text))
        { InventoryFeedback.Text = "Selecciona solicitud y captura motivo."; return; }
        var reason = ProcurementReason.Text.Trim();
        await RunInventoryAsync(async (service, token) =>
        {
            if (procurement is not { } p) return;
            var result = await Task.Run(() => p.TransitionAsync(token, row.Request.Id, target, reason));
            if (token != sessionToken) return;
            if (result.Status is InventoryStatus.Success or InventoryStatus.AlreadyRecorded)
            {
                ProcurementReason.Text = "";
                await LoadProcurementRequestsAsync(p, token, row.Request.ProductId, row.Request.Id);
            }
            InventoryFeedback.Text = InventoryMessage(result.Status, "Estado actualizado; no se envió mensaje ni se creó orden.");
        });
    }

    private async void ProcurementCopy_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || ProcurementRequestsList.SelectedItem is not RequestDisplay row) return;
        await RunInventoryAsync(async (service, token) =>
        {
            if (procurement is not { } p) return;
            var result = await Task.Run(() => p.ListRequestsAsync(token, row.Request.ProductId));
            if (token != sessionToken) return;
            var r = result.Value?.SingleOrDefault(x => x.Id == row.Request.Id && x.Status == ProcurementRequestStatus.Released);
            if (r is null || r.ResponseDeadline < DateOnly.FromDateTime(DateTime.Today))
            { InventoryFeedback.Text = "Solo se puede copiar una solicitud liberada cuya fecha límite no haya vencido."; return; }
            // Do not disclose internal purpose, supplier identities or competitors' prices to a recipient.
            var message = $"Solicitud de cotización {r.Id:D}\nProducto: {r.Sku} — {r.ProductName}\nCantidad: {r.Quantity.ToString("G29", culture)} {r.PurchaseUnit}\n" +
                $"Fecha límite de respuesta: {r.ResponseDeadline:yyyy-MM-dd}\nFavor de indicar costo neto unitario en MXN, mínimo de compra, vigencia, plazo de entrega, flete e impuestos por separado.\n" +
                "Esta solicitud no constituye una orden de compra.";
            var data = new DataPackage();
            data.SetText(message);
            Clipboard.SetContent(data);
            InventoryFeedback.Text = "Solicitud copiada. Revisa y envía manualmente al proveedor correspondiente.";
        });
    }

    private async void ProcurementAttach_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || ProcurementRequestsList.SelectedItem is not RequestDisplay request ||
            SourcingList.SelectedItem is not OfferDisplay quote)
        { InventoryFeedback.Text = "Selecciona solicitud y cotización registrada."; return; }
        await RunInventoryAsync(async (service, token) =>
        {
            if (procurement is not { } p) return;
            var result = await Task.Run(() => p.AttachOfferAsync(token, request.Request.Id, quote.Offer.Id));
            if (token != sessionToken) return;
            ProcurementRepliesList.ItemsSource = null; ProcurementReplySummary.Text = "";
            InventoryFeedback.Text = InventoryMessage(result.Status, "Respuesta vinculada; compara las ofertas de la solicitud.");
        });
    }

    private async void ProcurementCompare_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || ProcurementRequestsList.SelectedItem is not RequestDisplay request)
        { InventoryFeedback.Text = "Selecciona una solicitud liberada."; return; }
        var date = DateOnly.FromDateTime(DateTime.Today);
        await RunInventoryAsync(async (service, token) =>
        {
            if (procurement is not { } p) return;
            var result = await Task.Run(() => p.CompareRepliesAsync(token, request.Request.Id, date));
            if (token != sessionToken) return;
            ProcurementRepliesList.ItemsSource = result.Value?.Select(x => new OfferDisplay(x,
                $"{x.SupplierName} · {x.Reference} · {x.UnitCost.ToString("C2", culture)}/{x.PurchaseUnit} · {x.LeadDays} días · vence {x.ValidUntil:yyyy-MM-dd}")).ToArray();
            ProcurementReplySummary.Text = result.Value is null ? "" :
                $"{result.Value.Count} proveedores elegibles para {request.Request.Quantity:G29} {request.Request.PurchaseUnit} al {date:yyyy-MM-dd}. Neto, sin flete ni impuestos. No se adjudicó ninguna compra.";
            InventoryFeedback.Text = InventoryMessage(result.Status, "Respuestas de la solicitud comparadas.");
        });
    }

    private async void ProcurementReplyHistory_Click(object sender, RoutedEventArgs args)
    {
        if (!inventoryCanManage || inventoryBusy || ProcurementRequestsList.SelectedItem is not RequestDisplay request)
        { InventoryFeedback.Text = "Selecciona una solicitud."; return; }
        await RunInventoryAsync(async (service, token) =>
        {
            if (procurement is not { } p) return;
            var result = await Task.Run(() => p.ListRepliesAsync(token, request.Request.Id));
            if (token != sessionToken) return;
            ProcurementRepliesList.ItemsSource = result.Value?.Select(x => new OfferDisplay(x.Offer,
                $"{x.Offer.SupplierName} · {x.Offer.Reference} · {x.Offer.UnitCost.ToString("C2", culture)}/{x.Offer.PurchaseUnit} · vence {x.Offer.ValidUntil:yyyy-MM-dd} · vinculada {x.RecordedAtUtc.LocalDateTime:g}" +
                (x.Offer.WithdrawnAtUtc is null ? "" : $" · RETIRADA: {x.Offer.WithdrawalReason}"))).ToArray();
            ProcurementReplySummary.Text = $"{result.Value?.Count ?? 0} respuestas históricas; incluye no elegibles y no representa una adjudicación.";
            InventoryFeedback.Text = InventoryMessage(result.Status, "Historial de respuestas consultado.");
        });
    }
}
