using RetailOS.Application.Branch;

namespace RetailOS.Desktop.WinForms.Branch;

/// <summary>Pairs this Windows user profile with a branch service without exposing SQLite or persisting user passwords.</summary>
internal sealed class BranchConnectionPanel : UserControl
{
    private readonly TextBox endpoint = new() { Width = 280, Text = "http://127.0.0.1:5187", AccessibleName = "Servidor de sucursal" };
    private readonly TextBox pairing = new() { Width = 190, AccessibleName = "Código temporal", MaxLength = 20 };
    private readonly Label status = new() { AutoSize = true, MaximumSize = new Size(760, 0) };
    private readonly Button pair = new() { Text = "Vincular terminal", AutoSize = true };
    private readonly Button forget = new() { Text = "Olvidar vínculo local", AutoSize = true };
    private readonly WindowsBranchCredentialStore store;
    private bool busy;

    /// <summary>Initializes the branch-service pairing panel for the current Windows user.</summary>
    public BranchConnectionPanel()
    {
        Dock = DockStyle.Fill;
        Padding = new Padding(18);
        Font = new Font("Segoe UI", 10);
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RetailOS", "Terminal", "branch-credential.bin");
        store = new(path);
        var flow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
        flow.Controls.AddRange([
            new Label { Text = "Servidor", AutoSize = true, Margin = new Padding(3, 9, 3, 3) }, endpoint,
            new Label { Text = "Código", AutoSize = true, Margin = new Padding(8, 9, 3, 3) }, pairing,
            pair, forget
        ]);
        Controls.Add(status);
        Controls.Add(flow);
        status.Dock = DockStyle.Top;
        status.Padding = new Padding(0, 12, 0, 0);
        pair.Click += async (_, _) => await PairAsync();
        forget.Click += (_, _) => Forget();
        RefreshState();
    }

    private void RefreshState()
    {
        try
        {
            var current = store.Load();
            if (current is null)
            {
                status.Text = "Sin terminal vinculada. Usa un código temporal generado por el propietario en el host de sucursal.";
                forget.Enabled = false;
                return;
            }
            endpoint.Text = current.Endpoint.AbsoluteUri.TrimEnd('/');
            status.Text = $"Terminal vinculada: {current.Credential.TerminalId:D} · caja {current.Credential.RegisterId:D}. El secreto está protegido con DPAPI para este usuario de Windows.";
            forget.Enabled = true;
        }
        catch (InvalidDataException)
        {
            status.Text = "La credencial local no se pudo validar. Revoca la terminal en el host y vuelve a vincularla.";
            forget.Enabled = true;
        }
    }

    private async Task PairAsync()
    {
        if (busy) return;
        if (!Uri.TryCreate(endpoint.Text.Trim(), UriKind.Absolute, out var uri) || string.IsNullOrWhiteSpace(pairing.Text))
        { status.Text = "Escribe una URL válida y el código temporal."; return; }
        busy = true; pair.Enabled = forget.Enabled = false; UseWaitCursor = true;
        try
        {
            using var client = BranchServiceClient.Create(uri);
            var credential = await client.PairAsync(pairing.Text.Trim());
            if (credential is null) { status.Text = "Código inválido, vencido o ya utilizado."; return; }
            store.Save(new(client.Endpoint, credential));
            pairing.Clear();
            RefreshState();
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or ArgumentException or TaskCanceledException)
        {
            System.Diagnostics.Trace.TraceWarning("RetailOS branch pairing failed: {0}", ex.GetType().Name);
            status.Text = "No se pudo vincular. Verifica HTTPS/certificado, URL, código y conectividad.";
        }
        finally { busy = false; UseWaitCursor = false; pair.Enabled = true; forget.Enabled = true; }
    }

    private void Forget()
    {
        if (busy) return;
        if (MessageBox.Show(this, "Esto borra solo la credencial de este perfil. Revoca también la terminal en el host si ya no debe acceder.",
            "RetailOS", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
        store.Clear();
        RefreshState();
    }
}
