using RetailOS.Application.Identity;
using RetailOS.Contracts.Inventory;

namespace RetailOS.Application.Sales;

/// <summary>Open cash drawer totals, isolated by registered logical device.</summary>
public sealed record RegisterCashOverview(Guid RegisterId, CashShiftInfo Shift);

public interface IRegisterOverviewRepository
{
    /// <summary>Reads all open cash shifts of the authenticated branch, without writing data.</summary>
    Task<IReadOnlyList<RegisterCashOverview>> OpenShiftsAsync(BranchScope scope, CancellationToken ct);
}

public sealed class RegisterOverviewService(ILocalIdentity identity, IRegisterOverviewRepository repository)
{
    /// <summary>Returns open cash shifts for owners or managers with report permissions; null denotes denial.</summary>
    public async Task<IReadOnlyList<RegisterCashOverview>?> ReadAsync(string token, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ViewReports, ct);
        return session is null ? null : await repository.OpenShiftsAsync(session.Installation.Scope, ct);
    }
}
