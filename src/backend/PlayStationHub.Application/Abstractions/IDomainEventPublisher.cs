using PlayStationHub.Domain.Common;

namespace PlayStationHub.Application.Abstractions;

/// <summary>Delivers domain events to the handlers registered for them (automations subscribe here in phase 5).</summary>
public interface IDomainEventPublisher
{
    Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken cancellationToken)
        where TEvent : IDomainEvent;
}

public interface IDomainEventSubscriber<in TEvent>
    where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken);
}
