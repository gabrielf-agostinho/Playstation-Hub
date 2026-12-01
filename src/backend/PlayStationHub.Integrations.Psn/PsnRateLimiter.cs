using PlayStationHub.Application.Abstractions;

namespace PlayStationHub.Integrations.Psn;

/// <summary>
/// The hub's own request budget for the PSN: a sliding window well below what the community libraries consider
/// safe (300 / 15 min), to reduce the risk to the user's account. See docs/psn-integration.md.
/// </summary>
internal sealed class PsnRateLimiter(TimeProvider timeProvider)
{
    public const int MaxRequests = 60;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    private readonly Queue<DateTimeOffset> _requests = new();
    private readonly Lock _gate = new();

    /// <exception cref="PsnRateLimitedException">The budget is used up; <c>RetryAt</c> says when a slot frees.</exception>
    public void Acquire()
    {
        lock (_gate)
        {
            var now = timeProvider.GetUtcNow();
            while (_requests.Count > 0 && now - _requests.Peek() >= Window)
            {
                _requests.Dequeue();
            }

            if (_requests.Count >= MaxRequests)
            {
                throw new PsnRateLimitedException("Limite de requisições à PSN atingido; a sincronização continua mais tarde.")
                {
                    RetryAt = _requests.Peek() + Window,
                };
            }

            _requests.Enqueue(now);
        }
    }
}
