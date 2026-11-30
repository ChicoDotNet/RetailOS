using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Domain.Catalog;
using RetailOS.Persistence.Local;
using RetailOS.Persistence.Local.Catalog;

namespace RetailOS.Desktop.WinUI;

public sealed partial class MainWindow
{
    private CatalogService? catalog;
    private string? catalogToken;
    private bool catalogCanEdit;
    private bool catalogBusy;
    private bool catalogLoadingSelection;
    private ProductEntry? editingProduct;

    private sealed record CatalogDisplayRow(ProductEntry Entry)
    {
        public string Label => $"{Entry.Product.Sku} · {Entry.Product.Name} · {Entry.Product.SaleUnit.Symbol}" +
            (Entry.Active ? "" : " · Inactivo") + (Entry.MasterTemplateId is null ? "" : " · Plantilla vinculada");
    }

    private void OnCatalogIdentityChanged(AuthenticatedSession? session)
    {
        var next = session?.Token;
        if (!string.Equals(catalogToken, next, StringComparison.Ordinal))
        {
            catalogToken = next;
            CatalogList.ItemsSource = null;
            ProductDepartment.ItemsSource = null;
            CatalogInactive.IsChecked = false;
            ClearProductEditor();
            CatalogCount.Text = "";
            SetQuickMaster(null);
        }
        if (session is null) ClearPriceWorkspace();
        catalogCanEdit = session is not null && LocalPermissions.Allows(session.Role, LocalPermission.ManageCatalog);
        CatalogSignIn.Visibility = session is null ? Visibility.Visible : Visibility.Collapsed;
        CatalogWorkspace.Visibility = session is null ? Visibility.Collapsed : Visibility.Visible;
        CatalogEditPanel.Visibility = catalogCanEdit ? Visibility.Visible : Visibility.Collapsed;
        QuickProductPanel.Visibility = catalogCanEdit ? Visibility.Visible : Visibility.Collapsed;
        if (session is null) { QuickCodeIsBarcode.IsChecked = true; QuickCode.Text = QuickName.Text = QuickDepartment.Text = QuickCost.Text = QuickSalePrice.Text = QuickOpening.Text = QuickWholesalePrice.Text = QuickWholesaleQuantity.Text = ""; SetQuickMaster(null); QuickFeedback.IsOpen = false; }
        PriceAdminPanel.Visibility = catalogCanEdit ? Visibility.Visible : Visibility.Collapsed;
        CatalogInactive.Visibility = catalogCanEdit ? Visibility.Visible : Visibility.Collapsed;
        if (session is null) CatalogFeedback.Text = "Inicia sesión para consultar el catálogo.";
    }

    private void CatalogSignIn_Click(object sender, RoutedEventArgs args)
        => Navigation.SelectedItem = Navigation.MenuItems.OfType<NavigationViewItem>().First(x => Equals(x.Tag, "settings"));

    private async Task<CatalogService?> GetCatalogAsync()
    {
        if (identity is null) return null;
        if (catalog is not null) return catalog;
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RetailOS", "Data", "store.db");
        var store = new LocalStore(path);
        await Task.Run(() => store.InitializeAsync());
        priceBook = new RetailOS.Application.Pricing.PriceBookService(identity, new RetailOS.Persistence.Local.Pricing.LocalPriceBook(store));
        catalogImport = new CatalogImportService(identity, new LocalCatalogImport(store), GetIndustrySource(), new RetailOS.Persistence.Local.Plugins.LocalIndustryRepository(store));
        catalog = new CatalogService(identity, new LocalCatalogRepository(store));
        return catalog;
    }

    private async Task RunCatalogAsync(Func<CatalogService, string, Task> work)
    {
        if (catalogBusy || identity is null || sessionToken is null) return;
        var token = sessionToken;
        catalogBusy = true;
        CatalogProgress.IsActive = true;
        CatalogProgress.Visibility = Visibility.Visible;
        CatalogWorkspace.IsHitTestVisible = false;
        try
        {
            var service = await GetCatalogAsync();
            if (service is not null && token == sessionToken) await work(service, token);
        }
        catch (ArgumentException)
        {
            if (token == sessionToken) CatalogFeedback.Text = "Revisa los nombres, unidades, factores y códigos del producto.";
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Write("Catalog operation failed: " + ex.GetType().Name);
            if (token == sessionToken) CatalogFeedback.Text = "No se pudo confirmar la operación local. Reintenta y verifica los resultados.";
        }
        finally
        {
            catalogBusy = false;
            CatalogProgress.IsActive = false;
            CatalogProgress.Visibility = Visibility.Collapsed;
            CatalogWorkspace.IsHitTestVisible = true;
        }
    }

    private Task RefreshCatalogSafeAsync() => RunCatalogAsync(RefreshCatalogAsync);

