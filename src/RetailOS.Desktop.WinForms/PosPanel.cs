using System.Globalization;
using RetailOS.Application.Branch;
using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Application.Pricing;
using RetailOS.Application.Sales;
using RetailOS.Domain.Sales;
using RetailOS.Persistence.Local;
using RetailOS.Persistence.Local.Catalog;
using RetailOS.Persistence.Local.Identity;
using RetailOS.Persistence.Local.Pricing;
using RetailOS.Persistence.Local.Sales;
using RetailOS.Desktop.WinForms.Branch;

namespace RetailOS.Desktop.WinForms;

/// <summary>Native keyboard-friendly training POS. Independently authenticated; no secrets are transferred between processes.</summary>
internal sealed class PosPanel : UserControl
{
    private readonly CultureInfo culture = CultureInfo.GetCultureInfo("es-MX");
    private readonly ComboBox connectionMode = new() { Width = 115, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Modo de conexión" };
    private readonly TextBox registerCode = new() { Width = 105, Text = "CAJA-01", AccessibleName = "Código de caja", MaxLength = 64 };
    private readonly TextBox username = new() { Width = 130, AccessibleName = "Usuario", PlaceholderText = "Usuario", MaxLength = 64 };
    private readonly TextBox password = new() { Width = 180, AccessibleName = "Contraseña", PlaceholderText = "Contraseña", UseSystemPasswordChar = true, MaxLength = 128 };
    private readonly Button login = new() { Text = "Iniciar sesión", AutoSize = true };
    private readonly Button logout = new() { Text = "Cerrar sesión", AutoSize = true, Enabled = false };
    private readonly Label sessionLabel = new() { Text = "Sin sesión", AutoSize = true, Margin = new Padding(10, 9, 3, 3) };
    private readonly ComboBox lists = new() { Width = 180, DropDownStyle = ComboBoxStyle.DropDownList, DisplayMember = "Name", AccessibleName = "Lista de precios" };
    private readonly TextBox search = new() { Width = 220, PlaceholderText = "Escanea o busca un producto", AccessibleName = "SKU, código o nombre", MaxLength = 200 };
    private readonly TextBox quantity = new() { Width = 85, Text = "1", AccessibleName = "Cantidad en unidad de venta" };
    private readonly TextBox discount = new() { Width = 85, Text = "0", AccessibleName = "Descuento neto en pesos" };
    private readonly ListBox matches = new() { Dock = DockStyle.Fill, DisplayMember = "Label", AccessibleName = "Productos encontrados" };
    private readonly DataGridView lines = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false, MultiSelect = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        BackgroundColor = SystemColors.Window, AccessibleName = "Productos en carrito"
    };
    private readonly ComboBox held = new() { Width = 185, DropDownStyle = ComboBoxStyle.DropDownList, DisplayMember = "Label", AccessibleName = "Carritos suspendidos" };
    private readonly Label total = new() { Text = "$0.00", AutoSize = true, Font = new Font("Segoe UI", 25, FontStyle.Bold) };
    private readonly Label approval = new() { Text = "Sin operaciones", AutoSize = true };
    private readonly Label status = new() { AutoSize = true, Text = "Configura primero tu sucursal en WinUI. Usa credenciales y productos de prueba.", MaximumSize = new Size(850, 0) };
    private readonly Panel workspace = new() { Dock = DockStyle.Fill, Enabled = false };
    private readonly System.Windows.Forms.Timer heartbeat = new() { Interval = 30_000 };
    private LocalIdentityStore? identity;
    private CatalogService? catalog;
    private PriceBookService? prices;
    private PosSession? pos;
    private CashShiftService? shifts;
    private CheckoutService? checkout;
    private RefundService? refunds;
    private IPosReadBackend? posBackend;
    private IPosCheckoutBackend? checkoutBackend;
    private ICashShiftClient? shiftClient;
    private BranchServiceClient? branchClient;
    private bool canRefund;
    private WindowsPendingSaleStore? pendingSaleJournal;
    private Uri? pendingSaleEndpoint;
    private Guid pendingSaleTerminalId;
    private string? pendingSaleUsername;
    private string? token;
    private CartSnapshot? snapshot;
    private bool busy;

    private sealed record ProductChoice(string Sku, string Label);
    private sealed record HeldChoice(Guid Id)
    {
        public string Label => $"Carrito {Id.ToString("N")[..8].ToUpperInvariant()}";
    }

