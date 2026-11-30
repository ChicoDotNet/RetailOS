using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using RetailOS.Application.Identity;
using RetailOS.Persistence.Local.Identity;

namespace RetailOS.Desktop.WinUI;

public sealed partial class MainWindow
{
    private async void ShellRoot_Loaded(object sender, RoutedEventArgs args)
    {
        ShellRoot.Loaded -= ShellRoot_Loaded;
        await InitializeIdentityAsync();
    }

    private async void RetryIdentity_Click(object sender, RoutedEventArgs args) => await InitializeIdentityAsync();

    private async Task InitializeIdentityAsync()
    {
        if (identityBusy) return;
        await RunIdentityAsync(async () =>
        {
            var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RetailOS", "Data", "identity.db");
            StartupDiagnostics.Write("Identity initialization: LocalApplicationData/RetailOS/Data/identity.db");
            if (!identityLoaded || identity is null)
            {
                var store = await Task.Run(() => new LocalIdentityStore(path));
                await Task.Run(() => store.InitializeAsync());
                identity = store;
            }
            identityLoaded = true;
            RetryIdentityButton.Visibility = Visibility.Collapsed;
            await RefreshIdentityAsync();
            NotifyIdentity(new(IdentityNoticeKind.Info, "Almacenamiento local disponible", "La conexión SQLite está lista. Configura la sucursal o inicia sesión."));
        }, "initialize");
    }

    private async Task RunIdentityAsync(Func<Task> action, string operation = "identity")
    {
        if (identityBusy) return;
        identityBusy = true;
        var reference = Guid.NewGuid().ToString("N")[..8];
        StartupDiagnostics.Write($"Identity {operation} started [{reference}]");
        try
        {
            SetIdentityControlsEnabled(false);
            IdentityProgress.IsActive = true;
            IdentityProgress.Visibility = Visibility.Visible;
            NotifyIdentity(new(IdentityNoticeKind.Info, "Procesando", "Operación local en curso…"));
            await action();
            StartupDiagnostics.Write($"Identity {operation} returned [{reference}]");
        }
        catch (ArgumentException ex)
        {
            NotifyIdentity(RetailOS.Application.Identity.IdentityFeedback.Validation(ex));
            StartupDiagnostics.Write($"Identity {operation} validation rejected [{reference}]");
        }
        catch (Exception ex)
        {
            // Do not write exception messages or form values into diagnostic logs.
            StartupDiagnostics.Write($"Identity {operation} failed [{reference}] | {ex.GetType().FullName} | 0x{ex.HResult:X8}");
            NotifyIdentity(new(IdentityNoticeKind.Error, "Error de operación local", $"No se pudo confirmar la operación. Consulta el registro de diagnóstico. Referencia: {reference}."));
            RetryIdentityButton.Visibility = Visibility.Visible;
            if (!identityLoaded)
            {
                InstallationStatus.Text = "Almacenamiento local no disponible. Las herramientas de demostración siguen disponibles.";
            }
        }
        finally
        {
            identityBusy = false;
            SetIdentityControlsEnabled(true);
            IdentityProgress.IsActive = false;
            IdentityProgress.Visibility = Visibility.Collapsed;
        }
    }

    private void SetIdentityControlsEnabled(bool enabled)
    {
        // Never mutate template children or internal WinUI controls.
        foreach (var control in new Control[] { CompanyInput, BranchInput, OwnerInput, OwnerPassword, OwnerConfirm,
            ProvisionButton, LoginUsername, LoginPassword, LoginButton, LogoutButton, NewUsername, NewPassword,
            NewRole, CreateUserButton, DisableUsername, DisableUserButton, RetryIdentityButton, RegisterCodeInput, RegisterNameInput, CreateRegisterButton, RegisterOverviewButton, PairRegisterCodeInput, PairTerminalNameInput, CreatePairingButton, RevokeTerminalIdInput, RevokeTerminalButton })
            control.IsEnabled = enabled;
    }

    private void NotifyIdentity(IdentityNotice notice)
    {
        IdentityFeedback.Text = notice.Message;
        IdentityNoticeBar.Title = notice.Title;
        IdentityNoticeBar.Message = notice.Message;
        IdentityNoticeBar.Severity = notice.Kind switch
        {
            IdentityNoticeKind.Success => InfoBarSeverity.Success,
            IdentityNoticeKind.Warning => InfoBarSeverity.Warning,
            IdentityNoticeKind.Error => InfoBarSeverity.Error,
            _ => InfoBarSeverity.Informational
        };
        IdentityNoticeBar.IsClosable = notice.Kind != IdentityNoticeKind.Info;
        IdentityNoticeBar.IsOpen = true;
    }

