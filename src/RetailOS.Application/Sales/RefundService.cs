using RetailOS.Application.Identity;
using RetailOS.Contracts.Inventory;

namespace RetailOS.Application.Sales;

public enum RefundStatus { Success, AlreadyRecorded, Denied, Invalid, NotFound, Conflict, NoOpenOriginalShift, InsufficientCash, StockChanged }
public sealed record RefundCommand(Guid RefundId, Guid SaleId, string Reason, bool Restock);
public sealed record TrainingRefundReceipt(Guid RefundId, Guid SaleId, Guid ShiftId, Guid ActorId, DateTimeOffset AtUtc,
    string Reason, bool Restock, decimal Total, string Currency = "MXN", bool Training = true);
public sealed record RefundResult(RefundStatus Status, TrainingRefundReceipt? Receipt = null);
public interface IRefundRepository
{
    /// <summary>Commits an authorized training refund and prevents duplicate effects by operation identifier.</summary>
    Task<RefundResult> CommitAsync(BranchScope scope, Guid actor, RefundCommand command, CancellationToken ct);
    /// <summary>Lists the training refund receipts available to the authorized session.</summary>
    Task<IReadOnlyList<TrainingRefundReceipt>> ListAsync(BranchScope scope, Guid actor, CancellationToken ct);
}
public sealed class RefundService(ILocalIdentity identity, IRefundRepository repository)
{
    /// <summary>Commits an authorized training refund and prevents duplicate effects by operation identifier.</summary>
    public async Task<RefundResult> CommitAsync(string token, RefundCommand command, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ApproveReturn, ct);
        if (session is null) return new(RefundStatus.Denied);
        if (command is null || command.RefundId == Guid.Empty || command.SaleId == Guid.Empty ||
            string.IsNullOrWhiteSpace(command.Reason) || command.Reason.Trim().Length > 250)
            return new(RefundStatus.Invalid);
        try { return await repository.CommitAsync(session.Installation.Scope, session.UserId, command with { Reason = command.Reason.Trim() }, ct); }
        catch (Exception ex) when (ex is ArgumentException or OverflowException) { return new(RefundStatus.Invalid); }
    }
    /// <summary>Lists the training refund receipts available to the authorized session.</summary>
    public async Task<IReadOnlyList<TrainingRefundReceipt>> ListAsync(string token, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ApproveReturn, ct);
        return session is null ? [] : await repository.ListAsync(session.Installation.Scope, session.UserId, ct);
    }
}
