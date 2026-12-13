using System.Text.Json;
using DMGoTravel.Application.Common.Interfaces;
using DMGoTravel.Application.Common.Security;
using MediatR;

namespace DMGoTravel.Application.Features.Infrastructure;

public sealed record GetInfrastructureOverviewQuery : IRequest<InfrastructureOverviewDto>;

public sealed class GetInfrastructureOverviewQueryHandler
    : IRequestHandler<GetInfrastructureOverviewQuery, InfrastructureOverviewDto>
{
    private readonly IAdminAccessGuard _adminAccess;
    private readonly IInfrastructureObservabilityService _observability;

    public GetInfrastructureOverviewQueryHandler(
        IAdminAccessGuard adminAccess,
        IInfrastructureObservabilityService observability)
    {
        _adminAccess = adminAccess;
        _observability = observability;
    }

    public async Task<InfrastructureOverviewDto> Handle(
        GetInfrastructureOverviewQuery request,
        CancellationToken cancellationToken)
    {
        await _adminAccess.EnsureAdminAsync(cancellationToken);
        return await _observability.GetOverviewAsync(cancellationToken);
    }
}

public sealed record PurgeInfrastructureCacheCommand(string? Scope = "all") : IRequest<CachePurgeResultDto>;

public sealed class PurgeInfrastructureCacheCommandHandler
    : IRequestHandler<PurgeInfrastructureCacheCommand, CachePurgeResultDto>
{
    private readonly IAdminAccessGuard _adminAccess;
    private readonly ICurrentUser _currentUser;
    private readonly IUserRepository _users;
    private readonly IInfrastructureObservabilityService _observability;
    private readonly IAuditWriter _audit;
    private readonly IUnitOfWork _unitOfWork;

    public PurgeInfrastructureCacheCommandHandler(
        IAdminAccessGuard adminAccess,
        ICurrentUser currentUser,
        IUserRepository users,
        IInfrastructureObservabilityService observability,
        IAuditWriter audit,
        IUnitOfWork unitOfWork)
    {
        _adminAccess = adminAccess;
        _currentUser = currentUser;
        _users = users;
        _observability = observability;
        _audit = audit;
        _unitOfWork = unitOfWork;
    }

    public async Task<CachePurgeResultDto> Handle(
        PurgeInfrastructureCacheCommand request,
        CancellationToken cancellationToken)
    {
        await _adminAccess.EnsureAdminAsync(cancellationToken);
        var adminUser = _currentUser.UserId.HasValue
            ? await _users.GetByPublicIdAsync(_currentUser.UserId.Value, cancellationToken)
            : null;

        var result = await _observability.PurgeCacheAsync(request.Scope, cancellationToken);

        _audit.Record(new AuditEntry(
            AuditActions.AdminInfrastructureCachePurge,
            AuditActions.AdminInfrastructureCachePurge,
            AuditActions.ActorHuman,
            adminUser?.Id,
            "cache",
            result.Scope,
            AuditActions.Success,
            JsonSerializer.Serialize(new
            {
                scope = result.Scope,
                purgedScopes = result.PurgedScopes,
                epochs = result.Epochs
            })));

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return result;
    }
}

public sealed record ReplayDeadLetterQueueCommand(
    string QueueKey,
    int MaxMessages = 25) : IRequest<DlqReplayResultDto>;

public sealed class ReplayDeadLetterQueueCommandHandler
    : IRequestHandler<ReplayDeadLetterQueueCommand, DlqReplayResultDto>
{
    private readonly IAdminAccessGuard _adminAccess;
    private readonly ICurrentUser _currentUser;
    private readonly IUserRepository _users;
    private readonly IInfrastructureObservabilityService _observability;
    private readonly IAuditWriter _audit;
    private readonly IUnitOfWork _unitOfWork;

    public ReplayDeadLetterQueueCommandHandler(
        IAdminAccessGuard adminAccess,
        ICurrentUser currentUser,
        IUserRepository users,
        IInfrastructureObservabilityService observability,
        IAuditWriter audit,
        IUnitOfWork unitOfWork)
    {
        _adminAccess = adminAccess;
        _currentUser = currentUser;
        _users = users;
        _observability = observability;
        _audit = audit;
        _unitOfWork = unitOfWork;
    }

    public async Task<DlqReplayResultDto> Handle(
        ReplayDeadLetterQueueCommand request,
        CancellationToken cancellationToken)
    {
        await _adminAccess.EnsureAdminAsync(cancellationToken);
        var adminUser = _currentUser.UserId.HasValue
            ? await _users.GetByPublicIdAsync(_currentUser.UserId.Value, cancellationToken)
            : null;

        var result = await _observability.ReplayDeadLetterQueueAsync(
            request.QueueKey,
            request.MaxMessages,
            cancellationToken);

        _audit.Record(new AuditEntry(
            AuditActions.AdminInfrastructureDlqReplay,
            AuditActions.AdminInfrastructureDlqReplay,
            AuditActions.ActorHuman,
            adminUser?.Id,
            "queue_dlq",
            result.QueueKey,
            AuditActions.Success,
            JsonSerializer.Serialize(new
            {
                queueKey = result.QueueKey,
                dlqQueue = result.DlqQueue,
                targetRoutingKey = result.TargetRoutingKey,
                replayedCount = result.ReplayedCount,
                remainingDlqCount = result.RemainingDlqCount
            })));

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return result;
    }
}
