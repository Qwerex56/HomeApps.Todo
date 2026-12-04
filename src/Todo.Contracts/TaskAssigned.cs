namespace HomeApps.Todo.Contracts;

/// <summary>
/// A task on a <b>shared</b> list was given to someone else than the person who did it. <see cref="UserId"/> is the
/// assignee, so on the HomeApps event bus it is that person's own event.
/// </summary>
public sealed record TaskAssigned(
    Guid TaskId,
    Guid HouseholdId,
    Guid ListId,
    Guid UserId,
    Guid AssignedBy,
    DateTimeOffset AssignedAt) : HomeApps.Contracts.IIntegrationEvent;
