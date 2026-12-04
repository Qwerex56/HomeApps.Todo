namespace HomeApps.Todo.Contracts;

/// <summary>A calendar event for the whole household was added (private events never leave the plugin). Ids only on the bus.</summary>
public sealed record CalendarEventAdded(
    Guid EventId,
    Guid HouseholdId,
    Guid AddedBy,
    DateTimeOffset StartsAt) : HomeApps.Contracts.IIntegrationEvent;