    private bool RequireIdentity(bool requireSession = false)
    {
        if (identityBusy) return false;
        if (identity is not null && identityLoaded && (!requireSession || sessionToken is not null)) return true;
        NotifyIdentity(new(IdentityNoticeKind.Warning, "Acceso local no disponible",
            requireSession ? "Inicia sesión antes de realizar esta operación." : "Reintenta la conexión local antes de continuar."));
        if (!identityLoaded) RetryIdentityButton.Visibility = Visibility.Visible;
        return false;
    }

    private Task RefreshIdentitySafeAsync() => RunIdentityAsync(async () =>
    {
        await RefreshIdentityAsync();
        NotifyIdentity(new(IdentityNoticeKind.Info, "Estado local actualizado", sessionToken is null ? "No hay sesión activa." : "Sesión local verificada."));
    }, "refresh");

    private async Task RefreshIdentityAsync()
    {
        if (identity is null) return;
        var info = await Task.Run(() => identity.GetInstallationAsync());
        var session = sessionToken is null ? null : await Task.Run(() => identity.AuthorizeAsync(sessionToken, LocalPermission.ReadCatalog));
        if (session is null) sessionToken = null;
        SetupPanel.Visibility = info is null ? Visibility.Visible : Visibility.Collapsed;
        LoginPanel.Visibility = info is not null && session is null ? Visibility.Visible : Visibility.Collapsed;
        SessionPanel.Visibility = session is not null ? Visibility.Visible : Visibility.Collapsed;
        ManagePanel.Visibility = session?.Role == LocalRole.Owner ? Visibility.Visible : Visibility.Collapsed;
        RegisterOverviewPanel.Visibility = session is not null && LocalPermissions.Allows(session.Role, LocalPermission.ViewReports)
            ? Visibility.Visible : Visibility.Collapsed;
        RegisterOverviewText.Text = "";
        RegisterSummary.Text = "";
        if (session?.Role == LocalRole.Owner && identity is ILocalRegisters registers)
        {
            var items = await Task.Run(() => registers.ListRegistersAsync(session.Token));
            RegisterSummary.Text = string.Join("\n", items.Select(x => $"{x.Code} · {x.Name}"));
            if (identity is ILocalTerminalEnrollment terminals)
            {
                var enrolled = await Task.Run(() => terminals.ListTerminalsAsync(session.Token));
                TerminalSummary.Text = enrolled.Count == 0 ? "No hay terminales vinculadas." :
                    string.Join("\n", enrolled.Select(x => $"{x.Id} · caja {items.FirstOrDefault(r => r.Id == x.RegisterId)?.Code ?? x.RegisterId.ToString("N")[..8]} · {x.Name} · {(x.Enabled ? "activa" : "revocada")}"));
            }
        }
        else TerminalSummary.Text = "";
        InstallationStatus.Text = info is null ? "Configura una sucursal ficticia en Configuración. No se registran ventas."
            : $"{info.Company} · {info.Branch} · {(session is null ? "Sin sesión" : "Sesión local activa")} · Sin ventas reales";
        OnCatalogIdentityChanged(session);
        OnInventoryIdentityChanged(session);
        if (session is not null)
        {
            var role = session.Role switch { LocalRole.Owner => "Propietario", LocalRole.Manager => "Encargado", _ => "Cajero" };
            SessionSummary.Text = $"{session.Username} · {role} · Expira {session.ExpiresAt.LocalDateTime:g}";
        }
    }

    private async void Provision_Click(object sender, RoutedEventArgs args)
    {
        if (!RequireIdentity()) return;
        var password = OwnerPassword.Password;
        var confirm = OwnerConfirm.Password;
        if (!string.Equals(password, confirm, StringComparison.Ordinal))
        { NotifyIdentity(new(IdentityNoticeKind.Warning, "Contraseñas distintas", "Las contraseñas no coinciden.")); return; }
        OwnerPassword.Password = OwnerConfirm.Password = "";
        var request = new ProvisionRequest(CompanyInput.Text, BranchInput.Text, OwnerInput.Text, password);
        await RunIdentityAsync(async () =>
        {
            var created = await Task.Run(() => identity!.ProvisionAsync(request));
            LoginUsername.Text = request.Username.Trim();
            await RefreshIdentityAsync();
            var persisted = await Task.Run(() => identity!.GetInstallationAsync());
            NotifyIdentity(RetailOS.Application.Identity.IdentityFeedback.Provision(created, persisted is not null));
            StartupDiagnostics.Write($"Identity provision outcome: created={created}; installationPresent={persisted is not null}");
        }, "provision");
        if (LoginPanel.Visibility == Visibility.Visible) LoginPassword.Focus(FocusState.Programmatic);
    }

