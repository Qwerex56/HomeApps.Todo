using HomeApps.BuildingBlocks.Domain;

namespace Todo.Domain.Events;

/// <summary>An event for the whole household (not a private one) was added. Mapped to the <c>CalendarEventAdded</c> contract.</summary>
public sealed record CalendarEventAdded(Guid EventId, Guid HouseholdId, Guid AddedBy, DateTimeOffset StartsAt) : IDomainEvent;
