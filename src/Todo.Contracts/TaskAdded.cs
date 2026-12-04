namespace HomeApps.Todo.Contracts;

/// <summary>A task was added to a <b>shared</b> list. Ids only: a listener reads the task with its own rights.</summary>
public sealed record TaskAdded(
    Guid TaskId,
    Guid HouseholdId,
    Guid ListId,
    Guid AddedBy,
    DateTimeOffset AddedAt) : HomeApps.Contracts.IIntegrationEvent;
