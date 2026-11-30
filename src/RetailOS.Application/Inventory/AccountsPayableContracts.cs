using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Contracts.Inventory;

namespace RetailOS.Application.Inventory;

public enum PayableStatus { Open = 1, PartiallyPaid = 2, Paid = 3 }

public sealed record SupplierInvoiceDraft(Guid InvoiceId, Guid SupplierId, string Reference,
    DateTimeOffset IssuedAtUtc, DateTimeOffset DueAtUtc, decimal Total, Guid? PurchaseOrderId = null);

public sealed record SupplierInvoiceInfo(Guid Id, Guid SupplierId, string SupplierName, string Reference,
    DateTimeOffset IssuedAtUtc, DateTimeOffset DueAtUtc, decimal Total, decimal Paid, decimal Balance,
    PayableStatus Status, Guid? PurchaseOrderId, int Version);

public sealed record SupplierPaymentCommand(Guid PaymentId, Guid InvoiceId, decimal Amount,
    DateTimeOffset PaidAtUtc, string Method, string? Reference);

public sealed record SupplierPaymentInfo(Guid Id, Guid InvoiceId, decimal Amount, DateTimeOffset PaidAtUtc,
    string Method, string? Reference, Guid ActorId);

public sealed record PurchaseReconciliationInfo(Guid InvoiceId, Guid PurchaseOrderId,
    decimal OrderNet, decimal ReceivedNet, decimal InvoiceTotal, decimal InvoiceVsReceivedVariance,
    decimal UnreceivedOrderNet);

public interface IAccountsPayableRepository
{
    /// <summary>Creates an idempotent supplier invoice in the authenticated branch, optionally linked to a purchase order.</summary>
    Task<InventoryResult<SupplierInvoiceInfo>> CreateInvoiceAsync(CatalogActor actor, BranchScope scope,
        SupplierInvoiceDraft draft, CancellationToken ct = default);

    /// <summary>Lists open and partially paid supplier invoices for the authenticated branch ordered by due date.</summary>
    Task<IReadOnlyList<SupplierInvoiceInfo>> ListOpenAsync(Guid tenantId, Guid branchId, CancellationToken ct = default);

    /// <summary>Records an idempotent supplier payment without allowing the invoice balance to become negative.</summary>
    Task<InventoryResult<SupplierInvoiceInfo>> PayAsync(CatalogActor actor, BranchScope scope,
        SupplierPaymentCommand command, CancellationToken ct = default);

    /// <summary>Lists bounded payment history for a supplier invoice in the authenticated branch.</summary>
    Task<IReadOnlyList<SupplierPaymentInfo>> PaymentHistoryAsync(Guid tenantId, Guid branchId,
        Guid invoiceId, int limit, CancellationToken ct = default);

    /// <summary>Reconciles the linked order net amount, received net amount and supplier invoice total.</summary>
    Task<InventoryResult<PurchaseReconciliationInfo>> ReconcileAsync(Guid tenantId, Guid branchId,
        Guid invoiceId, CancellationToken ct = default);
}

public sealed class AccountsPayableService(ILocalIdentity identity, IAccountsPayableRepository repository)
{
    private static bool Money(decimal value) => value > 0m && decimal.Round(value, 2) == value;

    /// <summary>Creates a supplier invoice using branch and actor identity from the authorized purchasing session.</summary>
    public async Task<InventoryResult<SupplierInvoiceInfo>> CreateInvoiceAsync(string token,
        SupplierInvoiceDraft draft, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (session is null) return new(InventoryStatus.Denied, null);
        if (draft is null || draft.InvoiceId == Guid.Empty || draft.SupplierId == Guid.Empty ||
            string.IsNullOrWhiteSpace(draft.Reference) || draft.Reference.Trim().Length > 100 ||
            draft.Reference.Any(char.IsControl) || draft.IssuedAtUtc == default || draft.DueAtUtc == default ||
            draft.DueAtUtc < draft.IssuedAtUtc || !Money(draft.Total) ||
            draft.PurchaseOrderId == Guid.Empty)
            return new(InventoryStatus.Invalid, null);
        return await repository.CreateInvoiceAsync(new(session.Installation.Scope.TenantId, session.UserId),
            session.Installation.Scope, draft with { Reference = draft.Reference.Trim() }, ct);
    }

    /// <summary>Lists open supplier invoices visible to the authorized purchasing session.</summary>
    public async Task<InventoryResult<IReadOnlyList<SupplierInvoiceInfo>>> ListOpenAsync(string token, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        return session is null ? new(InventoryStatus.Denied, null)
            : new(InventoryStatus.Success, await repository.ListOpenAsync(
                session.Installation.Scope.TenantId, session.Installation.Scope.BranchId, ct));
    }

    /// <summary>Records a supplier payment using an idempotency identifier and rejects invalid money or method values.</summary>
    public async Task<InventoryResult<SupplierInvoiceInfo>> PayAsync(string token,
        SupplierPaymentCommand command, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (session is null) return new(InventoryStatus.Denied, null);
        var method = command?.Method?.Trim().ToLowerInvariant();
        if (command is null || command.PaymentId == Guid.Empty || command.InvoiceId == Guid.Empty ||
            !Money(command.Amount) || command.PaidAtUtc == default ||
            method is not ("cash" or "transfer" or "other") ||
            command.Reference is { Length: > 100 } ||
            (command.Reference is not null && command.Reference.Any(char.IsControl)))
            return new(InventoryStatus.Invalid, null);
        return await repository.PayAsync(new(session.Installation.Scope.TenantId, session.UserId),
            session.Installation.Scope, command with
            {
                Method = method,
                Reference = string.IsNullOrWhiteSpace(command.Reference) ? null : command.Reference.Trim()
            }, ct);
    }

    /// <summary>Returns payment history for an invoice after validating purchasing permissions.</summary>
    public async Task<InventoryResult<IReadOnlyList<SupplierPaymentInfo>>> PaymentHistoryAsync(string token,
        Guid invoiceId, int limit = 200, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (session is null) return new(InventoryStatus.Denied, null);
        if (invoiceId == Guid.Empty || limit is < 1 or > 500) return new(InventoryStatus.Invalid, null);
        return new(InventoryStatus.Success, await repository.PaymentHistoryAsync(session.Installation.Scope.TenantId,
            session.Installation.Scope.BranchId, invoiceId, limit, ct));
    }

    /// <summary>Returns order-receipt-invoice net reconciliation for an invoice linked to a purchase order.</summary>
    public async Task<InventoryResult<PurchaseReconciliationInfo>> ReconcileAsync(string token,
        Guid invoiceId, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (session is null) return new(InventoryStatus.Denied, null);
        if (invoiceId == Guid.Empty) return new(InventoryStatus.Invalid, null);
        return await repository.ReconcileAsync(session.Installation.Scope.TenantId,
            session.Installation.Scope.BranchId, invoiceId, ct);
    }
}
