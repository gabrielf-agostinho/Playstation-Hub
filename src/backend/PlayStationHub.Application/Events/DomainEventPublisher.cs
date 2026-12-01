using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.Common;

namespace PlayStationHub.Application.Events;

internal sealed class DomainEventPublisher(IServiceScopeFactory scopes, ILogger<DomainEventPublisher> logger) : IDomainEventPublisher
{
    public async Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken cancellationToken)
        where TEvent : IDomainEvent
    {
        logger.LogDebug("Domain event {EventType}: {@Event}", typeof(TEvent).Name, domainEvent);

        await using var scope = scopes.CreateAsyncScope();
        foreach (var handler in scope.ServiceProvider.GetServices<IDomainEventSubscriber<TEvent>>())
        {
            try
            {
                await handler.HandleAsync(domainEvent, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // One failing subscriber must not undo what already happened or starve the others.
                logger.LogError(exception, "Handler {Handler} failed for {EventType}", handler.GetType().Name, typeof(TEvent).Name);
            }
        }
    }
}
