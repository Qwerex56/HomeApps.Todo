namespace HomeApps.Todo.Contracts;

/// <summary>A done task on a <b>shared</b> list was opened again.</summary>
public sealed record TaskReopened(
    Guid TaskId,
    Guid HouseholdId,
    Guid ListId,
    Guid ReopenedBy,
    DateTimeOffset ReopenedAt) : HomeApps.Contracts.IIntegrationEvent;
