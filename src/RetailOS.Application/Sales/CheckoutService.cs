using RetailOS.Application.Identity;
using RetailOS.Contracts.Inventory;
using RetailOS.Domain.Sales;

namespace RetailOS.Application.Sales;

public enum CheckoutStatus { Success, AlreadyRecorded, Denied, Invalid, NoOpenShift, Conflict, PriceChanged, ApprovalRequired, InsufficientStock, ReferenceAlreadyUsed }
public sealed record CheckoutCommand(Guid SaleId, Guid ListId, IReadOnlyList<CartLine> Lines, decimal CashReceived, IReadOnlyList<Tender>? Tenders = null);
public sealed record SaleLineReceipt(Guid ProductId, int ProductVersion, Guid RuleId, int RuleVersion, string Sku, string Name,
    string Unit, decimal Quantity, decimal StockQuantity, decimal UnitPrice, decimal Net);
public sealed record TrainingReceipt(Guid SaleId, Guid ShiftId, Guid ActorId, DateTimeOffset AtUtc, IReadOnlyList<SaleLineReceipt> Lines,
    decimal Total, decimal CashReceived, decimal Change, string Currency = "MXN", bool Training = true, IReadOnlyList<Tender>? Tenders = null);
public sealed record CheckoutResult(CheckoutStatus Status, TrainingReceipt? Receipt = null);
public interface ICheckoutRepository
{
    Task<CheckoutResult> CommitAsync(BranchScope scope, Guid actor, CheckoutCommand command, CancellationToken ct);
    Task<IReadOnlyList<TrainingReceipt>> PendingAsync(BranchScope scope, Guid actor, CancellationToken ct);
}
public sealed class CheckoutService(ILocalIdentity identity, ICheckoutRepository repository)
{
    public async Task<CheckoutResult> CommitAsync(string token, CheckoutCommand command, CancellationToken ct = default)
    {
        var s = await identity.AuthorizeAsync(token, LocalPermission.Checkout, ct);
        if (s is null) return new(CheckoutStatus.Denied);
        if (command is null || command.SaleId == Guid.Empty || command.ListId == Guid.Empty || command.Lines is null ||
            command.Lines.Count is < 1 or > 500 || command.CashReceived < 0 || decimal.Round(command.CashReceived, 2) != command.CashReceived ||
            command.Lines.Any(x => x is null || x.Quote is null || x.Id == Guid.Empty || x.Quote.ProductId == Guid.Empty ||
                x.Quote.PriceListId != command.ListId || x.Quote.Quantity <= 0 || x.Quote.UnitPrice <= 0 || x.Discount < 0) ||
            command.Lines.Select(x => x.Quote.ProductId).Distinct().Count() != command.Lines.Count)
            return new(CheckoutStatus.Invalid);
        if (command.Lines.Any(x => x.RequiresApproval)) return new(CheckoutStatus.ApprovalRequired);
        try
        {
            if (command.Tenders is null && command.CashReceived <= 0) return new(CheckoutStatus.Invalid);
            if (command.Tenders is not null)
            {
                if (command.Tenders.Count is < 1 or > 20 || command.Tenders.Any(x => x is null))
                    return new(CheckoutStatus.Invalid);
                var tenders = command.Tenders.Select(x => x with { ExternalReference = x.ExternalReference?.Trim() }).ToArray();
                if (tenders.Any(x => x.Kind != TenderKind.Cash &&
                    (x.ExternalReference is not { } reference || !reference.StartsWith("TEST-", StringComparison.OrdinalIgnoreCase) ||
                    reference.Length is < 6 or > 100 || !reference.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.'))))
                    return new(CheckoutStatus.Invalid);
                if (tenders.Where(x => x.Kind == TenderKind.Cash).Sum(x => x.Amount) != command.CashReceived)
                    return new(CheckoutStatus.Invalid);
                _ = CashSettlement.Calculate(command.Lines.Sum(x => x.Net), tenders);
                command = command with { Tenders = tenders };
            }
            return await repository.CommitAsync(s.Installation.Scope, s.UserId, command, ct);
        }
        catch (Exception ex) when (ex is ArgumentException or OverflowException) { return new(CheckoutStatus.Invalid); }
    }
    public async Task<IReadOnlyList<TrainingReceipt>> PendingAsync(string token, CancellationToken ct = default)
    {
        var s = await identity.AuthorizeAsync(token, LocalPermission.Checkout, ct);
        return s is null ? [] : await repository.PendingAsync(s.Installation.Scope, s.UserId, ct);
    }
}
