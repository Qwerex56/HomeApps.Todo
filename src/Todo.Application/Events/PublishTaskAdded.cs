using HomeApps.BuildingBlocks.Application.Abstractions;
using HomeApps.BuildingBlocks.Application.Messaging;
using Contracts = HomeApps.Todo.Contracts;
using DomainEvents = Todo.Domain.Tasks;

namespace Todo.Application.Events;

/// <summary>Only tasks on shared lists go out as <see cref="Contracts.TaskAdded"/>; private ones stay inside.</summary>
internal sealed class PublishTaskAdded(IEventBus bus) : IDomainEventHandler<DomainEvents.TaskAdded>
{
    public Task Handle(DomainEventNotification<DomainEvents.TaskAdded> notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        var e = notification.DomainEvent;
        return e.OnSharedList
            ? bus.PublishAsync(new Contracts.TaskAdded(e.TaskId, e.HouseholdId, e.ListId, e.AddedBy, e.At), cancellationToken)
            : Task.CompletedTask;
    }
}
