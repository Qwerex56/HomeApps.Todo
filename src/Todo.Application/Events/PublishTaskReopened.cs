using HomeApps.BuildingBlocks.Application.Abstractions;
using HomeApps.BuildingBlocks.Application.Messaging;
using Contracts = HomeApps.Todo.Contracts;
using DomainEvents = Todo.Domain.Tasks;

namespace Todo.Application.Events;

/// <summary>Only tasks on shared lists go out as <see cref="Contracts.TaskReopened"/>; private ones stay inside.</summary>
internal sealed class PublishTaskReopened(IEventBus bus) : IDomainEventHandler<DomainEvents.TaskReopened>
{
    public Task Handle(DomainEventNotification<DomainEvents.TaskReopened> notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        var e = notification.DomainEvent;
        return e.OnSharedList
            ? bus.PublishAsync(new Contracts.TaskReopened(e.TaskId, e.HouseholdId, e.ListId, e.ReopenedBy, e.At), cancellationToken)
            : Task.CompletedTask;
    }
}
