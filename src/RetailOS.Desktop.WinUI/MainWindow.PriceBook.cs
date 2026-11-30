using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using RetailOS.Application.Catalog;
using RetailOS.Application.Pricing;
using RetailOS.Domain.Pricing;

namespace RetailOS.Desktop.WinUI;

public sealed partial class MainWindow
{
    private PriceBookService? priceBook;
    private CatalogImportService? catalogImport;
    private ProductEntry? priceProduct;

    private void SelectPriceProduct(ProductEntry? product)
    {
        priceProduct = product;
        PriceProductText.Text = product is null ? "Selecciona un producto de los resultados."
            : $"{product.Product.Sku} · {product.Product.Name} · venta por {product.Product.SaleUnit.Symbol} · v{product.Version}";
        PriceFeedback.Text = "";
    }

    private void ClearPriceWorkspace()
    {
        SelectPriceProduct(null);
        PriceListInput.ItemsSource = null;
        PriceListName.Text = RuleCost.Text = RuleValue.Text = RuleStart.Text = RuleEnd.Text = CsvInput.Text = CsvFeedback.Text = "";
    }

    private void PriceList_Changed(object sender, SelectionChangedEventArgs args)
    {
        if (initialized && PriceFeedback is not null) PriceFeedback.Text = "";
    }

    private async Task RefreshPriceListsAsync(string token)
    {
        if (priceBook is null) return;
        var selected = (PriceListInput.SelectedItem as PriceListInfo)?.Id;
        var result = await Task.Run(() => priceBook.ListsAsync(token));
        if (token != sessionToken) return;
        PriceListInput.ItemsSource = result.Value;
        PriceListInput.SelectedItem = result.Value?.FirstOrDefault(x => x.Id == selected) ?? result.Value?.FirstOrDefault();
    }

    private decimal PriceNumber(string text)
    {
        if (!decimal.TryParse(text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign |
            NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, culture, out var number))
            throw new ArgumentException("Invalid amount.");
        return number;
    }

