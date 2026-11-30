using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using RetailOS.Application.Catalog;

namespace RetailOS.Desktop.WinUI;

public sealed partial class MainWindow
{
    private async void QuickProduct_Click(object sender, RoutedEventArgs args)
    {
        if (!catalogCanEdit || catalogBusy) return;
        decimal cost, salePrice;
        decimal? opening = null;
        try { cost = PriceNumber(QuickCost.Text); salePrice = PriceNumber(QuickSalePrice.Text); if (!string.IsNullOrWhiteSpace(QuickOpening.Text)) opening = PriceNumber(QuickOpening.Text); }
        catch (ArgumentException)
        { ShowQuickFeedback(InfoBarSeverity.Warning, "Revisa costo, precio y existencia inicial."); return; }
        var draft = new QuickProductDraft(QuickCode.Text, QuickName.Text, QuickDepartment.Text,
            QuickUnit.SelectedIndex switch { 1 => "kg", 2 => "l", 3 => "m", _ => "pza" }, cost, salePrice, QuickCodeIsBarcode.IsChecked == true, opening);
        await RunCatalogAsync(async (service, token) =>
        {
            if (catalogImport is null) { ShowQuickFeedback(InfoBarSeverity.Error, "El catálogo local no está disponible."); return; }
            ShowQuickFeedback(InfoBarSeverity.Informational, "Guardando producto y precio…");
            try
            {
                var result = await Task.Run(() => catalogImport.CreateQuickAsync(token, draft));
                if (token != sessionToken) return;
                if (result.Status != CatalogStatus.Success)
                {
                    ShowQuickFeedback(InfoBarSeverity.Warning, CatalogMessage(result.Status, "") + " " + string.Join(" ", result.Issues.Select(x => x.Message)));
                    return;
                }
                CatalogQuery.Text = draft.Code;
                QuickCode.Text = QuickName.Text = QuickCost.Text = QuickSalePrice.Text = QuickOpening.Text = "";
                QuickCodeIsBarcode.IsChecked = true;
                ShowQuickFeedback(InfoBarSeverity.Success, draft.OpeningQuantity is > 0 ? "Producto, precio e inventario inicial registrados. Margen mínimo: 30%." : "Producto y precio guardados en Menudeo. Sin existencia inicial. Margen mínimo: 30%.");
                await RefreshCatalogAsync(service, token);
                await RefreshPriceListsAsync(token);
            }
            catch (Exception ex)
            {
                StartupDiagnostics.Write("Quick product failed: " + ex.GetType().Name);
                if (token == sessionToken) ShowQuickFeedback(InfoBarSeverity.Error, "Consulta el código antes de reintentar; no se pudo confirmar el resultado.");
            }
        });
    }
    private void ShowQuickFeedback(InfoBarSeverity severity, string message)
    {
        QuickFeedback.Severity = severity;
        QuickFeedback.Message = message;
        QuickFeedback.IsOpen = true;
    }
}
