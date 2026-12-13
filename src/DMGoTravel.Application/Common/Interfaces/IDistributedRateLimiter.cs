namespace DMGoTravel.Application.Common.Interfaces;

public sealed record RateLimitDecision(
    bool IsAllowed,
    string Policy,
    int Limit,
    int Remaining,
    int RetryAfterSeconds);

public interface IDistributedRateLimiter
{
    Task<RateLimitDecision> EvaluateAsync(
        string policy,
        string subjectKey,
        CancellationToken cancellationToken = default);
}
