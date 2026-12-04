using HomeApps.BuildingBlocks.Domain;

namespace Todo.Domain.Tasks;

/// <summary>A task was added. Mapped to the <c>TaskAdded</c> contract for shared lists only.</summary>
public sealed record TaskAdded(
    Guid TaskId,
    Guid HouseholdId,
    Guid ListId,
    bool OnSharedList,
    Guid AddedBy,
    DateTimeOffset At) : IDomainEvent;