    private static DateTimeOffset ParseRuleDate(string text)
    {
        var value = text.Trim();
        if (!(value.EndsWith('Z') || (value.Length >= 6 && (value[^6] == '+' || value[^6] == '-') && value[^3] == ':')) ||
            !DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            throw new ArgumentException("Date requires timezone.");
        return date;
    }

    private async void PriceListCreate_Click(object sender, RoutedEventArgs args)
    {
        if (!catalogCanEdit || catalogBusy || priceBook is null) return;
        var name = PriceListName.Text;
        await RunCatalogAsync(async (_, token) =>
        {
            var result = await Task.Run(() => priceBook.CreateListAsync(token, name));
            if (token != sessionToken) return;
            if (result.Status == PriceBookStatus.Success)
            {
                PriceListName.Text = "";
                await RefreshPriceListsAsync(token);
                if (token != sessionToken) return;
                PriceListInput.SelectedItem = (PriceListInput.ItemsSource as IReadOnlyList<PriceListInfo>)?.FirstOrDefault(x => x.Id == result.Value!.Id);
            }
            PriceFeedback.Text = PriceMessage(result.Status, "Lista creada.");
        });
    }

    private async void PriceQuote_Click(object sender, RoutedEventArgs args)
    {
        if (catalogBusy || priceBook is null || priceProduct is not { } product || PriceListInput.SelectedItem is not PriceListInfo list)
        { PriceFeedback.Text = "Selecciona producto y lista."; return; }
        decimal quantity;
        try { quantity = PriceNumber(QuoteQuantity.Text); }
        catch (ArgumentException) { PriceFeedback.Text = "Ingresa una cantidad válida."; return; }
        await RunCatalogAsync(async (_, token) =>
        {
            var result = await Task.Run(() => priceBook.QuoteAsync(token, product.Product.Id, list.Id, quantity));
            if (token != sessionToken || priceProduct?.Product.Id != product.Product.Id) return;
            PriceFeedback.Text = result.Value is { } quote
                ? $"Precio neto unitario: {quote.UnitPrice.ToString("C2", culture)} · Regla v{quote.RuleVersion}" +
                    (quote.RequiresApproval ? " · Requiere autorización (no concede permiso)." : " · Cumple margen mínimo.")
                : PriceMessage(result.Status, "Precio disponible.");
        });
    }

    private async void PriceRuleSave_Click(object sender, RoutedEventArgs args)
    {
        if (!catalogCanEdit || catalogBusy || priceBook is null || priceProduct is not { } product || PriceListInput.SelectedItem is not PriceListInfo list)
        { PriceFeedback.Text = "Selecciona producto y lista con una cuenta administradora."; return; }
        PriceDraft draft;
        try
        {
            var method = (PriceMethod)(RuleMethod.SelectedIndex + 1);
            var amount = PriceNumber(RuleValue.Text);
            if (method != PriceMethod.Fixed) amount /= 100m;
            draft = new(product.Product.Id, product.Version, list.Id, RuleBranchOnly.IsChecked == true, PriceNumber(RuleCost.Text),
                method, amount, RuleIncrement.SelectedIndex switch { 0 => .01m, 2 => 1m, _ => .5m },
                PriceNumber(RuleFloor.Text) / 100m, PriceNumber(RuleMinQty.Text),
                string.IsNullOrWhiteSpace(RuleStart.Text) ? DateTimeOffset.UtcNow : ParseRuleDate(RuleStart.Text),
                string.IsNullOrWhiteSpace(RuleEnd.Text) ? null : ParseRuleDate(RuleEnd.Text));
        }
        catch (ArgumentException) { PriceFeedback.Text = "Revisa importes, cantidades, porcentajes y fechas con zona horaria."; return; }
        await RunCatalogAsync(async (_, token) =>
        {
            var result = await Task.Run(() => priceBook.AddRuleAsync(token, draft));
            if (token != sessionToken) return;
            if (result.Value is { } saved)
            {
                RuleStart.Text = saved.Rule.ValidFrom.ToString("O", CultureInfo.InvariantCulture);
                PriceFeedback.Text = $"Regla guardada · versión {saved.Rule.Version}. Consulta el precio para verificar vigencia y margen.";
            }
            else PriceFeedback.Text = PriceMessage(result.Status, "Regla guardada.");
        });
    }

    private async void CsvPreview_Click(object sender, RoutedEventArgs args)
    {
        if (!catalogCanEdit || catalogBusy) return;
        var csv = CsvInput.Text;
        await RunCatalogAsync(async (_, token) =>
        {
            if (catalogImport is null) return;
            var preview = await Task.Run(() => catalogImport.PreviewAsync(token, csv));
            if (token != sessionToken) return;
            CsvFeedback.Text = PreviewText(preview);
        });
    }

    private static string PreviewText(CsvPreview preview) =>
        $"{preview.Rows.Count} filas válidas, {preview.Issues.Count} incidencias. No se ha escrito ningún dato.\n" +
        string.Join("\n", preview.Issues.Take(20).Select(x => $"Fila {x.Row}: {x.Message}")) +
        (preview.IsValid ? "\n" + string.Join("\n", preview.Rows.Take(5).Select(x => $"{x.Sku} · {x.Name} · {x.Unit} · {x.SalePrice:C2} · existencia {x.OpeningQuantity ?? 0} · mayoreo {x.WholesalePrice?.ToString("C2") ?? "—"}")) : "");

    private async void CsvImport_Click(object sender, RoutedEventArgs args)
    {
        if (!catalogCanEdit || catalogBusy || catalogImport is null || PriceListInput.SelectedItem is not PriceListInfo list)
        { CsvFeedback.Text = "Selecciona una lista de precios."; return; }
        var csv = CsvInput.Text;
        decimal floor;
        try { floor = PriceNumber(RuleFloor.Text) / 100m; }
        catch (ArgumentException) { CsvFeedback.Text = "Revisa el margen mínimo."; return; }
        await RunCatalogAsync(async (service, token) =>
        {
            if (catalogImport is null) return;
            var preview = await Task.Run(() => catalogImport.PreviewAsync(token, csv));
            if (token != sessionToken) return;
            CsvFeedback.Text = PreviewText(preview);
            if (!preview.IsValid) return;
            var dialog = new ContentDialog
            {
                XamlRoot = ShellRoot.XamlRoot, Title = "Importar productos nuevos",
                Content = $"Se intentará importar {preview.Rows.Count} productos con precios netos en {list.Name}. Incluye existencias iniciales positivas y precios de mayoreo si se indicaron. Si existe un código o plantilla duplicada, se cancela el lote. No se cambian productos existentes.",
                PrimaryButtonText = "Importar", CloseButtonText = "Cancelar", DefaultButton = ContentDialogButton.Close
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary || token != sessionToken) return;
            var result = await Task.Run(() => catalogImport.ImportNewAsync(token, list.Id, csv, floor));
            if (token != sessionToken) return;
            if (result.Status == CatalogStatus.Success)
            {
                CsvInput.Text = CatalogQuery.Text = "";
                await RefreshCatalogAsync(service, token);
                if (token != sessionToken) return;
            }
            CsvFeedback.Text = $"{result.Created} productos creados. " + CatalogMessage(result.Status, "Importación completa.") + "\n" +
                string.Join("\n", result.Issues.Take(20).Select(x => $"Fila {x.Row}: {x.Message}"));
        });
    }

    private static string PriceMessage(PriceBookStatus status, string success) => status switch
    {
        PriceBookStatus.Success => success,
        PriceBookStatus.Denied => "No tienes autorización o tu sesión expiró.",
        PriceBookStatus.Duplicate => "La lista ya existe.",
        PriceBookStatus.NotFound => "No existe un precio vigente para este producto y lista.",
        PriceBookStatus.StaleProduct => "El producto cambió. Guarda una regla para su versión actual.",
        PriceBookStatus.Ambiguous => "Hay reglas con la misma precedencia; consulta al encargado.",
        _ => "Revisa los datos y cantidades."
    };
}
