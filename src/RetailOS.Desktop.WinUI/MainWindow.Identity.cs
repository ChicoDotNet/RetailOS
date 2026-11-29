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
            identity = await Task.Run(() => new LocalIdentityStore(path));
            await Task.Run(() => identity.InitializeAsync());
            identityLoaded = true;
            RetryIdentityButton.Visibility = Visibility.Collapsed;
            await RefreshIdentityAsync();
            IdentityFeedback.Text = "Configuración local disponible.";
        });
    }

    private async Task RunIdentityAsync(Func<Task> action)
    {
        if (identityBusy) return;
        identityBusy = true;
        SetupPanel.IsHitTestVisible = LoginPanel.IsHitTestVisible = SessionPanel.IsHitTestVisible = false;
        SetIdentityControlsEnabled(false);
        RetryIdentityButton.IsEnabled = false;
        try { await action(); }
        catch (ArgumentException)
        {
            IdentityFeedback.Text = "Revisa los nombres, el usuario y la longitud de la contraseña.";
        }
        catch (Exception ex)
        {
            // Do not write exception messages or form values into diagnostic logs.
            StartupDiagnostics.Write("Identity operation failed: " + ex.GetType().Name);
            IdentityFeedback.Text = "No se pudo confirmar la operación local. Reintenta; si persiste, consulta soporte.";
            if (!identityLoaded)
            {
                RetryIdentityButton.Visibility = Visibility.Visible;
                InstallationStatus.Text = "Almacenamiento local no disponible. Las herramientas de demostración siguen disponibles.";
            }
        }
        finally
        {
            identityBusy = false;
            SetupPanel.IsHitTestVisible = LoginPanel.IsHitTestVisible = SessionPanel.IsHitTestVisible = true;
            SetIdentityControlsEnabled(true);
            RetryIdentityButton.IsEnabled = true;
        }
    }

    private void SetIdentityControlsEnabled(bool enabled)
    {
        static void Visit(DependencyObject node, bool value)
        {
            if (node is Control control) control.IsEnabled = value;
            var count = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(node);
            for (var i = 0; i < count; i++) Visit(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(node, i), value);
        }
        foreach (var panel in new[] { SetupPanel, LoginPanel, SessionPanel }) Visit(panel, enabled);
    }

    private Task RefreshIdentitySafeAsync() => RunIdentityAsync(RefreshIdentityAsync);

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
        if (identity is null || identityBusy) return;
        var password = OwnerPassword.Password;
        var confirm = OwnerConfirm.Password;
        OwnerPassword.Password = OwnerConfirm.Password = "";
        if (!string.Equals(password, confirm, StringComparison.Ordinal))
        { IdentityFeedback.Text = "Las contraseñas no coinciden."; return; }
        var request = new ProvisionRequest(CompanyInput.Text, BranchInput.Text, OwnerInput.Text, password);
        await RunIdentityAsync(async () =>
        {
            var created = await Task.Run(() => identity.ProvisionAsync(request));
            LoginUsername.Text = request.Username.Trim();
            await RefreshIdentityAsync();
            IdentityFeedback.Text = created ? "Sucursal configurada. Inicia sesión con tu contraseña." : "La estación ya está configurada. Inicia sesión.";
        });
    }

    private async void Login_Click(object sender, RoutedEventArgs args)
    {
        if (identity is null || identityBusy) return;
        var username = LoginUsername.Text;
        var password = LoginPassword.Password;
        LoginPassword.Password = "";
        await RunIdentityAsync(async () =>
        {
            var login = await Task.Run(() => identity.LoginAsync(username, password));
            sessionToken = login.Session?.Token;
            await RefreshIdentityAsync();
            IdentityFeedback.Text = login.Status switch
            {
                LoginStatus.Success => "Sesión iniciada.",
                LoginStatus.Locked => "Acceso temporalmente bloqueado. Intenta más tarde.",
                _ => "No se pudo iniciar sesión. Revisa las credenciales."
            };
        });
    }

    private async void Logout_Click(object sender, RoutedEventArgs args)
    {
        if (identity is null || identityBusy) return;
        await RunIdentityAsync(async () =>
        {
            identity.Logout(sessionToken);
            sessionToken = null;
            NewPassword.Password = "";
            await RefreshIdentityAsync();
            IdentityFeedback.Text = "Sesión cerrada.";
        });
    }

    private async void CreateUser_Click(object sender, RoutedEventArgs args)
    {
        if (identity is null || sessionToken is null || identityBusy) return;
        var token = sessionToken;
        var role = (NewRole.SelectedItem as ComboBoxItem)?.Tag as string == "manager" ? LocalRole.Manager : LocalRole.Cashier;
        var request = new CreateUserRequest(NewUsername.Text, NewPassword.Password, role);
        NewPassword.Password = "";
        await RunIdentityAsync(async () =>
        {
            var created = await Task.Run(() => identity.CreateUserAsync(token, request));
            await RefreshIdentityAsync();
            IdentityFeedback.Text = created ? "Usuario creado." : "No se creó el usuario. Revisa permisos o nombre duplicado.";
            if (created) NewUsername.Text = "";
        });
    }

    private async void DisableUser_Click(object sender, RoutedEventArgs args)
    {
        if (identity is null || sessionToken is null || identityBusy) return;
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
            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
            var disabled = await Task.Run(() => identity.DisableUserAsync(token, username));
            await RefreshIdentityAsync();
            IdentityFeedback.Text = disabled ? "Usuario desactivado." : "No se desactivó el usuario. Verifica el nombre y los permisos.";
            if (disabled) DisableUsername.Text = "";
        });
    }
}
