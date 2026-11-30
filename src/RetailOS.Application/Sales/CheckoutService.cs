using RetailOS.Application.Identity;
using RetailOS.Contracts.Inventory;
using RetailOS.Domain.Sales;

namespace RetailOS.Application.Sales;

public enum CheckoutStatus { Success, AlreadyRecorded, Denied, Invalid, NoOpenShift, Conflict, PriceChanged, ApprovalRequired, InsufficientStock }
public sealed record CheckoutCommand(Guid SaleId, Guid ListId, IReadOnlyList<CartLine> Lines, decimal CashReceived);
public sealed record SaleLineReceipt(Guid ProductId, int ProductVersion, Guid RuleId, int RuleVersion, string Sku, string Name,
    string Unit, decimal Quantity, decimal StockQuantity, decimal UnitPrice, decimal Net);
public sealed record TrainingReceipt(Guid SaleId, Guid ShiftId, Guid ActorId, DateTimeOffset AtUtc, IReadOnlyList<SaleLineReceipt> Lines,
    decimal Total, decimal CashReceived, decimal Change, string Currency = "MXN", bool Training = true);
public sealed record CheckoutResult(CheckoutStatus Status, TrainingReceipt? Receipt = null);
public interface ICheckoutRepository
{
    /// <summary>Commits the authorized operation using its identifier to prevent duplicate effects.</summary>
    Task<CheckoutResult> CommitAsync(BranchScope scope, Guid actor, CheckoutCommand command, CancellationToken ct);
    /// <summary>Lists training receipts pending acknowledgment or reconciliation.</summary>
    Task<IReadOnlyList<TrainingReceipt>> PendingAsync(BranchScope scope, Guid actor, CancellationToken ct);
    /// <summary>Finds one confirmed receipt owned by the same authenticated user and register, regardless of outbox acknowledgment.</summary>
    Task<TrainingReceipt?> FindReceiptAsync(BranchScope scope, Guid actor, Guid saleId, CancellationToken ct);
}
public sealed class CheckoutService(ILocalIdentity identity, ICheckoutRepository repository)
{
    /// <summary>Commits the authorized operation using its identifier to prevent duplicate effects.</summary>
    public async Task<CheckoutResult> CommitAsync(string token, CheckoutCommand command, CancellationToken ct = default)
    {
        var s = await identity.AuthorizeAsync(token, LocalPermission.Checkout, ct);
        if (s is null) return new(CheckoutStatus.Denied);
        if (command is null || command.SaleId == Guid.Empty || command.ListId == Guid.Empty || command.Lines is null ||
            command.Lines.Count is < 1 or > 500 || command.CashReceived <= 0 || decimal.Round(command.CashReceived, 2) != command.CashReceived ||
            command.Lines.Any(x => x is null || x.Quote is null || x.Id == Guid.Empty || x.Quote.ProductId == Guid.Empty ||
                x.Quote.PriceListId != command.ListId || x.Quote.Quantity <= 0 || x.Quote.UnitPrice <= 0 || x.Discount < 0) ||
            command.Lines.Select(x => x.Quote.ProductId).Distinct().Count() != command.Lines.Count)
            return new(CheckoutStatus.Invalid);
        if (command.Lines.Any(x => x.RequiresApproval)) return new(CheckoutStatus.ApprovalRequired);
        try { return await repository.CommitAsync(s.Installation.Scope, s.UserId, command, ct); }
        catch (Exception ex) when (ex is ArgumentException or OverflowException) { return new(CheckoutStatus.Invalid); }
    }
    /// <summary>Finds an exact committed sale for the authenticated user and register; null means denied or absent, without changing inventory.</summary>
    public async Task<TrainingReceipt?> FindReceiptAsync(string token, Guid saleId, CancellationToken ct = default)
    {
        if (saleId == Guid.Empty) return null;
        var session = await identity.AuthorizeAsync(token, LocalPermission.Checkout, ct);
        return session is null ? null : await repository.FindReceiptAsync(session.Installation.Scope, session.UserId, saleId, ct);
    }

    /// <summary>Lists training receipts pending acknowledgment or reconciliation.</summary>
    public async Task<IReadOnlyList<TrainingReceipt>> PendingAsync(string token, CancellationToken ct = default)
    {
        var s = await identity.AuthorizeAsync(token, LocalPermission.Checkout, ct);
        return s is null ? [] : await repository.PendingAsync(s.Installation.Scope, s.UserId, ct);
    }
}