    private async void Login_Click(object sender, RoutedEventArgs args)
    {
        if (!RequireIdentity()) return;
        var username = LoginUsername.Text;
        var password = LoginPassword.Password;
        LoginPassword.Password = "";
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
        { NotifyIdentity(new(IdentityNoticeKind.Warning, "Credenciales requeridas", "Escribe usuario y contraseña.")); return; }
        await RunIdentityAsync(async () =>
        {
            var login = await Task.Run(() => identity!.LoginAsync(username, password));
            sessionToken = login.Session?.Token;
            await RefreshIdentityAsync();
            NotifyIdentity(RetailOS.Application.Identity.IdentityFeedback.Login(login.Status, sessionToken is not null));
            StartupDiagnostics.Write($"Identity login outcome: {login.Status}; authorized={sessionToken is not null}");
        }, "login");
        if (sessionToken is null && LoginPanel.Visibility == Visibility.Visible) LoginPassword.Focus(FocusState.Programmatic);
    }

    private async void Logout_Click(object sender, RoutedEventArgs args)
    {
        if (!RequireIdentity(true)) return;
        await RunIdentityAsync(async () =>
        {
            identity!.Logout(sessionToken);
            sessionToken = null;
            NewPassword.Password = "";
            await RefreshIdentityAsync();
            NotifyIdentity(new(IdentityNoticeKind.Success, "Sesión cerrada", "El acceso local ha sido revocado."));
        }, "logout");
    }

    private async void CreateUser_Click(object sender, RoutedEventArgs args)
    {
        if (!RequireIdentity(true)) return;
        var token = sessionToken;
        var role = (NewRole.SelectedItem as ComboBoxItem)?.Tag as string == "manager" ? LocalRole.Manager : LocalRole.Cashier;
        var request = new CreateUserRequest(NewUsername.Text, NewPassword.Password, role);
        NewPassword.Password = "";
        await RunIdentityAsync(async () =>
        {
            var created = await Task.Run(() => identity!.CreateUserAsync(token!, request));
            await RefreshIdentityAsync();
            NotifyIdentity(new(created ? IdentityNoticeKind.Success : IdentityNoticeKind.Warning,
                created ? "Usuario creado" : "Usuario no creado", created ? "El usuario se guardó localmente." : "Revisa permisos o nombre duplicado."));
            if (created) NewUsername.Text = "";
        }, "create-user");
    }

