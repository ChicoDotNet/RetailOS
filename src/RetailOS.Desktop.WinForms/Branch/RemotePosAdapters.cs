using RetailOS.Application.Branch;
using RetailOS.Application.Sales;

namespace RetailOS.Desktop.WinForms.Branch;

internal interface ICashShiftClient
{
    Task<CashShiftResult> CurrentAsync();
    Task<CashShiftResult> OpenAsync(Guid id, decimal opening);
    Task<CashShiftResult> MoveAsync(DrawerMovementCommand command);
    Task<CashShiftResult> CloseAsync(Guid id, decimal counted);
}

internal sealed class LocalCashShiftClient(CashShiftService service, string token) : ICashShiftClient
{
    public Task<CashShiftResult> CurrentAsync() => service.CurrentAsync(token);
    public Task<CashShiftResult> OpenAsync(Guid id, decimal opening) => service.OpenAsync(token, id, opening);
    public Task<CashShiftResult> MoveAsync(DrawerMovementCommand command) => service.MoveAsync(token, command);
    public Task<CashShiftResult> CloseAsync(Guid id, decimal counted) => service.CloseAsync(token, id, counted);
}

internal sealed class RemoteCashShiftClient(BranchServiceClient client) : ICashShiftClient
{
    public Task<CashShiftResult> CurrentAsync() => client.CurrentShiftAsync();
    public Task<CashShiftResult> OpenAsync(Guid id, decimal opening) => client.OpenShiftAsync(id, opening);
    public Task<CashShiftResult> MoveAsync(DrawerMovementCommand command) => client.MoveCashAsync(command);
    public Task<CashShiftResult> CloseAsync(Guid id, decimal counted) => client.CloseShiftAsync(id, counted);
}

internal interface IReceiptClient
{
    Task<IReadOnlyList<TrainingReceipt>> PendingAsync();
}

internal sealed class LocalReceiptClient(CheckoutService checkout, string token) : IReceiptClient
{
    public Task<IReadOnlyList<TrainingReceipt>> PendingAsync() => checkout.PendingAsync(token);
}

internal sealed class RemoteReceiptClient(BranchServiceClient client) : IReceiptClient
{
    public Task<IReadOnlyList<TrainingReceipt>> PendingAsync() => client.PendingReceiptsAsync();
}
