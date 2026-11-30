using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using RetailOS.Application.Catalog;
using RetailOS.Application.Plugins;
using RetailOS.Domain.Plugins;
using RetailOS.Persistence.Local;
using RetailOS.Persistence.Local.Plugins;

namespace RetailOS.Desktop.WinUI;

public sealed partial class MainWindow
{
    private LocalIndustryPackageStore? packageStore;
    private bool packageTrustLoaded;

    private LocalIndustryPackageStore? GetPackageStore()
    {
        if (packageTrustLoaded) return packageStore;
        // Trust is provisioned with the application, never imported from a downloaded package.
        var keyPath = Path.Combine(AppContext.BaseDirectory, "publisher-public.spki");
        if (!File.Exists(keyPath)) { packageTrustLoaded = true; return null; }
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RetailOS", "Plugins");
        var assemblyVersion = typeof(MainWindow).Assembly.GetName().Version ?? new Version(0, 1, 0);
        var coreVersion = new Version(assemblyVersion.Major, assemblyVersion.Minor, Math.Max(0, assemblyVersion.Build));
        packageStore = new LocalIndustryPackageStore(root, File.ReadAllText(keyPath), coreVersion);
        packageTrustLoaded = true;
        return packageStore;
    }

    private IIndustryCatalogSource GetIndustrySource() => GetPackageStore() is { } store
        ? new InstalledIndustryCatalogSource(store) : new EmbeddedIndustryCatalogSource();

