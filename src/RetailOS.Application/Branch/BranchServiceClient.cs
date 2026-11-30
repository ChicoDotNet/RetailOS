using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Application.Pricing;
using RetailOS.Application.Sales;

namespace RetailOS.Application.Branch;

/// <summary>Typed client for the internal branch-service v1 contract. Credentials remain in memory; persistent secret protection belongs to the Windows client.</summary>
public sealed class BranchServiceClient : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly HttpClient http;
    private TerminalCredential? terminal;
    private string? userToken;

    private BranchServiceClient(HttpClient http, Uri endpoint)
    {
        this.http = http;
        this.http.BaseAddress = ValidateEndpoint(endpoint);
        this.http.Timeout = TimeSpan.FromSeconds(15);
    }

    internal BranchServiceClient(HttpMessageHandler handler, Uri endpoint) : this(new HttpClient(handler, disposeHandler: true), endpoint) { }

    /// <summary>Indicates whether a user token is currently held in memory; server-side authorization is still revalidated on each request.</summary>
    public bool HasUserSession => userToken is not null;

    /// <summary>Gets the validated branch-service origin used by this client.</summary>
    public Uri Endpoint => http.BaseAddress!;

    /// <summary>Creates a client with redirects and cookies disabled. HTTP is allowed only for loopback development endpoints.</summary>
    public static BranchServiceClient Create(Uri endpoint) =>
        new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }, endpoint);

    /// <summary>Validates a branch-service origin. Non-loopback endpoints must use HTTPS and no credentials, query, fragment or path.</summary>
    public static Uri ValidateEndpoint(Uri endpoint)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        if (!endpoint.IsAbsoluteUri || endpoint.UserInfo.Length != 0 || endpoint.Query.Length != 0 ||
            endpoint.Fragment.Length != 0 || endpoint.AbsolutePath != "/")
            throw new ArgumentException("Expected a branch service origin URL.", nameof(endpoint));
        var loopback = endpoint.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
            (System.Net.IPAddress.TryParse(endpoint.Host, out var ip) && System.Net.IPAddress.IsLoopback(ip));
        if (loopback)
        {
            if (endpoint.Scheme is not ("http" or "https")) throw new ArgumentException("Loopback requires HTTP or HTTPS.", nameof(endpoint));
        }
        else if (endpoint.Scheme != Uri.UriSchemeHttps)
            throw new ArgumentException("Remote branch service requires HTTPS.", nameof(endpoint));
        return endpoint;
    }

    /// <summary>Sets a previously protected terminal credential in memory without performing network I/O.</summary>
    public void UseTerminal(TerminalCredential credential)
    {
        ArgumentNullException.ThrowIfNull(credential);
        if (credential.TerminalId == Guid.Empty || credential.RegisterId == Guid.Empty || credential.Secret.Length != 64 || credential.Secret.Any(ch => !Uri.IsHexDigit(ch)))
            throw new ArgumentException("Invalid terminal credential.", nameof(credential));
        terminal = credential;
        userToken = null;
    }

    /// <summary>Redeems a one-time pairing code and keeps the returned terminal credential in memory. Invalid or expired codes return null.</summary>
    public async Task<TerminalCredential?> PairAsync(string code, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(code)) throw new ArgumentException("Pairing code is required.", nameof(code));
        using var response = await http.PostAsJsonAsync("api/v1/pair/redeem", new { code = code.Trim() }, Json, ct);
        if (response.StatusCode == HttpStatusCode.Unauthorized) return null;
        await EnsureSuccessAsync(response, ct);
        var value = await response.Content.ReadFromJsonAsync<TerminalCredential>(Json, ct)
            ?? throw new InvalidDataException("Pairing response was empty.");
        UseTerminal(value);
        return value;
    }

    /// <summary>Authenticates user credentials through the currently paired terminal and stores the returned user token in memory.</summary>
    public async Task<BranchRemoteSession?> LoginAsync(string username, string password, CancellationToken ct = default)
    {
        var request = Request(HttpMethod.Post, "api/v1/session/login", includeUser: false);
        request.Content = JsonContent.Create(new { username, password }, options: Json);
        using (request)
        using (var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            if (response.StatusCode == HttpStatusCode.Unauthorized) return null;
            await EnsureSuccessAsync(response, ct);
            var session = await response.Content.ReadFromJsonAsync<BranchRemoteSession>(Json, ct)
                ?? throw new InvalidDataException("Login response was empty.");
            userToken = session.Token;
            return session;
        }
    }

    /// <summary>Checks the current terminal-bound user session without fetching business data.</summary>
    public async Task<bool> CheckSessionAsync(CancellationToken ct = default)
    {
        if (userToken is null || terminal is null) return false;
        using var request = Request(HttpMethod.Get, "api/v1/session/check");
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (response.StatusCode == HttpStatusCode.Unauthorized) { userToken = null; return false; }
        await EnsureSuccessAsync(response, ct);
        return true;
    }

    /// <summary>Revokes the current user session on the branch server and clears the in-memory token; the terminal remains paired.</summary>
    public async Task LogoutAsync(CancellationToken ct = default)
    {
        if (userToken is null) return;
        try
        {
            using var request = Request(HttpMethod.Post, "api/v1/session/logout");
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            await EnsureSuccessAsync(response, ct);
        }
        finally { userToken = null; }
    }

    /// <summary>Clears the in-memory user token when the server is unreachable; use LogoutAsync when a server round-trip is possible.</summary>
    public void ClearUserSession() => userToken = null;

    /// <summary>Searches active catalog products through the authenticated branch server.</summary>
    public async Task<IReadOnlyList<ProductEntry>> SearchAsync(string query, CancellationToken ct = default)
    {
        var rows = await GetAsync<BranchProductDto[]>("api/v1/catalog/search?q=" + Uri.EscapeDataString(query ?? ""), ct);
        return rows.Select(x => x.ToEntry()).ToArray();
    }

    /// <summary>Lists price lists visible to the authenticated branch user.</summary>
    public Task<IReadOnlyList<PriceListInfo>> PriceListsAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<PriceListInfo>>("api/v1/prices/lists", ct);

    /// <summary>Gets the effective price for a product, list and quantity through the branch server.</summary>
    public Task<SalePrice> QuoteAsync(Guid productId, Guid listId, decimal quantity, CancellationToken ct = default) =>
        GetAsync<SalePrice>($"api/v1/prices/quote?productId={productId:D}&listId={listId:D}&quantity={quantity.ToString(System.Globalization.CultureInfo.InvariantCulture)}", ct);

    /// <summary>Gets the current cash shift for the authenticated register.</summary>
    public Task<CashShiftResult> CurrentShiftAsync(CancellationToken ct = default) =>
        GetAsync<CashShiftResult>("api/v1/shifts/current", ct);

    /// <summary>Opens a cash shift on the authenticated register.</summary>
    public Task<CashShiftResult> OpenShiftAsync(Guid id, decimal opening, CancellationToken ct = default) =>
        PostAsync<CashShiftResult>("api/v1/shifts/open", new { id, opening }, ct);

    /// <summary>Records a drawer movement on the authenticated register.</summary>
    public Task<CashShiftResult> MoveCashAsync(DrawerMovementCommand command, CancellationToken ct = default) =>
        PostAsync<CashShiftResult>("api/v1/shifts/move", command, ct);

    /// <summary>Closes the authenticated register's cash shift.</summary>
    public Task<CashShiftResult> CloseShiftAsync(Guid id, decimal counted, CancellationToken ct = default) =>
        PostAsync<CashShiftResult>("api/v1/shifts/close", new { id, counted }, ct);

    /// <summary>Commits a training checkout through the authenticated register scope.</summary>
    public Task<CheckoutResult> CheckoutAsync(CheckoutCommand command, CancellationToken ct = default) =>
        PostAsync<CheckoutResult>("api/v1/checkout", command, ct);

    /// <summary>Reconciles a single sale ID with the authenticated user's register; returns null for an absent sale, and throws if access is denied.</summary>
    public async Task<TrainingReceipt?> FindReceiptAsync(Guid saleId, CancellationToken ct = default)
    {
        if (saleId == Guid.Empty) throw new ArgumentException("A non-empty sale ID is required.", nameof(saleId));
        using var request = Request(HttpMethod.Get, $"api/v1/receipts/{saleId:D}");
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        await EnsureSuccessAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<TrainingReceipt>(Json, ct)
            ?? throw new InvalidDataException("Receipt response was empty.");
    }

    /// <summary>Lists pending training receipts for the authenticated user and register.</summary>
    public Task<IReadOnlyList<TrainingReceipt>> PendingReceiptsAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<TrainingReceipt>>("api/v1/receipts/pending", ct);

    /// <summary>Disposes network resources and clears in-memory credentials.</summary>
    public void Dispose()
    {
        userToken = null;
        terminal = null;
        http.Dispose();
    }

    private HttpRequestMessage Request(HttpMethod method, string relative, bool includeUser = true)
    {
        var credential = terminal ?? throw new InvalidOperationException("Pair or restore a terminal credential first.");
        var request = new HttpRequestMessage(method, relative);
        request.Headers.TryAddWithoutValidation("X-RetailOS-Terminal-Id", credential.TerminalId.ToString("D"));
        request.Headers.TryAddWithoutValidation("X-RetailOS-Terminal-Secret", credential.Secret);
        if (includeUser)
        {
            var token = userToken ?? throw new InvalidOperationException("Login is required.");
            request.Headers.Authorization = new("Bearer", token);
        }
        return request;
    }

    private async Task<T> GetAsync<T>(string relative, CancellationToken ct)
    {
        using var request = Request(HttpMethod.Get, relative);
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        await EnsureSuccessAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<T>(Json, ct)
            ?? throw new InvalidDataException("Branch response was empty.");
    }

    private async Task<T> PostAsync<T>(string relative, object body, CancellationToken ct)
    {
        using var request = Request(HttpMethod.Post, relative);
        request.Content = JsonContent.Create(body, options: Json);
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        await EnsureSuccessAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<T>(Json, ct)
            ?? throw new InvalidDataException("Branch response was empty.");
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode) return;
        if (response.StatusCode == HttpStatusCode.Unauthorized) throw new UnauthorizedAccessException("Branch session or terminal is not authorized.");
        var body = await response.Content.ReadAsStringAsync(ct);
        throw new HttpRequestException($"Branch service returned {(int)response.StatusCode}; response length {body.Length}.",
            null, response.StatusCode);
    }
}

/// <summary>Remote user session metadata returned by the branch server; token remains in memory.</summary>
public sealed record BranchRemoteSession(string Token, string Username, string Role, DateTimeOffset ExpiresAtUtc, string Branch);