    public bool HasWork => snapshot is not null && (snapshot.Lines.Count > 0 || snapshot.Held.Count > 0);
    public bool IsBusy => busy;

    /// <summary>Initializes the local training POS workspace.</summary>
    public PosPanel()
    {
        Dock = DockStyle.Fill;
        Font = new Font("Segoe UI", 10);
        connectionMode.Items.AddRange(["Local", "Sucursal"]);
        connectionMode.SelectedIndex = 0;
        Padding = new Padding(12);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(new Label { AutoSize = true, Font = new Font("Segoe UI", 19, FontStyle.Bold), Text = "Punto de venta · Entrenamiento" }, 0, 0);
        root.Controls.Add(Flow(new Label { Text = "Modo", AutoSize = true }, connectionMode,
            new Label { Text = "Caja", AutoSize = true }, registerCode, username, password, login, logout, sessionLabel), 0, 1);
        root.Controls.Add(workspace, 0, 2);
        root.Controls.Add(status, 0, 3);

        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.Controls.Add(Flow(new Label { Text = "Lista", AutoSize = true, Margin = new Padding(3, 9, 3, 3) }, lists,
            ActionButton("Abrir lista", OpenListAsync), ActionButton("Turno de caja", ShowShiftAsync), search, quantity,
            ActionButton("Buscar", SearchAsync), ActionButton("Agregar", AddInputAsync)), 0, 0);
        var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68));
        split.Controls.Add(matches, 0, 0);
        split.Controls.Add(lines, 1, 0);
        body.Controls.Add(split, 0, 1);

        foreach (var (name, title, weight) in new[] { ("sku", "SKU", 65f), ("name", "Producto", 150f),
            ("qty", "Cantidad", 75f), ("price", "Precio", 75f), ("disc", "Descuento", 75f), ("total", "Importe", 85f) })
            lines.Columns.Add(new DataGridViewTextBoxColumn { Name = name, HeaderText = title, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable });
        body.Controls.Add(Flow(ActionButton("Agregar seleccionado", AddSelectedAsync), ActionButton("Cambiar cantidad", ChangeQuantityAsync),
            discount, ActionButton("Descuento", DiscountAsync), ActionButton("Quitar línea", RemoveAsync),
            ActionButton("Suspender", HoldAsync), held, ActionButton("Reanudar", ResumeAsync)), 0, 2);
        body.Controls.Add(Flow(new Label { Text = "TOTAL NETO · MXN", AutoSize = true, Margin = new Padding(3, 18, 10, 3) },
            total, approval, ActionButton("F12 · Cobro de prueba", CheckoutAsync), ActionButton("Ventas de prueba", ShowReceiptsAsync), new Label { AutoSize = true, Text = "Solo entrenamiento · neto sin impuestos", Margin = new Padding(3, 18, 3, 3) }), 0, 3);
        workspace.Controls.Add(body);
        Controls.Add(root);

        connectionMode.SelectedIndexChanged += (_, _) =>
        {
            if (token is not null) return;
            registerCode.Enabled = connectionMode.SelectedIndex == 0;
            status.Text = connectionMode.SelectedIndex == 0
                ? "Modo local: usa las bases de datos de esta instalación."
                : "Modo Sucursal: usa la terminal vinculada en la pestaña Sucursal · Conexión; no abre SQLite de la sucursal.";
        };
        login.Click += async (_, _) => await LoginAsync();
        logout.Click += async (_, _) =>
        {
            if (busy) return;
            if (HasWork && MessageBox.Show(this, "Se perderán los carritos de demostración en memoria. ¿Cerrar sesión?",
                "RetailOS", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            await LogoutAsync();
            status.Text = "Sesión cerrada.";
        };
        password.KeyDown += async (_, args) =>
        {
            if (args.KeyCode != Keys.Enter) return;
            args.SuppressKeyPress = true;
            await LoginAsync();
        };
        search.KeyDown += async (_, args) =>
        {
            if (args.KeyCode != Keys.Enter) return;
            args.SuppressKeyPress = true;
            await AddInputAsync();
        };
        matches.DoubleClick += async (_, _) => await AddSelectedAsync();
        heartbeat.Tick += async (_, _) =>
        {
            if (busy || pos is null || snapshot is null) return;
            // Do not disable controls or steal scanner focus during the heartbeat.
            busy = true;
            try { Apply(await Task.Run(() => pos.ReadAsync()), "", false); }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceWarning("RetailOS POS heartbeat failed: {0}", ex.GetType().Name);
                EndSession();
                if (!IsDisposed) status.Text = "No se pudo verificar la sesión. Inicia sesión nuevamente.";
            }
            finally
            {
                busy = false;
                if (!IsDisposed)
                {
                    login.Enabled = token is null;
                    connectionMode.Enabled = token is null;
                    registerCode.Enabled = token is null && connectionMode.SelectedIndex == 0;
                }
            }
        };
        heartbeat.Start();
        Disposed += (_, _) =>
        {
            heartbeat.Dispose();
            identity?.Logout(token);
            branchClient?.ClearUserSession();
            branchClient?.Dispose();
        };
    }

    private static FlowLayoutPanel Flow(params Control[] controls)
    {
        var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true, Margin = new Padding(0, 4, 0, 4) };
        panel.Controls.AddRange(controls);
        return panel;
    }

    private static Button ActionButton(string text, Func<Task> action)
    {
        var button = new Button { Text = text, AutoSize = true };
        button.Click += async (_, _) => await action();
        return button;
    }

    private async Task RunAsync(Func<Task> action)
    {
        if (busy || IsDisposed) return;
        busy = true; UseWaitCursor = true;
        login.Enabled = logout.Enabled = workspace.Enabled = false;
        try { await action(); }
        catch (Exception ex)
        {
            if (!IsDisposed) status.Text = "No se pudo confirmar la operación. Revisa la conexión o configuración y reintenta.";
            System.Diagnostics.Trace.TraceWarning("RetailOS POS operation failed: {0}", ex.GetType().Name);
        }
        finally
        {
            busy = false;
            if (!IsDisposed)
            {
                UseWaitCursor = false;
                login.Enabled = token is null;
                connectionMode.Enabled = token is null;
                registerCode.Enabled = token is null && connectionMode.SelectedIndex == 0;
                logout.Enabled = token is not null;
                workspace.Enabled = token is not null;
            }
        }
    }

    private Task LoginAsync()
    {
        if (busy || token is not null) return Task.CompletedTask;
        var user = username.Text;
        var code = registerCode.Text.Trim();
        var secret = password.Text;
        var remote = connectionMode.SelectedIndex == 1;
        password.Clear();
        return RunAsync(async () =>
        {
            if (remote)
            {
                await LoginRemoteAsync(user, secret);
                return;
            }

            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RetailOS", "Data");
            identity = await Task.Run(() => new LocalIdentityStore(Path.Combine(folder, "identity.db")));
            await Task.Run(() => identity.InitializeAsync());
            var result = await Task.Run(() => identity.LoginAtRegisterAsync(user, secret, code));
            if (result.Session is not { } session)
            {
                status.Text = result.Status == LoginStatus.NotProvisioned ? "Configura una sucursal en WinUI antes de iniciar sesión."
                    : result.Status == LoginStatus.Locked ? "Acceso temporalmente bloqueado." : "Credenciales no válidas.";
                return;
            }
            var store = new LocalStore(Path.Combine(folder, "store.db"));
            try
            {
                await Task.Run(() => store.InitializeAsync());
                catalog = new CatalogService(identity, new LocalCatalogRepository(store));
                prices = new PriceBookService(identity, new LocalPriceBook(store));
                shifts = new CashShiftService(identity, new LocalCashShifts(store));
                checkout = new CheckoutService(identity, new LocalCheckout(store));
                refunds = new RefundService(identity, new LocalRefunds(store));
                posBackend = new LocalPosReadBackend(identity, catalog, prices, session.Token);
                checkoutBackend = new LocalPosCheckoutBackend(checkout, session.Token);
                shiftClient = new LocalCashShiftClient(shifts, session.Token);
                pos = new PosSession(posBackend);
                canRefund = LocalPermissions.Allows(session.Role, LocalPermission.ApproveReturn);
                var available = await posBackend.ListsAsync();
                if (available.Status != PriceBookStatus.Success)
                {
                    identity.Logout(session.Token);
                    EndSession();
                    status.Text = "No se pudieron consultar listas. Inicia sesión nuevamente.";
                    return;
                }
                token = session.Token;
                lists.DataSource = available.Value?.ToArray();
                sessionLabel.Text = $"{session.Username} · {session.Installation.Branch} · {code.ToUpperInvariant()} · Local";
                if (lists.SelectedItem is PriceListInfo list)
                    Apply(await pos.OpenAsync(list.Id), "Caja local de entrenamiento lista.");
                else status.Text = "Crea una lista de precios desde el catálogo WinUI.";
            }
            catch
            {
                identity.Logout(session.Token);
                EndSession();
                throw;
            }
        });
    }

    private async Task LoginRemoteAsync(string user, string passwordValue)
    {
        var credentialPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RetailOS", "Terminal", "branch-credential.bin");
        BranchStoredCredential? stored;
        try { stored = new WindowsBranchCredentialStore(credentialPath).Load(); }
        catch (InvalidDataException)
        {
            status.Text = "El vínculo de terminal está dañado o pertenece a otro usuario de Windows. Revócalo en el host y vuelve a vincular.";
            return;
        }
        if (stored is null)
        {
            status.Text = "Vincula esta terminal primero en Sucursal · Conexión.";
            return;
        }

        var client = BranchServiceClient.Create(stored.Endpoint);
        client.UseTerminal(stored.Credential);
        try
        {
            var session = await client.LoginAsync(user, passwordValue);
            if (session is null)
            {
                client.Dispose();
                status.Text = "Credenciales no válidas, terminal revocada o sesión no disponible.";
                return;
            }
            var backend = new BranchPosBackend(client);
            var available = await backend.ListsAsync();
            if (available.Status != PriceBookStatus.Success)
            {
                await client.LogoutAsync();
                client.Dispose();
                status.Text = "No se pudieron consultar listas del servidor de sucursal.";
                return;
            }
            var journalPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "RetailOS", "Terminal", "Pending");
            var journal = new WindowsPendingSaleStore(journalPath);
            var unresolved = journal.List(stored.Endpoint, stored.Credential.TerminalId, session.Username);
            branchClient = client;
            pendingSaleJournal = journal;
            pendingSaleEndpoint = stored.Endpoint;
            pendingSaleTerminalId = stored.Credential.TerminalId;
            pendingSaleUsername = session.Username;
            posBackend = backend;
            checkoutBackend = new JournaledBranchCheckoutBackend(backend, journal, stored.Endpoint,
                stored.Credential.TerminalId, stored.Credential.RegisterId, session.Username);
            shiftClient = new RemoteCashShiftClient(client);
            pos = new PosSession(backend);
            token = session.Token;
            canRefund = false;
            lists.DataSource = available.Value?.ToArray();
            var remoteRegister = stored.Credential.RegisterId.ToString("N")[..8].ToUpperInvariant();
            sessionLabel.Text = $"{session.Username} · {session.Branch} · Caja {remoteRegister} · Sucursal";
            if (lists.SelectedItem is PriceListInfo list)
                Apply(await pos.OpenAsync(list.Id), "Caja remota de entrenamiento lista.");
            else status.Text = "No hay listas de precios disponibles en la sucursal.";
            if (unresolved.Count > 0)
                status.Text = $"Atención: {unresolved.Count} folio(s) de cobro pendiente(s) de conciliación. Ve a Ventas de prueba antes de iniciar otra venta.";
        }
        catch
        {
            client.ClearUserSession();
            client.Dispose();
            throw;
        }
    }

    private async Task LogoutAsync()
    {
        if (branchClient is not null)
        {
            try { await branchClient.LogoutAsync(); }
            catch (Exception ex) when (ex is HttpRequestException or UnauthorizedAccessException or TaskCanceledException)
            {
                System.Diagnostics.Trace.TraceWarning("RetailOS remote logout could not be confirmed: {0}", ex.GetType().Name);
                branchClient.ClearUserSession();
            }
        }
        EndSession();
    }

    /// <summary>Revokes local state and clears the current POS workspace; remote logout should be attempted with LogoutAsync first.</summary>
    public void EndSession()
    {
        identity?.Logout(token);
        branchClient?.ClearUserSession();
        branchClient?.Dispose();
        branchClient = null;
        pendingSaleJournal = null; pendingSaleEndpoint = null; pendingSaleTerminalId = Guid.Empty; pendingSaleUsername = null;
        token = null; pos = null; posBackend = null; checkoutBackend = null; shiftClient = null;
        identity = null; shifts = null; checkout = null; refunds = null; canRefund = false; snapshot = null; prices = null; catalog = null;
        if (IsDisposed) return;
        lines.Rows.Clear(); matches.DataSource = null; lists.DataSource = null; held.DataSource = null;
        total.Text = "$0.00"; approval.Text = "Sin sesión"; sessionLabel.Text = "Sin sesión";
        search.Clear(); quantity.Text = "1"; discount.Text = "0"; password.Clear();
        workspace.Enabled = false; login.Enabled = !busy; logout.Enabled = false; connectionMode.Enabled = !busy;
        registerCode.Enabled = !busy && connectionMode.SelectedIndex == 0;
    }

    private Task CheckoutAsync()
    {
        if (busy || pos is null || checkoutBackend is null || snapshot is not { Lines.Count: > 0 } cart)
        { status.Text = "Agrega productos antes de registrar una venta de prueba."; return Task.CompletedTask; }
        if (cart.RequiresApproval)
        { status.Text = "El carrito requiere autorización. Retira el descuento o corrige el precio antes del cobro."; return Task.CompletedTask; }
        using var dialog = new Form { Text = "Cobro de entrenamiento · MXN", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(440, 225), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false };
        var cash = new TextBox { Text = cart.Total.ToString("0.00", culture), Width = 140, AccessibleName = "Efectivo recibido MXN" };
        var ok = new Button { Text = "Registrar venta de prueba", AutoSize = true };
        var cancel = new Button { Text = "Cancelar", AutoSize = true, DialogResult = DialogResult.Cancel };
        var notice = new Label { AutoSize = true, MaximumSize = new Size(400, 0), Text = "Solo prueba con datos sintéticos. Modifica existencias y caja de la sucursal seleccionada. No genera CFDI ni incluye impuestos." };
        var feedback = new Label { AutoSize = true, MaximumSize = new Size(400, 0) };
        var layout = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(12) };
        layout.Controls.AddRange([notice, new Label { Text = $"Total neto: {cart.Total.ToString("C2", culture)}", AutoSize = true },
            new Label { Text = "Efectivo recibido", AutoSize = true }, cash, Flow(ok, cancel), feedback]);
        dialog.Controls.Add(layout); dialog.CancelButton = cancel; dialog.AcceptButton = ok;
        decimal received = 0;
        ok.Click += (_, _) =>
        {
            if (!TryNumber(cash, out received) || received < cart.Total || decimal.Round(received, 2) != received)
            { feedback.Text = "El efectivo debe cubrir el total exacto en centavos."; return; }
            dialog.DialogResult = DialogResult.OK;
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return Task.CompletedTask;
        var session = pos;
        var service = checkoutBackend;
        return RunAsync(async () =>
        {
            PosCheckoutResult result;
            try { result = await session.CheckoutCashAsync(service, received); }
            catch (Exception ex) when (branchClient is not null &&
                (ex is HttpRequestException or TaskCanceledException or IOException))
            {
                var pending = session.PendingSaleId;
                status.Text = pending is Guid saleId
                    ? $"Resultado del cobro no confirmado. Folio completo: {saleId:D}. Consulta ese folio en Ventas de prueba. No crees otra venta."
                    : "Servicio de sucursal inaccesible. No se conoce ningún folio enviado; verifica conexión antes de continuar.";
                return;
            }
            Apply(result.Workspace, "");
            status.Text = result.Checkout.Status switch
            {
                CheckoutStatus.Success or CheckoutStatus.AlreadyRecorded when result.Checkout.Receipt is { } receipt =>
                    $"Venta de prueba {receipt.SaleId.ToString("N")[..8]} confirmada. Cambio: {receipt.Change.ToString("C2", culture)}.",
                CheckoutStatus.NoOpenShift => "Abre tu turno de caja antes de cobrar.",
                CheckoutStatus.PriceChanged => "Precio o producto cambió. Vuelve a capturar la línea.",
                CheckoutStatus.InsufficientStock => "Existencias insuficientes; no se registró la venta.",
                CheckoutStatus.ApprovalRequired => "Autorización pendiente; no se registró la venta.",
                CheckoutStatus.Conflict => "Resultado no confirmado. Revisa Ventas de prueba; repite solo con el mismo efectivo.",
                CheckoutStatus.Denied => "Sesión o turno no autorizado.",
                _ => "Datos de cobro inválidos; no se registró la venta."
            };
        });
    }

    private Task ShowReceiptsAsync()
    {
        if (token is null) return Task.CompletedTask;
        return RunAsync(async () =>
        {
            using var dialog = branchClient is not null
                ? pendingSaleJournal is { } journal && pendingSaleEndpoint is { } endpoint && pendingSaleUsername is { } user
                    ? new ReceiptHistoryDialog(branchClient, journal, endpoint, pendingSaleTerminalId, user)
                    : new ReceiptHistoryDialog(branchClient)
                : checkout is not null ? new ReceiptHistoryDialog(checkout, canRefund ? refunds : null, token) : null;
            if (dialog is null) { status.Text = "Historial no disponible."; return; }
            dialog.ShowDialog(this);
            status.Text = branchClient is null
                ? "Historial de ventas y devoluciones de entrenamiento consultado."
                : "Historial remoto de ventas consultado. Devoluciones remotas todavía no están habilitadas.";
            await Task.CompletedTask;
        });
    }

    private Task ShowShiftAsync()
    {
        if (busy || shiftClient is null || token is null) return Task.CompletedTask;
        var service = shiftClient;
        return RunAsync(() =>
        {
            using var dialog = new CashShiftDialog(service);
            dialog.ShowDialog(this);
            status.Text = branchClient is null ? "Turno de caja local de entrenamiento." : "Turno remoto de caja de entrenamiento.";
            return Task.CompletedTask;
        });
    }

    private Task OpenListAsync()
    {
        if (pos is null || lists.SelectedItem is not PriceListInfo list) { status.Text = "Selecciona una lista."; return Task.CompletedTask; }
        return RunAsync(async () => Apply(await Task.Run(() => pos.OpenAsync(list.Id)), "Lista abierta."));
    }

    private bool TryNumber(TextBox input, out decimal value) => decimal.TryParse(input.Text,
        NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, culture, out value);

    private Task SearchAsync()
    {
        if (posBackend is null || token is null) return Task.CompletedTask;
        var query = search.Text;
        return RunAsync(async () => await SearchCoreAsync(query));
    }

    private async Task SearchCoreAsync(string query)
    {
        if (posBackend is null || token is null) return;
        var found = await posBackend.SearchAsync(query, 100);
        if (found.Status == CatalogStatus.Denied) { EndSession(); status.Text = "Sesión no disponible."; return; }
        matches.DataSource = found.Value?.Select(p => new ProductChoice(p.Product.Sku,
            $"{p.Product.Sku} · {p.Product.Name} · {p.Product.SaleUnit.Symbol}")).ToArray();
        status.Text = $"{found.Value?.Count ?? 0} resultados. Selecciona un producto para agregarlo.";
    }

    private async Task AddInputAsync()
    {
        if (pos is null || !TryNumber(quantity, out var qty) || qty <= 0)
        { status.Text = "Ingresa una cantidad positiva."; return; }
        var code = search.Text.Trim();
        var added = false;
        await RunAsync(async () =>
        {
            var result = await Task.Run(() => pos.AddCodeAsync(code, qty));
            Apply(result, "Producto agregado.");
            if (result.Status == PosStatus.Success) { search.Clear(); quantity.Text = "1"; added = true; }
            else if ((result.Status is PosStatus.NotFound or PosStatus.Invalid) && !string.IsNullOrWhiteSpace(code)) await SearchCoreAsync(code);
        });
        if (added && !IsDisposed && token is not null) search.Focus();
    }

    private Task AddSelectedAsync()
    {
        if (matches.SelectedItem is not ProductChoice item || pos is null || !TryNumber(quantity, out var qty) || qty <= 0)
        { status.Text = "Selecciona un producto e ingresa una cantidad positiva."; return Task.CompletedTask; }
        return RunAsync(async () => Apply(await Task.Run(() => pos.AddCodeAsync(item.Sku, qty)), "Producto agregado."));
    }

    private CartLine? SelectedLine => lines.SelectedRows.Count == 0 ? null : lines.SelectedRows[0].Tag as CartLine;

    private Task ChangeQuantityAsync()
    {
        if (pos is null || SelectedLine is not { } line || !TryNumber(quantity, out var qty) || qty <= 0)
        { status.Text = "Selecciona una línea e ingresa la cantidad total deseada."; return Task.CompletedTask; }
        return RunAsync(async () => Apply(await Task.Run(() => pos.SetQuantityAsync(line.Id, qty)), "Cantidad y precio actualizados."));
    }

    private Task DiscountAsync()
    {
        if (pos is null || SelectedLine is not { } line || !TryNumber(discount, out var value))
        { status.Text = "Selecciona una línea e ingresa un descuento en pesos."; return Task.CompletedTask; }
        return RunAsync(async () => Apply(await Task.Run(() => pos.DiscountAsync(line.Id, value)), "Descuento registrado como solicitud de autorización."));
    }

    private Task RemoveAsync()
    {
        if (pos is null || SelectedLine is not { } line) { status.Text = "Selecciona una línea."; return Task.CompletedTask; }
        return RunAsync(async () => Apply(await Task.Run(() => pos.RemoveAsync(line.Id)), "Línea retirada."));
    }

    private Task HoldAsync() => pos is null ? Task.CompletedTask : RunAsync(async () =>
        Apply(await Task.Run(() => pos.HoldAsync()), "Carrito suspendido en memoria."));

    private Task ResumeAsync()
    {
        if (pos is null || held.SelectedItem is not HeldChoice item) { status.Text = "Selecciona un carrito suspendido."; return Task.CompletedTask; }
        return RunAsync(async () => Apply(await Task.Run(() => pos.ResumeAsync(item.Id)), "Carrito recuperado."));
    }

    private void Apply(PosResult result, string success, bool refresh = true)
    {
        if (IsDisposed) return;
        if (result.Status == PosStatus.Denied) { EndSession(); status.Text = "Sesión expirada o revocada."; return; }
        snapshot = result.Cart;
        if (result.Status != PosStatus.Success || !string.IsNullOrEmpty(success))
            status.Text = result.Status switch
            {
                PosStatus.Success => success,
                PosStatus.Invalid => "Revisa la cantidad, el código, el descuento o el carrito.",
                PosStatus.NotFound => "No se encontró el código exacto o carrito.",
                PosStatus.StaleProduct => "Producto o precio desactualizado. Retira la línea y consulta al encargado.",
                PosStatus.PriceUnavailable => "No existe precio vigente inequívoco para este producto.",
                PosStatus.BusyCart => "Hay productos o carritos en espera; no se puede cambiar la lista ni descartar el carrito.",
                _ => "Operación no disponible."
            };
        if (!refresh) return;
        var selected = SelectedLine?.Id;
        var heldId = (held.SelectedItem as HeldChoice)?.Id;
        lines.Rows.Clear();
        if (snapshot is { } cart)
        {
            foreach (var line in cart.Lines)
            {
                var i = lines.Rows.Add(line.Quote.Sku, line.Quote.Name, $"{line.Quote.Quantity:G29} {line.Quote.Unit}",
                    line.Quote.UnitPrice.ToString("C2", culture), line.Discount.ToString("C2", culture), line.Net.ToString("C2", culture));
                lines.Rows[i].Tag = line;
                if (line.Id == selected) lines.Rows[i].Selected = true;
            }
            held.DataSource = cart.Held.Select(x => new HeldChoice(x)).ToArray();
            if (heldId is not null)
                held.SelectedItem = (held.DataSource as HeldChoice[])?.FirstOrDefault(x => x.Id == heldId);
            total.Text = cart.Total.ToString("C2", culture);
            approval.Text = cart.RequiresApproval ? "Requiere autorización" : "Sin autorización pendiente";
            if (lists.Items.Cast<PriceListInfo>().FirstOrDefault(x => x.Id == cart.ListId) is { } list)
                lists.SelectedItem = list;
        }
        else { total.Text = "$0.00"; approval.Text = "Sin carrito"; held.DataSource = null; }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (busy || token is null) return base.ProcessCmdKey(ref msg, keyData);
        switch (keyData)
        {
            case Keys.F2: search.Focus(); search.SelectAll(); return true;
            case Keys.F4: discount.Focus(); discount.SelectAll(); return true;
            case Keys.F6: _ = HoldAsync(); return true;
            case Keys.F8: held.Focus(); held.DroppedDown = held.Items.Count > 0; return true;
            case Keys.F12: _ = CheckoutAsync(); return true;
            default: return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