    private async void IndustryInstall_Click(object sender, RoutedEventArgs args)
    {
        if (!catalogCanEdit || catalogBusy) return;
        await RunCatalogAsync(async (_, token) =>
        {
            var store = GetPackageStore();
            if (store is null)
            {
                ShowQuickFeedback(InfoBarSeverity.Warning, "La instalación no tiene una clave pública de editor provisionada. Se conserva el catálogo integrado.");
                return;
            }
            var pathInput = new TextBox { Header = "Ruta de archivo .retailplugin local", PlaceholderText = @"C:\Descargas\butchery.retailplugin" };
            var dialog = new ContentDialog
            {
                XamlRoot = ShellRoot.XamlRoot, Title = "Instalar catálogo comercial firmado",
                Content = pathInput, PrimaryButtonText = "Verificar e instalar", CloseButtonText = "Cancelar",
                DefaultButton = ContentDialogButton.Close
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary || token != sessionToken) return;
            var path = pathInput.Text.Trim();
            try
            {
                if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\", StringComparison.Ordinal) ||
                    !string.Equals(Path.GetExtension(path), ".retailplugin", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Expected local package.");
                var result = await Task.Run(async () =>
                {
                    using var stream = File.OpenRead(path);
                    if (stream.Length <= 0 || stream.Length > IndustryPackageCodec.MaxEnvelopeBytes)
                        throw new InvalidDataException("Invalid package size.");
                    var bytes = new byte[checked((int)stream.Length)];
                    stream.ReadExactly(bytes);
                    if (stream.ReadByte() != -1) throw new InvalidDataException("Package changed during read.");
                    return await new IndustryPackageInstallation(identity!, store).InstallAsync(token, bytes);
                });
                if (token != sessionToken) return;
                var success = result is IndustryPackageInstallStatus.Installed or IndustryPackageInstallStatus.AlreadyInstalled;
                ShowQuickFeedback(success ? InfoBarSeverity.Success : InfoBarSeverity.Warning, result switch
                {
                    IndustryPackageInstallStatus.Installed => "Catálogo instalado. Configura los giros para utilizarlo; no se modificó el inventario.",
                    IndustryPackageInstallStatus.AlreadyInstalled => "Esta versión ya está instalada.",
                    IndustryPackageInstallStatus.DowngradeRejected => "No se permite instalar una versión anterior.",
                    IndustryPackageInstallStatus.VersionConflict => "La misma versión contiene datos diferentes.",
                    _ => "Sin autorización."
                });
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is ArgumentException || ex is UnauthorizedAccessException || ex is System.Security.Cryptography.CryptographicException)
            {
                if (token == sessionToken) ShowQuickFeedback(InfoBarSeverity.Error, "Paquete rechazado o no accesible. Verifica origen, firma y versión.");
            }
        });
    }

    private async void IndustryDownload_Click(object sender, RoutedEventArgs args)
    {
        if (!catalogCanEdit || catalogBusy) return;
        await RunCatalogAsync(async (_, token) =>
        {
            var store = GetPackageStore();
            var endpointPath = Path.Combine(AppContext.BaseDirectory, "publisher-catalog-url.txt");
            if (store is null || !File.Exists(endpointPath))
            {
                ShowQuickFeedback(InfoBarSeverity.Warning, "El canal de distribución todavía no está provisionado en esta instalación.");
                return;
            }
            if (!Uri.TryCreate(File.ReadAllText(endpointPath).Trim(), UriKind.Absolute, out var endpoint))
            {
                ShowQuickFeedback(InfoBarSeverity.Error, "Canal de distribución inválido.");
                return;
            }
            var choices = new ComboBox { ItemsSource = MexicanIndustryCatalog.Modules, DisplayMemberPath = "Name",
                Header = "Giro comercial", HorizontalAlignment = HorizontalAlignment.Stretch };
            var dialog = new ContentDialog { XamlRoot = ShellRoot.XamlRoot, Title = "Descargar catálogo firmado",
                Content = choices, PrimaryButtonText = "Descargar e instalar", CloseButtonText = "Cancelar",
                IsPrimaryButtonEnabled = false, DefaultButton = ContentDialogButton.Close };
            choices.SelectionChanged += (_, _) => dialog.IsPrimaryButtonEnabled = choices.SelectedItem is IndustryModule;
            if (await dialog.ShowAsync() != ContentDialogResult.Primary || token != sessionToken || choices.SelectedItem is not IndustryModule module) return;
            try
            {
                ShowQuickFeedback(InfoBarSeverity.Informational, "Descargando y verificando catálogo…");
                var result = await Task.Run(async () =>
                {
                    using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
                    var bytes = await new IndustryPackageDownload(client, endpoint).DownloadAsync(module.Id);
                    return await new IndustryPackageInstallation(identity!, store).InstallAsync(token, bytes, expectedModuleId: module.Id);
                });
                if (token != sessionToken) return;
                var success = result is IndustryPackageInstallStatus.Installed or IndustryPackageInstallStatus.AlreadyInstalled;
                ShowQuickFeedback(success ? InfoBarSeverity.Success : InfoBarSeverity.Warning,
                    success ? "Catálogo verificado y disponible. Habilita el giro si aún no está seleccionado." : "No se instaló: versión anterior, conflicto o sesión sin autorización.");
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException || ex is InvalidDataException ||
                ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException || ex is System.Security.Cryptography.CryptographicException)
            {
                if (token == sessionToken) ShowQuickFeedback(InfoBarSeverity.Error, "No se pudo autenticar o descargar el paquete. No se modificó el inventario.");
            }
        });
    }

    private async Task<IndustryService> OpenIndustryAsync()
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RetailOS", "Data", "store.db");
        var store = new LocalStore(path);
        await Task.Run(() => store.InitializeAsync());
        return new IndustryService(identity!, new LocalIndustryRepository(store), GetIndustrySource());
    }

