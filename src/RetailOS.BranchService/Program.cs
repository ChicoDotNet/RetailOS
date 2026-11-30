using System.Threading.RateLimiting;
using RetailOS.Application.Branch;
using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Application.Pricing;
using RetailOS.Application.Sales;
using RetailOS.BranchService;
using RetailOS.Persistence.Local;
using RetailOS.Persistence.Local.Catalog;
using RetailOS.Persistence.Local.Identity;
using RetailOS.Persistence.Local.Pricing;
using RetailOS.Persistence.Local.Sales;

var bind = Environment.GetEnvironmentVariable("RETAILOS_BRANCH_BIND") ?? "http://127.0.0.1:5187";
var allowLan = string.Equals(Environment.GetEnvironmentVariable("RETAILOS_BRANCH_ALLOW_LAN"), "true", StringComparison.OrdinalIgnoreCase);
var origin = BranchServiceNetworkPolicy.Validate(bind, allowLan);
var dataRoot = Environment.GetEnvironmentVariable("RETAILOS_DATA_ROOT");
if (string.IsNullOrWhiteSpace(dataRoot))
    dataRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RetailOS", "Data");
dataRoot = Path.GetFullPath(dataRoot);
Directory.CreateDirectory(dataRoot);

var identity = new LocalIdentityStore(Path.Combine(dataRoot, "identity.db"));
await identity.InitializeAsync();
var store = new LocalStore(Path.Combine(dataRoot, "store.db"));
await store.InitializeAsync();

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls(origin.AbsoluteUri.TrimEnd('/'));
builder.WebHost.ConfigureKestrel(o =>
{
    o.AddServerHeader = false;
    o.Limits.MaxRequestBodySize = 128 * 1024;
    o.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddSingleton(identity);
builder.Services.AddSingleton<ILocalIdentity>(identity);
builder.Services.AddSingleton<ILocalRegisters>(identity);
builder.Services.AddSingleton<ILocalTerminalEnrollment>(identity);
builder.Services.AddSingleton(new BranchAccessService(identity, identity, identity));
builder.Services.AddSingleton(new CatalogService(identity, new LocalCatalogRepository(store)));
builder.Services.AddSingleton(new PriceBookService(identity, new LocalPriceBook(store)));
builder.Services.AddSingleton(new CashShiftService(identity, new LocalCashShifts(store)));
builder.Services.AddSingleton(new CheckoutService(identity, new LocalCheckout(store)));

var pairingLimiter = new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions
{
    Window = TimeSpan.FromMinutes(1), PermitLimit = 10, QueueLimit = 0, AutoReplenishment = true
});
var loginLimiter = new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions
{
    Window = TimeSpan.FromMinutes(1), PermitLimit = 30, QueueLimit = 0, AutoReplenishment = true
});
var app = builder.Build();
app.Lifetime.ApplicationStopping.Register(() => { pairingLimiter.Dispose(); loginLimiter.Dispose(); });
app.MapGet("/health", () => Results.Ok(new { status = "ok", schema = 1 }));

app.MapPost("/api/v1/pair/redeem", async (PairingRequest request, ILocalTerminalEnrollment terminals, CancellationToken ct) =>
{
    using var lease = await pairingLimiter.AcquireAsync(1, ct);
    if (!lease.IsAcquired) return Results.StatusCode(StatusCodes.Status429TooManyRequests);
    var credential = await terminals.RedeemTerminalPairingAsync(request.Code, ct);
    return credential is null ? Results.Unauthorized() : Results.Ok(credential);
});

app.MapPost("/api/v1/session/login", async (HttpRequest request, LoginRequest body, BranchAccessService access, CancellationToken ct) =>
{
    using var lease = await loginLimiter.AcquireAsync(1, ct);
    if (!lease.IsAcquired) return Results.StatusCode(StatusCodes.Status429TooManyRequests);
    if (!TerminalHeaders(request, out var terminalId, out var terminalSecret)) return Results.Unauthorized();
    var login = await access.LoginAsync(terminalId, terminalSecret, body.Username, body.Password, ct);
    return login.Status == LoginStatus.Success && login.Session is { } session
        ? Results.Ok(new SessionResponse(session.Token, session.Username, session.Role.ToString(), session.ExpiresAt, session.Installation.Branch))
        : Results.Unauthorized();
});

app.MapGet("/api/v1/session/check", async (HttpRequest request, BranchAccessService access, CancellationToken ct) =>
{
    var auth = await Authorized(request, access, LocalPermission.ReadCatalog, ct);
    return auth is null ? Results.Unauthorized() : Results.NoContent();
});

app.MapPost("/api/v1/session/logout", async (HttpRequest request, BranchAccessService access, ILocalIdentity identity, CancellationToken ct) =>
{
    var auth = await Authorized(request, access, LocalPermission.ReadCatalog, ct);
    if (auth is null) return Results.Unauthorized();
    identity.Logout(auth.Token);
    return Results.NoContent();
});

app.MapGet("/api/v1/catalog/search", async (HttpRequest request, string? q, CatalogService catalog, BranchAccessService access, CancellationToken ct) =>
{
    var auth = await Authorized(request, access, LocalPermission.ReadCatalog, ct);
    if (auth is null) return Results.Unauthorized();
    var result = await catalog.SearchAsync(auth.Token, q ?? "", false, 100, ct);
    return result.Status == CatalogStatus.Success
        ? Results.Ok(result.Value?.Select(BranchProductDto.FromEntry).ToArray())
        : Results.BadRequest(new { status = result.Status.ToString() });
});