    private async void DisableUser_Click(object sender, RoutedEventArgs args)
    {
        if (!RequireIdentity(true)) return;
        var token = sessionToken;
        var username = DisableUsername.Text;
        await RunIdentityAsync(async () =>
        {
            var dialog = new ContentDialog
            {
                XamlRoot = ShellRoot.XamlRoot,
                Title = "Desactivar acceso",
                Content = $"¿Desactivar el usuario {username}? Se revocará su acceso local.",
                PrimaryButtonText = "Desactivar",
                CloseButtonText = "Cancelar",
                DefaultButton = ContentDialogButton.Close
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            { NotifyIdentity(new(IdentityNoticeKind.Info, "Cancelado", "No se modificó el acceso.")); return; }
            var disabled = await Task.Run(() => identity!.DisableUserAsync(token!, username));
            await RefreshIdentityAsync();
            NotifyIdentity(new(disabled ? IdentityNoticeKind.Success : IdentityNoticeKind.Warning,
                disabled ? "Usuario desactivado" : "Usuario no desactivado", disabled ? "El acceso fue revocado." : "Verifica el nombre y los permisos."));
            if (disabled) DisableUsername.Text = "";
        }, "disable-user");
    }

    private async void CreateRegister_Click(object sender, RoutedEventArgs args)
    {
        if (!RequireIdentity(true) || identity is not ILocalRegisters registers) return;
        var token = sessionToken!;
        var code = RegisterCodeInput.Text;
        var name = RegisterNameInput.Text;
        await RunIdentityAsync(async () =>
        {
            var result = await Task.Run(() => registers.CreateRegisterAsync(token, code, name));
            await RefreshIdentityAsync();
            if (result is not null) RegisterCodeInput.Text = RegisterNameInput.Text = "";
            NotifyIdentity(new(result is null ? IdentityNoticeKind.Warning : IdentityNoticeKind.Success,
                result is null ? "Caja no registrada" : "Caja registrada",
                result is null ? "Revisa permisos o código duplicado." : $"Usa {result.Code} al iniciar sesión en el POS de entrenamiento."));
        }, "create-register");
    }

    private async void RegisterOverview_Click(object sender, RoutedEventArgs args)
    {
        if (!RequireIdentity(true) || identity is not ILocalRegisters registers) return;
        var token = sessionToken!;
        await RunIdentityAsync(async () =>
        {
            var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RetailOS", "Data", "store.db");
            var store = new RetailOS.Persistence.Local.LocalStore(path);
            await Task.Run(() => store.InitializeAsync());
            var service = new RetailOS.Application.Sales.RegisterOverviewService(identity!, new RetailOS.Persistence.Local.Sales.LocalCashShifts(store));
            var items = await Task.Run(() => service.ReadAsync(token));
            if (items is null || token != sessionToken)
            { RegisterOverviewText.Text = ""; NotifyIdentity(new(IdentityNoticeKind.Warning, "Sin autorización", "Inicia sesión con permisos de reportes.")); return; }
            var names = (await Task.Run(() => registers.ListRegistersAsync(token))).ToDictionary(x => x.Id, x => x.Code);
            RegisterOverviewText.Text = items.Count == 0 ? "No hay turnos abiertos." :
                string.Join("\n", items.Select(x => $"{names.GetValueOrDefault(x.RegisterId, "Caja sin etiqueta")} · esperado {x.Shift.Expected:C2}")) +
                $"\nTotal esperado (turnos abiertos): {items.Sum(x => x.Shift.Expected):C2}";
            NotifyIdentity(new(IdentityNoticeKind.Success, "Cajas consultadas", "Consulta de entrenamiento; no modifica saldos."));
        }, "register-overview");
    }

    private async void CreatePairing_Click(object sender, RoutedEventArgs args)
    {
        if (!RequireIdentity(true) || identity is not ILocalTerminalEnrollment terminals) return;
        var token = sessionToken!;
        var register = PairRegisterCodeInput.Text;
        var name = PairTerminalNameInput.Text;
        await RunIdentityAsync(async () =>
        {
            var offer = await Task.Run(() => terminals.CreateTerminalPairingAsync(token, register, name));
            await RefreshIdentityAsync();
            if (offer is null)
            {
                PairingResultText.Text = "";
                NotifyIdentity(new(IdentityNoticeKind.Warning, "Código no generado", "Revisa la caja, el nombre y tus permisos."));
                return;
            }
            PairTerminalNameInput.Text = "";
            PairingResultText.Text = $"Código de un solo uso: {offer.Code}\nVence: {offer.ExpiresAtUtc.LocalDateTime:g}. Entrégalo únicamente a la terminal que vas a vincular.";
            NotifyIdentity(new(IdentityNoticeKind.Success, "Código temporal generado", "El código no contiene la contraseña del usuario y solo puede utilizarse una vez."));
        }, "terminal-pairing");
    }

    private async void RevokeTerminal_Click(object sender, RoutedEventArgs args)
    {
        if (!RequireIdentity(true) || identity is not ILocalTerminalEnrollment terminals ||
            !Guid.TryParse(RevokeTerminalIdInput.Text.Trim(), out var terminalId))
        {
            NotifyIdentity(new(IdentityNoticeKind.Warning, "ID requerido", "Escribe un identificador de terminal válido."));
            return;
        }
        var token = sessionToken!;
        await RunIdentityAsync(async () =>
        {
            var revoked = await Task.Run(() => terminals.RevokeTerminalAsync(token, terminalId));
            await RefreshIdentityAsync();
            if (revoked) RevokeTerminalIdInput.Text = "";
            NotifyIdentity(new(revoked ? IdentityNoticeKind.Success : IdentityNoticeKind.Warning,
                revoked ? "Terminal revocada" : "Terminal no revocada",
                revoked ? "La credencial de esa terminal dejó de ser válida." : "Verifica el ID, el estado y tus permisos."));
        }, "terminal-revoke");
    }
}