    private async Task RefreshCatalogAsync(CatalogService service, string token)
    {
        var query = CatalogQuery.Text;
        var inactive = catalogCanEdit && CatalogInactive.IsChecked == true;
        var departmentResult = await Task.Run(() => service.ListDepartmentsAsync(token));
        var result = await Task.Run(() => service.SearchAsync(token, query, inactive));
        if (token != sessionToken) return;
        if (departmentResult.Status == CatalogStatus.Denied || result.Status == CatalogStatus.Denied)
        {
            identity?.Logout(token);
            sessionToken = null;
            OnCatalogIdentityChanged(null);
            await RefreshIdentitySafeAsync();
            return;
        }
        if (result.Status != CatalogStatus.Success || departmentResult.Status != CatalogStatus.Success || result.Value is null || departmentResult.Value is null)
        {
            CatalogFeedback.Text = "Revisa la búsqueda e intenta nuevamente.";
            return;
        }
        var selectedDepartment = (ProductDepartment.SelectedItem as DepartmentInfo)?.Id;
        ProductDepartment.ItemsSource = departmentResult.Value;
        if (departmentResult.Value is not null)
            ProductDepartment.SelectedItem = departmentResult.Value.FirstOrDefault(d => d.Id == selectedDepartment) ?? departmentResult.Value.FirstOrDefault();
        CatalogList.ItemsSource = result.Value.Select(x => new CatalogDisplayRow(x)).ToArray();
        SelectPriceProduct(null);
        await RefreshPriceListsAsync(token);
        if (token != sessionToken) return;
        CatalogCount.Text = result.Value.Count == 100 ? "100 resultados (refina la búsqueda para ver otros productos)." : $"{result.Value.Count} productos encontrados.";
        CatalogFeedback.Text = result.Value.Count == 0 ? "Sin productos para esta búsqueda. Agrega uno si tienes permisos." : "Catálogo local disponible.";
    }

    private async void CatalogSearch_Click(object sender, RoutedEventArgs args) => await RefreshCatalogSafeAsync();

    private async void CatalogDepartment_Click(object sender, RoutedEventArgs args)
    {
        if (!catalogCanEdit || catalogBusy) return;
        var name = DepartmentName.Text;
        await RunCatalogAsync(async (service, token) =>
        {
            var result = await Task.Run(() => service.CreateDepartmentAsync(token, name));
            if (token != sessionToken) return;
            if (result.Status == CatalogStatus.Success)
            {
                DepartmentName.Text = "";
                await RefreshCatalogAsync(service, token);
                if (token != sessionToken) return;
                ProductDepartment.SelectedItem = (ProductDepartment.ItemsSource as IReadOnlyList<DepartmentInfo>)?.FirstOrDefault(d => d.Id == result.Value!.Id);
            }
            CatalogFeedback.Text = CatalogMessage(result.Status, "Departamento creado.");
        });
    }

    private void CatalogNew_Click(object sender, RoutedEventArgs args)
    {
        if (catalogBusy || !catalogCanEdit) return;
        ClearProductEditor();
        ProductSku.Focus(FocusState.Programmatic);
    }

    private void ClearProductEditor()
    {
        catalogLoadingSelection = true;
        try
        {
            editingProduct = null;
            SelectPriceProduct(null);
            CatalogList.SelectedItem = null;
            CatalogEditTitle.Text = "Nuevo producto";
            ProductSku.Text = ProductName.Text = ProductBarcodes.Text = "";
            ProductKindInput.SelectedIndex = ProductDimension.SelectedIndex = 0;
            StockSymbol.Text = PurchaseSymbol.Text = SaleSymbol.Text = "pza";
            StockFactor.Text = PurchaseFactor.Text = SaleFactor.Text = "1";
            ProductActive.IsChecked = true;
        }
        finally { catalogLoadingSelection = false; }
    }

    private void CatalogDimension_Changed(object sender, SelectionChangedEventArgs args)
    {
        if (!initialized || catalogLoadingSelection || StockSymbol is null || catalogBusy) return;
        var symbol = ProductDimension.SelectedIndex switch { 1 => "kg", 2 => "L", 3 => "m", _ => "pza" };
        StockSymbol.Text = PurchaseSymbol.Text = SaleSymbol.Text = symbol;
        StockFactor.Text = PurchaseFactor.Text = SaleFactor.Text = "1";
    }

    private void CatalogSelection_Changed(object sender, SelectionChangedEventArgs args)
    {
        if (catalogLoadingSelection || catalogBusy) return;
        var row = CatalogList.SelectedItem as CatalogDisplayRow;
        SelectPriceProduct(row?.Entry);
        if (catalogCanEdit && row is not null) LoadProductEditor(row.Entry);
    }

