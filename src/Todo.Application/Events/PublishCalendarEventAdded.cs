using HomeApps.BuildingBlocks.Application.Abstractions;
using HomeApps.BuildingBlocks.Application.Messaging;
using Contracts = HomeApps.Todo.Contracts;
using DomainEvents = Todo.Domain.Events;

namespace Todo.Application.Events;

/// <summary>A household's (not private) calendar event goes out as <see cref="Contracts.CalendarEventAdded"/>.</summary>
internal sealed class PublishCalendarEventAdded(IEventBus bus) : IDomainEventHandler<DomainEvents.CalendarEventAdded>
{
    public Task Handle(DomainEventNotification<DomainEvents.CalendarEventAdded> notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        var e = notification.DomainEvent;
        return bus.PublishAsync(new Contracts.CalendarEventAdded(e.EventId, e.HouseholdId, e.AddedBy, e.StartsAt), cancellationToken);
    }
}