app.MapGet("/api/v1/prices/lists", async (HttpRequest request, PriceBookService prices, BranchAccessService access, CancellationToken ct) =>
{
    var auth = await Authorized(request, access, LocalPermission.ReadCatalog, ct);
    if (auth is null) return Results.Unauthorized();
    var result = await prices.ListsAsync(auth.Token, ct);
    return result.Status == PriceBookStatus.Success ? Results.Ok(result.Value) : Results.BadRequest(new { status = result.Status.ToString() });
});

app.MapGet("/api/v1/prices/quote", async (HttpRequest request, Guid productId, Guid listId, decimal quantity,
    PriceBookService prices, BranchAccessService access, CancellationToken ct) =>
{
    var auth = await Authorized(request, access, LocalPermission.ReadCatalog, ct);
    if (auth is null) return Results.Unauthorized();
    var result = await prices.QuoteAsync(auth.Token, productId, listId, quantity, ct);
    return result.Status == PriceBookStatus.Success ? Results.Ok(result.Value) : Results.BadRequest(new { status = result.Status.ToString() });
});

app.MapGet("/api/v1/shifts/current", async (HttpRequest request, CashShiftService shifts, BranchAccessService access, CancellationToken ct) =>
{
    var auth = await Authorized(request, access, LocalPermission.OpenRegister, ct);
    if (auth is null) return Results.Unauthorized();
    var result = await shifts.CurrentAsync(auth.Token, ct);
    return Results.Ok(result);
});

app.MapPost("/api/v1/shifts/open", async (HttpRequest request, ShiftOpen body, CashShiftService shifts, BranchAccessService access, CancellationToken ct) =>
{
    var auth = await Authorized(request, access, LocalPermission.OpenRegister, ct);
    if (auth is null) return Results.Unauthorized();
    return Results.Ok(await shifts.OpenAsync(auth.Token, body.Id, body.Opening, ct));
});

app.MapPost("/api/v1/shifts/move", async (HttpRequest request, DrawerMovementCommand body, CashShiftService shifts, BranchAccessService access, CancellationToken ct) =>
{
    var auth = await Authorized(request, access, LocalPermission.OpenRegister, ct);
    if (auth is null) return Results.Unauthorized();
    return Results.Ok(await shifts.MoveAsync(auth.Token, body, ct));
});

app.MapPost("/api/v1/shifts/close", async (HttpRequest request, ShiftClose body, CashShiftService shifts, BranchAccessService access, CancellationToken ct) =>
{
    var auth = await Authorized(request, access, LocalPermission.OpenRegister, ct);
    if (auth is null) return Results.Unauthorized();
    return Results.Ok(await shifts.CloseAsync(auth.Token, body.Id, body.Counted, ct));
});

app.MapPost("/api/v1/checkout", async (HttpRequest request, CheckoutCommand body, CheckoutService checkout, BranchAccessService access, CancellationToken ct) =>
{
    var auth = await Authorized(request, access, LocalPermission.Checkout, ct);
    if (auth is null) return Results.Unauthorized();
    var result = await checkout.CommitAsync(auth.Token, body, ct);
    return Results.Ok(result);
});

app.MapGet("/api/v1/receipts/{saleId:guid}", async (HttpRequest request, Guid saleId, CheckoutService checkout,
    BranchAccessService access, CancellationToken ct) =>
{
    var auth = await Authorized(request, access, LocalPermission.Checkout, ct);
    if (auth is null) return Results.Unauthorized();
    var receipt = await checkout.FindReceiptAsync(auth.Token, saleId, ct);
    return receipt is null ? Results.NotFound() : Results.Ok(receipt);
});

app.MapGet("/api/v1/receipts/pending", async (HttpRequest request, CheckoutService checkout, BranchAccessService access, CancellationToken ct) =>
{
    var auth = await Authorized(request, access, LocalPermission.Checkout, ct);
    return auth is null ? Results.Unauthorized() : Results.Ok(await checkout.PendingAsync(auth.Token, ct));
});

await app.RunAsync();

static bool TerminalHeaders(HttpRequest request, out Guid terminalId, out string secret)
{
    terminalId = Guid.Empty;
    secret = "";
    return Guid.TryParse(request.Headers["X-RetailOS-Terminal-Id"].FirstOrDefault(), out terminalId) &&
        !string.IsNullOrWhiteSpace(secret = request.Headers["X-RetailOS-Terminal-Secret"].FirstOrDefault() ?? "");
}

static async Task<AuthenticatedSession?> Authorized(HttpRequest request, BranchAccessService access, LocalPermission permission, CancellationToken ct)
{
    if (!TerminalHeaders(request, out var terminalId, out var secret)) return null;
    var authorization = request.Headers["Authorization"].FirstOrDefault();
    if (authorization is null || !authorization.StartsWith("Bearer ", StringComparison.Ordinal)) return null;
    return await access.AuthorizeAsync(terminalId, secret, authorization[7..], permission, ct);
}

internal sealed record PairingRequest(string Code);
internal sealed record LoginRequest(string Username, string Password);
internal sealed record SessionResponse(string Token, string Username, string Role, DateTimeOffset ExpiresAtUtc, string Branch);
internal sealed record ShiftOpen(Guid Id, decimal Opening);
internal sealed record ShiftClose(Guid Id, decimal Counted);
