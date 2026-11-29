namespace RetailOS.Contracts.Inventory;

public sealed record BranchScope(Guid TenantId, Guid BranchId, Guid DeviceId);
public sealed record MovementCommand(Guid MovementId, Guid ProductId, decimal Quantity, DateTimeOffset OccurredAtUtc);
public sealed record MovementSnapshot(BranchScope Scope, MovementCommand Movement);
public sealed record PendingEvent(long Sequence, Guid EventId, Guid TenantId, Guid BranchId, Guid DeviceId, string Kind, string Payload, DateTimeOffset OccurredAtUtc);
public enum RecordMovementResult { Recorded, AlreadyRecorded, Conflict }
