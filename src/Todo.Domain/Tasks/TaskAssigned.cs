using HomeApps.BuildingBlocks.Domain;

namespace Todo.Domain.Tasks;

/// <summary>Someone other than the actor got the task. Mapped to the <c>TaskAssigned</c> contract for shared lists only.</summary>
public sealed record TaskAssigned(
    Guid TaskId,
    Guid HouseholdId,
    Guid ListId,
    bool OnSharedList,
    Guid AssigneeId,
    Guid AssignedBy,
    DateTimeOffset At) : IDomainEvent;
