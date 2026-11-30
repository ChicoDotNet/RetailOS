using RetailOS.Application.Branch;
using RetailOS.Application.Sales;

namespace RetailOS.Desktop.WinForms.Branch;

internal interface ICashShiftClient
{
    /// <summary>Gets the current cash shift for this client context.</summary>
    Task<CashShiftResult> CurrentAsync();
    /// <summary>Opens a cash shift using the supplied idempotency identifier and opening float.</summary>
    Task<CashShiftResult> OpenAsync(Guid id, decimal opening);
    /// <summary>Records an idempotent cash drawer movement.</summary>
    Task<CashShiftResult> MoveAsync(DrawerMovementCommand command);
    /// <summary>Closes the current cash shift with the counted cash value.</summary>
    Task<CashShiftResult> CloseAsync(Guid id, decimal counted);
}

internal sealed class LocalCashShiftClient(CashShiftService service, string token) : ICashShiftClient
{
    /// <inheritdoc/>
    public Task<CashShiftResult> CurrentAsync() => service.CurrentAsync(token);
    /// <inheritdoc/>
    public Task<CashShiftResult> OpenAsync(Guid id, decimal opening) => service.OpenAsync(token, id, opening);
    /// <inheritdoc/>
    public Task<CashShiftResult> MoveAsync(DrawerMovementCommand command) => service.MoveAsync(token, command);
    /// <inheritdoc/>
    public Task<CashShiftResult> CloseAsync(Guid id, decimal counted) => service.CloseAsync(token, id, counted);
}

internal sealed class RemoteCashShiftClient(BranchServiceClient client) : ICashShiftClient
{
    /// <inheritdoc/>
    public Task<CashShiftResult> CurrentAsync() => client.CurrentShiftAsync();
    /// <inheritdoc/>
    public Task<CashShiftResult> OpenAsync(Guid id, decimal opening) => client.OpenShiftAsync(id, opening);
    /// <inheritdoc/>
    public Task<CashShiftResult> MoveAsync(DrawerMovementCommand command) => client.MoveCashAsync(command);
    /// <inheritdoc/>
    public Task<CashShiftResult> CloseAsync(Guid id, decimal counted) => client.CloseShiftAsync(id, counted);
}

internal interface IReceiptClient
{
    /// <summary>Lists confirmed training receipts visible to the current client context.</summary>
    Task<IReadOnlyList<TrainingReceipt>> PendingAsync();
    /// <summary>Finds a confirmed sale by its full ID within the current user and register.</summary>
    Task<TrainingReceipt?> FindAsync(Guid saleId);
}

internal sealed class LocalReceiptClient(CheckoutService checkout, string token) : IReceiptClient
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<TrainingReceipt>> PendingAsync() => checkout.PendingAsync(token);
    /// <inheritdoc/>
    public Task<TrainingReceipt?> FindAsync(Guid saleId) => checkout.FindReceiptAsync(token, saleId);
}

internal sealed class RemoteReceiptClient(BranchServiceClient client) : IReceiptClient
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<TrainingReceipt>> PendingAsync() => client.PendingReceiptsAsync();
    /// <inheritdoc/>
    public Task<TrainingReceipt?> FindAsync(Guid saleId) => client.FindReceiptAsync(saleId);
}


/// <summary>Writes a durable encrypted sale locator before a remote checkout and removes it only after a definitive outcome.</summary>
public sealed class JournaledBranchCheckoutBackend(
    IPosCheckoutBackend backend, WindowsPendingSaleStore journal, Uri endpoint,
    Guid terminalId, Guid registerId, string username) : IPosCheckoutBackend
{
    /// <summary>Records the immutable SaleId before network I/O and retains it on uncertain results for later reconciliation.</summary>
    public async Task<CheckoutResult> CommitAsync(CheckoutCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        journal.Record(new PendingSaleReference(endpoint, terminalId, registerId, username,
            command.SaleId, DateTimeOffset.UtcNow));
        var result = await backend.CommitAsync(command, ct);
        if (result.Status is CheckoutStatus.Success or CheckoutStatus.AlreadyRecorded or CheckoutStatus.Invalid or
            CheckoutStatus.NoOpenShift or CheckoutStatus.PriceChanged or CheckoutStatus.ApprovalRequired or
            CheckoutStatus.InsufficientStock)
            journal.Remove(command.SaleId);
        // A conflict or authorization loss is not proof that the original checkout was never committed.
        return result;
    }
}