    private void LoadProductEditor(ProductEntry entry)
    {
        catalogLoadingSelection = true;
        try
        {
            editingProduct = entry;
            SelectPriceProduct(entry);
            var p = entry.Product;
            CatalogEditTitle.Text = $"Editar producto · versión {entry.Version}";
            ProductSku.Text = p.Sku;
            ProductName.Text = p.Name;
            ProductDepartment.SelectedItem = (ProductDepartment.ItemsSource as IReadOnlyList<DepartmentInfo>)?.FirstOrDefault(d => d.Id == p.DepartmentId);
            ProductKindInput.SelectedIndex = p.Kind == ProductKind.Service ? 1 : 0;
            ProductDimension.SelectedIndex = (int)p.StockUnit.Dimension - 1;
            StockSymbol.Text = p.StockUnit.Symbol; StockFactor.Text = p.StockUnit.FactorToBase.ToString(culture);
            PurchaseSymbol.Text = p.PurchaseUnit.Symbol; PurchaseFactor.Text = p.PurchaseUnit.FactorToBase.ToString(culture);
            SaleSymbol.Text = p.SaleUnit.Symbol; SaleFactor.Text = p.SaleUnit.FactorToBase.ToString(culture);
            ProductBarcodes.Text = string.Join(", ", p.Barcodes);
            ProductActive.IsChecked = entry.Active;
        }
        finally { catalogLoadingSelection = false; }
    }

    private async void CatalogSave_Click(object sender, RoutedEventArgs args)
    {
        if (catalogBusy || !catalogCanEdit) return;
        if (ProductDepartment.SelectedItem is not DepartmentInfo department)
        { CatalogFeedback.Text = "Selecciona o crea un departamento."; return; }
        var dim = (QuantityDimension)(ProductDimension.SelectedIndex + 1);
        UnitOfMeasure stock, purchase, sale;
        try
        {
            stock = MakeUnit(StockSymbol.Text, StockFactor.Text, dim);
            purchase = MakeUnit(PurchaseSymbol.Text, PurchaseFactor.Text, dim);
            sale = MakeUnit(SaleSymbol.Text, SaleFactor.Text, dim);
        }
        catch (ArgumentException)
        { CatalogFeedback.Text = "Los factores deben ser decimales positivos y las unidades compatibles."; return; }
        var draft = new ProductDraft(editingProduct?.Product.Id, editingProduct?.Version ?? 0, ProductSku.Text,
            ProductName.Text, department.Id, ProductKindInput.SelectedIndex == 1 ? ProductKind.Service : ProductKind.Stocked,
            stock, purchase, sale, ProductBarcodes.Text.Split([',', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            ProductActive.IsChecked == true);
        await RunCatalogAsync(async (service, token) =>
        {
            if (editingProduct?.Active == true && !draft.Active)
            {
                var dialog = new ContentDialog
                {
                    XamlRoot = ShellRoot.XamlRoot, Title = "Desactivar producto",
                    Content = "El producto dejará de aparecer en búsquedas activas. Se conserva su historial.",
                    PrimaryButtonText = "Desactivar", CloseButtonText = "Cancelar", DefaultButton = ContentDialogButton.Close
                };
                if (await dialog.ShowAsync() != ContentDialogResult.Primary || token != sessionToken) return;
            }
            var result = await Task.Run(() => service.SaveAsync(token, draft));
            if (token != sessionToken) return;
            if (result.Status == CatalogStatus.Success)
            {
                CatalogQuery.Text = result.Value!.Product.Sku;
                CatalogInactive.IsChecked = !result.Value.Active;
                await RefreshCatalogAsync(service, token);
                if (token != sessionToken) return;
                LoadProductEditor(result.Value);
            }
            CatalogFeedback.Text = CatalogMessage(result.Status, "Producto guardado.");
        });
    }

    private UnitOfMeasure MakeUnit(string symbol, string factor, QuantityDimension dim)
    {
        if (!decimal.TryParse(factor, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign |
            NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, culture, out var value))
            throw new ArgumentException("Invalid factor.");
        return UnitOfMeasure.Create(symbol, dim, value);
    }

    private static string CatalogMessage(CatalogStatus status, string success) => status switch
    {
        CatalogStatus.Success => success,
        CatalogStatus.Duplicate => "Ya existe un departamento, SKU o código de barras con ese identificador.",
        CatalogStatus.Denied => "Tu sesión o permiso ya no está disponible. Inicia sesión nuevamente.",
        CatalogStatus.VersionConflict => "El producto cambió. Busca de nuevo antes de editar.",
        CatalogStatus.NotFound => "El producto o departamento no está disponible.",
        _ => "Revisa los datos requeridos y las unidades."
    };
}
