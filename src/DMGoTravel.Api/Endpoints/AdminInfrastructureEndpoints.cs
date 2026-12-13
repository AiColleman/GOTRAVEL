using DMGoTravel.Application.Features.Infrastructure;
using MediatR;

namespace DMGoTravel.Api.Endpoints;

public sealed record PurgeCacheRequest(string? Scope = "all");
public sealed record ReplayDlqRequest(int? MaxMessages = 25);

public static class AdminInfrastructureEndpoints
{
    public static IEndpointRouteBuilder MapAdminInfrastructureEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/admin/infrastructure")
            .WithTags("AdminInfrastructure")
            .RequireAuthorization();

        group.MapGet("/overview", async (
            IMediator mediator,
            CancellationToken cancellationToken) =>
        {
            var result = await mediator.Send(new GetInfrastructureOverviewQuery(), cancellationToken);
            return Results.Ok(result);
        });

        group.MapPost("/cache/purge", async (
            PurgeCacheRequest? request,
            IMediator mediator,
            CancellationToken cancellationToken) =>
        {
            var result = await mediator.Send(
                new PurgeInfrastructureCacheCommand(request?.Scope ?? "all"),
                cancellationToken);
            return Results.Ok(result);
        });

        group.MapPost("/queues/{queueKey}/replay-dlq", async (
            string queueKey,
            ReplayDlqRequest? request,
            IMediator mediator,
            CancellationToken cancellationToken) =>
        {
            var result = await mediator.Send(
                new ReplayDeadLetterQueueCommand(queueKey, request?.MaxMessages ?? 25),
                cancellationToken);
            return Results.Ok(result);
        });

        return app;
    }
}
