using HomeApps.BuildingBlocks.Domain;

namespace Todo.Domain.Tasks;

/// <summary>A done task was opened again. Mapped to the <c>TaskReopened</c> contract for shared lists only.</summary>
public sealed record TaskReopened(
    Guid TaskId,
    Guid HouseholdId,
    Guid ListId,
    bool OnSharedList,
    Guid ReopenedBy,
    DateTimeOffset At) : IDomainEvent;
