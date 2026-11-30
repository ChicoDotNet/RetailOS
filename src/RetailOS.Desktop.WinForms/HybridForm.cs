using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using RetailOS.Application.Hybrid;
using RetailOS.Application.Pricing;
using RetailOS.Desktop.WinForms.Branch;

namespace RetailOS.Desktop.WinForms;

internal sealed class HybridForm : Form, IPriceQuoteView
{
    private readonly TextBox cost = new() { Text = "65.00", AccessibleName = "Costo neto" };
    private readonly TextBox margin = new() { Text = "40", AccessibleName = "Margen bruto" };
    private readonly ComboBox rounding = new() { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Redondeo" };
    private readonly Label result = new() { AutoSize = true, Text = "Ingresa los valores y calcula.", AccessibleName = "Resultado" };
    private readonly Label webStatus = new() { AutoSize = false, Text = "Cargando referencia local…", Dock = DockStyle.Top, Height = 42 };
    private readonly WebView2 web = new() { Dock = DockStyle.Fill, AccessibleName = "Referencia visual RetailOS" };
    private readonly PriceQuotePresenter presenter;
    private readonly Button reload = new() { Text = "Recargar referencia", Dock = DockStyle.Bottom, Height = 44, Enabled = false };
    private readonly PosPanel pos = new();
    private readonly HardwarePanel hardware = new();
    private readonly BranchConnectionPanel branch = new();
    private readonly TabControl tabs = new() { Dock = DockStyle.Fill };

    /// <summary>Initializes the hybrid desktop workspace and its tool tabs.</summary>
    public HybridForm()
    {
        Text = "RetailOS · Herramientas de escritorio · I10";
        MinimumSize = new Size(600, 460);
        Size = new Size(1000, 720);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 11);
        rounding.Items.AddRange(new object[] { "$0.01", "$0.50", "$1.00" });
        rounding.SelectedIndex = 1;
        var calculate = new Button { Text = "&Calcular", AutoSize = true, Height = 44 };
        calculate.Click += (_, _) => CalculateRequested?.Invoke(this, EventArgs.Empty);
        AcceptButton = calculate;
        var pricePage = new TabPage("Precio · WinForms");
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24), AutoScroll = true, ColumnCount = 1, RowCount = 0 };
        void Add(Control control)
        {
            var row = layout.RowCount++;
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            control.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            control.Margin = new Padding(0, 0, 0, 12);
            layout.Controls.Add(control, 0, row);
        }
        Add(new Label { Text = "Simulador nativo de precios", Font = new Font(Font.FontFamily, 18, FontStyle.Bold), AutoSize = true });
        Add(new Label { Text = "Precio antes de impuestos trasladados. No registra ventas.", AutoSize = true });
        Add(new Label { Text = "&Costo neto (MXN)", AutoSize = true }); Add(cost);
        Add(new Label { Text = "&Margen bruto (%)", AutoSize = true }); Add(margin);
        Add(new Label { Text = "&Redondeo ascendente", AutoSize = true }); Add(rounding);
        Add(calculate); Add(result);
        pricePage.Controls.Add(layout);
        var webPage = new TabPage("Referencia visual · WebView2");
        webPage.Controls.Add(web); webPage.Controls.Add(webStatus); webPage.Controls.Add(reload);
        var posPage = new TabPage("Punto de venta · Demo");
        posPage.Controls.Add(pos);
        var hardwarePage = new TabPage("Hardware · Diagnóstico");
        hardwarePage.Controls.Add(hardware);
        var branchPage = new TabPage("Sucursal · Conexión");
        branchPage.Controls.Add(branch);
        tabs.TabPages.Add(pricePage); tabs.TabPages.Add(webPage); tabs.TabPages.Add(posPage); tabs.TabPages.Add(hardwarePage); tabs.TabPages.Add(branchPage);
        tabs.SelectedIndexChanged += (_, _) => AcceptButton = tabs.SelectedIndex == 0 ? calculate : null;
        Controls.Add(tabs);
        presenter = new PriceQuotePresenter(this);
        reload.Click += (_, _) => { if (web.CoreWebView2 is not null) web.CoreWebView2.Navigate(LocalAssetPolicy.StartUri); };
        Shown += async (_, _) => await InitializeWebAsync();
        FormClosing += (_, args) =>
        {
            if (pos.IsBusy || hardware.IsBusy) { hardware.CancelRead(); args.Cancel = true; return; }
            if (pos.HasWork && MessageBox.Show(this, "Los carritos de demostración en memoria se descartarán. ¿Cerrar?",
                "RetailOS", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                args.Cancel = true;
        };
        FormClosed += (_, _) => { pos.EndSession(); presenter.Dispose(); };
    }

    public event EventHandler? CalculateRequested;
    public string CostText => cost.Text;
    public string MarginText => margin.Text;
    public decimal Increment => rounding.SelectedIndex switch { 0 => .01m, 1 => .5m, _ => 1m };
    /// <summary>Displays the result of a price calculation.</summary>
    public void ShowResult(string message, bool success)
        => result.Text = (success ? "Correcto: " : "Revisa: ") + message;

    private async Task InitializeWebAsync()
    {
        try
        {
            var folder = Path.Combine(AppContext.BaseDirectory, "design");
            if (!File.Exists(Path.Combine(folder, "preview", "index.html")))
                throw new FileNotFoundException("Local reference not found.");
            var profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RetailOS", "WebView2");
            var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: profile);
            if (IsDisposed) return;
            await web.EnsureCoreWebView2Async(environment);
            if (IsDisposed || web.CoreWebView2 is not { } core) return;
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.IsWebMessageEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.IsGeneralAutofillEnabled = false;
            core.Settings.IsPasswordAutosaveEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.SetVirtualHostNameToFolderMapping(LocalAssetPolicy.Host, folder, CoreWebView2HostResourceAccessKind.Deny);
            core.NavigationStarting += (_, args) => args.Cancel = !LocalAssetPolicy.IsAllowed(args.Uri);
            core.FrameNavigationStarting += (_, args) => args.Cancel = !LocalAssetPolicy.IsAllowed(args.Uri);
            core.NewWindowRequested += (_, args) => args.Handled = true;
            core.PermissionRequested += (_, args) => args.State = CoreWebView2PermissionState.Deny;
            core.DownloadStarting += (_, args) => args.Cancel = true;
            core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += (_, args) =>
            {
                if (!LocalAssetPolicy.IsAllowed(args.Request.Uri))
                    args.Response = environment.CreateWebResourceResponse(null, 403, "Forbidden", "Content-Type: text/plain");
            };
            core.NavigationCompleted += (_, args) =>
            {
                if (!IsDisposed) webStatus.Text = args.IsSuccess ? "Referencia local · Sin acceso externo" : "No se pudo cargar la referencia. Intenta recargar.";
            };
            core.ProcessFailed += (_, _) =>
            {
                if (!IsDisposed) webStatus.Text = "El visor dejó de responder. Cierra y vuelve a abrir la herramienta.";
            };
            reload.Enabled = true;
            core.Navigate(LocalAssetPolicy.StartUri);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (!IsDisposed) webStatus.Text = "Referencia no disponible. Verifica WebView2 Runtime y los archivos locales; el simulador nativo sigue disponible.";
            System.Diagnostics.Trace.TraceWarning("RetailOS WebView2 initialization failed: {0}", ex.GetType().Name);
        }
    }
}
