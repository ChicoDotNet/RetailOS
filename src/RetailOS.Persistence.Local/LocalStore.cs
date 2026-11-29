using RetailOS.Contracts.Inventory;

namespace RetailOS.Persistence.Local;

public sealed class LocalStore
{
    public LocalStore(string path) { }
    public Task InitializeAsync(CancellationToken ct = default) => throw new NotImplementedException("I05 RED");
    public Task<RecordMovementResult> RecordAsync(BranchScope scope, MovementCommand command, CancellationToken ct = default) => throw new NotImplementedException("I05 RED");
    public Task<MovementSnapshot?> GetMovementAsync(BranchScope scope, Guid movementId, CancellationToken ct = default) => throw new NotImplementedException("I05 RED");
    public Task<IReadOnlyList<PendingEvent>> GetPendingAsync(BranchScope scope, int limit = 100, CancellationToken ct = default) => throw new NotImplementedException("I05 RED");
    public Task<bool> AcknowledgeAsync(BranchScope scope, Guid eventId, CancellationToken ct = default) => throw new NotImplementedException("I05 RED");
}
