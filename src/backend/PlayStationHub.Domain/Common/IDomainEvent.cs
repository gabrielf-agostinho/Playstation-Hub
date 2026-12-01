namespace PlayStationHub.Domain.Common;

/// <summary>Something that happened in the domain, for other modules (e.g. automations) to react to.</summary>
public interface IDomainEvent
{
    DateTimeOffset OccurredAt { get; }
}
