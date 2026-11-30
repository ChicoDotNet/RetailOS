using RetailOS.Application.Identity;
using RetailOS.Contracts.Inventory;

namespace RetailOS.Application.Sales;

public enum CashShiftStatus { Success, AlreadyRecorded, Denied, Invalid, NotFound, Conflict, InsufficientCash }
public sealed record CashShiftInfo(Guid Id, Guid ActorId, DateTimeOffset OpenedAtUtc, DateTimeOffset? ClosedAtUtc,
    decimal OpeningFloat, decimal CashIn, decimal CashOut, decimal CashSales, decimal CashRefunds,
    decimal Expected, decimal? Counted, decimal? Difference);
public sealed record DrawerMovementCommand(Guid Id, Guid ShiftId, decimal Delta, string Reason);
public sealed record CashShiftResult(CashShiftStatus Status, CashShiftInfo? Value);
public interface ICashShiftRepository
{
    /// <summary>Opens a cash shift using the opening float and operation identifier.</summary>
    Task<CashShiftResult> OpenAsync(BranchScope scope, Guid actor, Guid id, decimal opening, CancellationToken ct);
    /// <summary>Returns the current cash shift for the authorized register.</summary>
    Task<CashShiftResult> CurrentAsync(BranchScope scope, Guid actor, CancellationToken ct);
    /// <summary>Records a cash drawer movement for the current shift.</summary>
    Task<CashShiftResult> MoveAsync(BranchScope scope, Guid actor, DrawerMovementCommand command, CancellationToken ct);
    /// <summary>Closes the cash shift and compares the counted amount with the expected balance.</summary>
    Task<CashShiftResult> CloseAsync(BranchScope scope, Guid actor, Guid id, decimal counted, CancellationToken ct);
}
public sealed class CashShiftService(ILocalIdentity identity, ICashShiftRepository repository)
{
    private async Task<CashShiftResult> ExecuteAsync(string token, Func<AuthenticatedSession, Task<CashShiftResult>> work, CancellationToken ct)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.OpenRegister, ct);
        if (session is null) return new(CashShiftStatus.Denied, null);
        try { return await work(session); }
        catch (ArgumentException) { return new(CashShiftStatus.Invalid, null); }
        catch (OverflowException) { return new(CashShiftStatus.Invalid, null); }
    }
    private static bool Money(decimal value) => value >= 0 && decimal.Round(value, 2) == value;
    /// <summary>Opens a cash shift using the opening float and operation identifier.</summary>
    public Task<CashShiftResult> OpenAsync(string token, Guid id, decimal opening, CancellationToken ct = default) =>
        ExecuteAsync(token, s => id == Guid.Empty || !Money(opening) ? Task.FromResult(new CashShiftResult(CashShiftStatus.Invalid, null))
            : repository.OpenAsync(s.Installation.Scope, s.UserId, id, opening, ct), ct);
    /// <summary>Returns the current cash shift for the authorized register.</summary>
    public Task<CashShiftResult> CurrentAsync(string token, CancellationToken ct = default) =>
        ExecuteAsync(token, s => repository.CurrentAsync(s.Installation.Scope, s.UserId, ct), ct);
    /// <summary>Records a cash drawer movement for the current shift.</summary>
    public Task<CashShiftResult> MoveAsync(string token, DrawerMovementCommand command, CancellationToken ct = default) =>
        ExecuteAsync(token, s => command is null || command.Id == Guid.Empty || command.ShiftId == Guid.Empty || command.Delta == 0 ||
            decimal.Round(command.Delta, 2) != command.Delta || string.IsNullOrWhiteSpace(command.Reason) || command.Reason.Trim().Length > 250
            ? Task.FromResult(new CashShiftResult(CashShiftStatus.Invalid, null))
            : repository.MoveAsync(s.Installation.Scope, s.UserId, command with { Reason = command.Reason.Trim() }, ct), ct);
    /// <summary>Closes the cash shift and compares the counted amount with the expected balance.</summary>
    public Task<CashShiftResult> CloseAsync(string token, Guid id, decimal counted, CancellationToken ct = default) =>
        ExecuteAsync(token, s => id == Guid.Empty || !Money(counted) ? Task.FromResult(new CashShiftResult(CashShiftStatus.Invalid, null))
            : repository.CloseAsync(s.Installation.Scope, s.UserId, id, counted, ct), ct);
}