    private async void IndustryConfigure_Click(object sender, RoutedEventArgs args)
    {
        if (!catalogCanEdit || catalogBusy) return;
        await RunCatalogAsync(async (_, token) =>
        {
            var service = await OpenIndustryAsync();
            var current = await Task.Run(() => service.ReadAsync(token));
            if (token != sessionToken) return;
            if (current.Status != CatalogStatus.Success || current.Value is null)
            { ShowQuickFeedback(InfoBarSeverity.Warning, CatalogMessage(current.Status, "")); return; }
            var selected = current.Value.ModuleIds.ToHashSet(StringComparer.Ordinal);
            var items = new StackPanel { Spacing = 4 };
            var checks = new List<(string Id, CheckBox Input)>();
            foreach (var group in MexicanIndustryCatalog.Modules.GroupBy(x => x.Category))
            {
                items.Children.Add(new TextBlock { Text = group.Key, Margin = new Thickness(0, 10, 0, 4) });
                foreach (var module in group)
                {
                    var hasTemplates = GetIndustrySource().ReadModule(module.Id).Count > 0;
                    var check = new CheckBox { Content = module.Name + (hasTemplates ? "" : " · catálogo pendiente"), IsChecked = selected.Contains(module.Id) };
                    items.Children.Add(check);
                    checks.Add((module.Id, check));
                }
            }
            var dialog = new ContentDialog
            {
                XamlRoot = ShellRoot.XamlRoot, Title = "Giros comerciales · gratuitos",
                Content = new ScrollViewer { Content = items, MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
                PrimaryButtonText = "Guardar selección", CloseButtonText = "Cancelar", DefaultButton = ContentDialogButton.Primary
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary || token != sessionToken) return;
            var ids = checks.Where(x => x.Input.IsChecked == true).Select(x => x.Id).ToArray();
            var result = await Task.Run(() => service.SaveAsync(token, ids));
            if (token != sessionToken) return;
            ShowQuickFeedback(result.Status == CatalogStatus.Success ? InfoBarSeverity.Success : InfoBarSeverity.Warning,
                result.Value is { } value
                    ? $"{value.ModuleIds.Count} giros habilitados; {value.Products.Count} plantillas disponibles. No se modificó el inventario."
                    : CatalogMessage(result.Status, ""));
        });
    }

    private async void IndustryBrowse_Click(object sender, RoutedEventArgs args)
    {
        if (!catalogCanEdit || catalogBusy) return;
        await RunCatalogAsync(async (catalogService, token) =>
        {
            var service = await OpenIndustryAsync();
            var result = await Task.Run(() => service.ReadAsync(token));
            if (token != sessionToken) return;
            if (result.Status != CatalogStatus.Success || result.Value is not { } state)
            { ShowQuickFeedback(InfoBarSeverity.Warning, CatalogMessage(result.Status, "")); return; }
            if (state.Products.Count == 0)
            { ShowQuickFeedback(InfoBarSeverity.Informational, "Selecciona primero giros con plantillas disponibles."); return; }

            var search = new TextBox { PlaceholderText = "Busca por nombre", MaxLength = 200 };
            var list = new ListView { SelectionMode = ListViewSelectionMode.Single, MaxHeight = 320, DisplayMemberPath = "Name" };
            void Refresh() => list.ItemsSource = state.Products.Where(x =>
                System.Globalization.CultureInfo.GetCultureInfo("es-MX").CompareInfo.IndexOf(x.Name, search.Text,
                    System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0).ToArray();
            search.TextChanged += (_, _) => Refresh();
            Refresh();
            var panel = new StackPanel { Spacing = 8 };
            panel.Children.Add(new TextBlock { Text = "Plantillas genéricas. Verifica la presentación y captura costo y precio antes de guardar.", TextWrapping = TextWrapping.Wrap });
            panel.Children.Add(search); panel.Children.Add(list);
            var dialog = new ContentDialog
            {
                XamlRoot = ShellRoot.XamlRoot, Title = "Catálogo maestro",
                Content = panel, PrimaryButtonText = "Usar plantilla", CloseButtonText = "Cancelar",
                IsPrimaryButtonEnabled = false
            };
            list.SelectionChanged += (_, _) => dialog.IsPrimaryButtonEnabled = list.SelectedItem is MasterProductTemplate;
            if (await dialog.ShowAsync() != ContentDialogResult.Primary || token != sessionToken ||
                list.SelectedItem is not MasterProductTemplate product) return;
            var existing = await Task.Run(() => catalogService.SearchAsync(token, product.Id, true, 100));
            if (token != sessionToken) return;
            if (existing.Status != CatalogStatus.Success)
            { ShowQuickFeedback(InfoBarSeverity.Warning, CatalogMessage(existing.Status, "")); return; }
            var linked = existing.Value?.FirstOrDefault(x => x.MasterTemplateId == product.Id ||
                x.Product.Sku == product.Id.ToUpperInvariant());
            if (linked is not null)
            {
                SetQuickMaster(null);
                QuickCode.Text = QuickName.Text = QuickDepartment.Text = QuickCost.Text = QuickSalePrice.Text = QuickOpening.Text = QuickWholesalePrice.Text = QuickWholesaleQuantity.Text = "";
                QuickCodeIsBarcode.IsChecked = true;
                CatalogQuery.Text = linked.Product.Sku;
                CatalogInactive.IsChecked = !linked.Active;
                await RefreshCatalogAsync(catalogService, token);
                if (token == sessionToken) ShowQuickFeedback(InfoBarSeverity.Informational, "Ya existe un producto para esta plantilla. Se muestran sus datos; no se creó otro.");
                return;
            }
            SetQuickMaster(product.Id);
            QuickCode.Text = product.Id.ToUpperInvariant();
            QuickCodeIsBarcode.IsChecked = false;
            QuickName.Text = product.Name;
            QuickDepartment.Text = state.DepartmentFor(product.Id);
            QuickUnit.SelectedIndex = product.Unit switch { "kg" => 1, "l" => 2, "m" => 3, _ => 0 };
            QuickCost.Text = QuickSalePrice.Text = QuickOpening.Text = QuickWholesalePrice.Text = QuickWholesaleQuantity.Text = "";
            ShowQuickFeedback(InfoBarSeverity.Informational, "Plantilla preparada. Confirma el SKU y captura costo, precio y existencia opcional; aún no se ha creado el producto.");
        });
    }
    private async void IndustryBatch_Click(object sender, RoutedEventArgs args)
    {
        if (!catalogCanEdit || catalogBusy) return;
        await RunCatalogAsync(async (catalogService, token) =>
        {
            var service = await OpenIndustryAsync();
            var result = await Task.Run(() => service.ReadAsync(token));
            if (token != sessionToken) return;
            if (result.Status != CatalogStatus.Success || result.Value is not { Products.Count: > 0 } state)
            { ShowQuickFeedback(InfoBarSeverity.Warning, "No hay plantillas disponibles o la sesión expiró."); return; }
            var existing = await Task.Run(() => catalogService.SearchAsync(token, "mx.generic.", true, 500));
            if (token != sessionToken) return;
            if (existing.Status != CatalogStatus.Success || existing.Value is null)
            { ShowQuickFeedback(InfoBarSeverity.Warning, CatalogMessage(existing.Status, "")); return; }
            var imported = existing.Value.Select(x => x.MasterTemplateId ?? x.Product.Sku.ToLowerInvariant()).ToHashSet(StringComparer.Ordinal);
            var available = state.Products.Where(x => !imported.Contains(x.Id)).ToArray();
            if (available.Length == 0)
            { ShowQuickFeedback(InfoBarSeverity.Informational, "No quedan plantillas nuevas en los giros seleccionados."); return; }
            var list = new ListView { SelectionMode = ListViewSelectionMode.Multiple, ItemsSource = available,
                DisplayMemberPath = "Name", MaxHeight = 360 };
            var panel = new StackPanel { Spacing = 8 };
            panel.Children.Add(new TextBlock { Text = $"Marca los productos que comercializas. {state.Products.Count - available.Length} plantillas existentes omitidas. Captura costo, precio y existencia opcional en el CSV. No se sobrescriben productos existentes.", TextWrapping = TextWrapping.Wrap });
            panel.Children.Add(list);
            var dialog = new ContentDialog
            {
                XamlRoot = ShellRoot.XamlRoot, Title = "Preparar altas en lote", Content = panel,
                PrimaryButtonText = "Preparar CSV", CloseButtonText = "Cancelar", IsPrimaryButtonEnabled = false
            };
            list.SelectionChanged += (_, _) => dialog.IsPrimaryButtonEnabled = list.SelectedItems.Count > 0;
            if (await dialog.ShowAsync() != ContentDialogResult.Primary || token != sessionToken) return;
            if (!string.IsNullOrWhiteSpace(CsvInput.Text))
            {
                var confirm = new ContentDialog { XamlRoot = ShellRoot.XamlRoot, Title = "Reemplazar borrador CSV",
                    Content = "El texto actual de importación se reemplazará. No se modificará el inventario.",
                    PrimaryButtonText = "Reemplazar", CloseButtonText = "Cancelar", DefaultButton = ContentDialogButton.Close };
                if (await confirm.ShowAsync() != ContentDialogResult.Primary || token != sessionToken) return;
            }
            CsvInput.Text = IndustryCsvDraft.Create(state, list.SelectedItems.Cast<MasterProductTemplate>().Select(x => x.Id), extended: true);
            CsvFeedback.Text = "Completa costo y precio, existencia y mayoreo opcionales con punto decimal; conserva la plantilla y elige una lista antes de importar. No se han creado productos.";
            ShowQuickFeedback(InfoBarSeverity.Informational, "Borrador preparado en Importación CSV. Completa costos, precios y existencias opcionales.");
        });
    }
}
