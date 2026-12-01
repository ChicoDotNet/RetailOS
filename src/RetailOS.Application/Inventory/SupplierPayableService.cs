using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Contracts.Inventory;

namespace RetailOS.Application.Inventory;

/// <summary>Manual net supplier invoice for one or more recorded receipts. Does not validate a CFDI or initiate a payment.</summary>
public sealed record SupplierPayableDraft(Guid Id, Guid ReceiptId, string Reference, DateOnly IssueDate, DateOnly DueDate, decimal NetAmount, IReadOnlyList<Guid>? AdditionalReceiptIds = null);
/// <summary>Records a payment already made outside RetailOS; amounts are net MXN in this training cut.</summary>
public sealed record SupplierPaymentDraft(Guid Id, Guid PayableId, decimal Amount, DateOnly PaidOn, string Method, string Reference);
public sealed record SupplierPaymentInfo(Guid Id, decimal Amount, DateOnly PaidOn, string Method, string Reference, Guid RecordedBy);
/// <summary>Explicit supplier credit note, net MXN, for one physical return and its original payable.</summary>
public sealed record SupplierCreditDraft(Guid Id, Guid PayableId, Guid ReturnId, string Reference, DateOnly IssueDate, decimal Amount);
public sealed record SupplierCreditInfo(Guid Id, Guid ReturnId, string Reference, DateOnly IssueDate, decimal Amount, Guid RecordedBy);
public sealed record SupplierPayableInfo(Guid Id, Guid ReceiptId, Guid OrderId, Guid SupplierId, string SupplierName,
    string Reference, DateOnly IssueDate, DateOnly DueDate, decimal NetAmount, IReadOnlyList<SupplierPaymentInfo> Payments, IReadOnlyList<SupplierCreditInfo>? Credits = null, IReadOnlyList<Guid>? IncludedReceiptIds = null)
{
    public IReadOnlyList<Guid> ReceiptIds => IncludedReceiptIds ?? [ReceiptId];
    public decimal Paid => Payments.Sum(x => x.Amount);
    public decimal Credited => Credits?.Sum(x => x.Amount) ?? 0m;
    public decimal Balance => NetAmount - Paid - Credited;
}
public interface ISupplierPayableRepository
{
    /// <summary>Reconciles complete receipts of the same supplier with their exact combined net invoice, atomically and idempotently.</summary>
    Task<InventoryResult<SupplierPayableInfo>> RecordAsync(CatalogActor actor, BranchScope scope, SupplierPayableDraft draft, CancellationToken ct);
    /// <summary>Records an external payment, without touching cash drawer or inventory.</summary>
    Task<InventoryResult<SupplierPayableInfo>> PayAsync(CatalogActor actor, BranchScope scope, SupplierPaymentDraft draft, CancellationToken ct);
    /// <summary>Applies one confirmed credit against the original payable, never exceeding its outstanding balance.</summary>
    Task<InventoryResult<SupplierPayableInfo>> CreditAsync(CatalogActor actor, BranchScope scope, SupplierCreditDraft draft, CancellationToken ct);
    /// <summary>Lists supplier obligations and their payments in the authorized branch.</summary>
    Task<IReadOnlyList<SupplierPayableInfo>> ListAsync(BranchScope scope, CancellationToken ct);
}
public sealed class SupplierPayableService(ILocalIdentity identity, ISupplierPayableRepository repository)
{
    private static bool Money(decimal amount) => amount > 0 && amount == decimal.Round(amount, 2);
    private static bool Text(string? value, int max) => !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= max && !value.Any(char.IsControl);
    /// <summary>Records a manually reconciled net invoice after authorizing purchasing access.</summary>
    public async Task<InventoryResult<SupplierPayableInfo>> RecordAsync(string token, SupplierPayableDraft draft, CancellationToken ct = default)
    {
        var s = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (s is null) return new(InventoryStatus.Denied, null);
        if (draft is null || draft.Id == Guid.Empty || draft.ReceiptId == Guid.Empty ||
            !Text(draft.Reference, 100) || draft.IssueDate == default || draft.DueDate < draft.IssueDate || !Money(draft.NetAmount))
            return new(InventoryStatus.Invalid, null);
        var extra = draft.AdditionalReceiptIds?.ToArray() ?? [];
        if (extra.Length > 49 || extra.Any(x => x == Guid.Empty || x == draft.ReceiptId) || extra.Distinct().Count() != extra.Length)
            return new(InventoryStatus.Invalid, null);
        return await repository.RecordAsync(new(s.Installation.Scope.TenantId, s.UserId), s.Installation.Scope,
            draft with { Reference = draft.Reference.Trim().ToUpperInvariant(), AdditionalReceiptIds = extra.OrderBy(x => x).ToArray() }, ct);
    }
    /// <summary>Records a manual partial or total external payment, capped by the remaining net obligation.</summary>
    public async Task<InventoryResult<SupplierPayableInfo>> PayAsync(string token, SupplierPaymentDraft draft, CancellationToken ct = default)
    {
        var s = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (s is null) return new(InventoryStatus.Denied, null);
        if (draft is null || draft.Id == Guid.Empty || draft.PayableId == Guid.Empty || !Money(draft.Amount) ||
            draft.PaidOn == default || !Text(draft.Method, 40) || !Text(draft.Reference, 100))
            return new(InventoryStatus.Invalid, null);
        return await repository.PayAsync(new(s.Installation.Scope.TenantId, s.UserId), s.Installation.Scope,
            draft with { Method = draft.Method.Trim(), Reference = draft.Reference.Trim().ToUpperInvariant() }, ct);
    }
    /// <summary>Returns authorized branch payables, including settled balances and immutable payment history.</summary>
    public async Task<InventoryResult<IReadOnlyList<SupplierPayableInfo>>> ListAsync(string token, CancellationToken ct = default)
    {
        var s = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        return s is null ? new(InventoryStatus.Denied, null) : new(InventoryStatus.Success, await repository.ListAsync(s.Installation.Scope, ct));
    }

    /// <summary>Records an already issued supplier credit note for a recorded return; no cash or inventory movement.</summary>
    public async Task<InventoryResult<SupplierPayableInfo>> CreditAsync(string token, SupplierCreditDraft draft, CancellationToken ct = default)
    {
        var s = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (s is null) return new(InventoryStatus.Denied, null);
        if (draft is null || draft.Id == Guid.Empty || draft.PayableId == Guid.Empty || draft.ReturnId == Guid.Empty ||
            !Text(draft.Reference, 100) || draft.IssueDate == default || !Money(draft.Amount))
            return new(InventoryStatus.Invalid, null);
        return await repository.CreditAsync(new(s.Installation.Scope.TenantId, s.UserId), s.Installation.Scope,
            draft with { Reference = draft.Reference.Trim().ToUpperInvariant() }, ct);
    }
}
