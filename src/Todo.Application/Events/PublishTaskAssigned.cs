using HomeApps.BuildingBlocks.Application.Abstractions;
using HomeApps.BuildingBlocks.Application.Messaging;
using Contracts = HomeApps.Todo.Contracts;
using DomainEvents = Todo.Domain.Tasks;

namespace Todo.Application.Events;

/// <summary>Only tasks on shared lists go out as <see cref="Contracts.TaskAssigned"/>; private ones stay inside.</summary>
internal sealed class PublishTaskAssigned(IEventBus bus) : IDomainEventHandler<DomainEvents.TaskAssigned>
{
    public Task Handle(DomainEventNotification<DomainEvents.TaskAssigned> notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        var e = notification.DomainEvent;
        return e.OnSharedList
            ? bus.PublishAsync(new Contracts.TaskAssigned(e.TaskId, e.HouseholdId, e.ListId, e.AssigneeId, e.AssignedBy, e.At), cancellationToken)
            : Task.CompletedTask;
    }
}
