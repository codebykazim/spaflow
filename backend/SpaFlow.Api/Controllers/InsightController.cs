using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SpaFlow.Api.Auth;
using SpaFlow.Application.Abstractions;
using SpaFlow.Application.Insights;

namespace SpaFlow.Api.Controllers;

public sealed record ReadRequest(long UpToId);

[ApiController]
[Route("api"), Authorize(Roles = Access.Staff)]
public sealed class InsightController(InsightService insights, IInsightRepository repository) : ControllerBase
{
    [HttpGet("dashboard")]
    public Task<Dashboard> Dashboard(CancellationToken ct) => insights.Dashboard(this.Caller(), ct);

    [HttpGet("search"), Authorize(Roles = Access.FrontDesk)]
    public async Task<SearchResults> Search(string q, CancellationToken ct) =>
        q.Trim().Length is 0 or > 100
            ? new SearchResults([], [], [], [])
            : await repository.Search(User.TenantId(), q, ct);

    [HttpGet("notifications")]
    public async Task<object> Notifications(CancellationToken ct)
    {
        var (items, unread) = await insights.Notifications(this.Caller(), ct);
        return new
        {
            unread,
            items = items.Select(n => new
            {
                n.Id, n.Kind, n.GuestName, date = DateOnly.FromDateTime(n.AppointmentDate),
                startUtc = DateTime.SpecifyKind(n.StartUtc, DateTimeKind.Utc),
                occurredAtUtc = DateTime.SpecifyKind(n.OccurredAtUtc, DateTimeKind.Utc),
            }),
        };
    }

    [HttpPost("notifications/read")]
    public async Task<IActionResult> MarkRead(ReadRequest request, CancellationToken ct)
    {
        await repository.MarkRead(User.TenantId(), User.UserId(), request.UpToId, ct);
        return NoContent();
    }

    [HttpGet("reports/revenue"), Authorize(Roles = Access.Admin)]
    public Task<IReadOnlyList<RevenuePoint>> Revenue(DateOnly from, DateOnly to, string groupBy = "day", CancellationToken ct = default) =>
        insights.Revenue(User.TenantId(), from, to, groupBy, ct);

    [HttpGet("reports/revenue-by-method"), Authorize(Roles = Access.Admin)]
    public Task<IReadOnlyList<MethodTotal>> ByMethod(DateOnly from, DateOnly to, CancellationToken ct) =>
        insights.ByMethod(User.TenantId(), from, to, ct);

    [HttpGet("reports/appointments"), Authorize(Roles = Access.Admin)]
    public Task<AppointmentReport> Appointments(DateOnly from, DateOnly to, CancellationToken ct) =>
        insights.AppointmentFigures(User.TenantId(), from, to, ct);

    [HttpGet("reports/popular-services"), Authorize(Roles = Access.Admin)]
    public Task<IReadOnlyList<ServiceCount>> PopularServices(DateOnly from, DateOnly to, CancellationToken ct) =>
        insights.PopularServices(User.TenantId(), from, to, ct);

    [HttpGet("reports/therapist-performance"), Authorize(Roles = Access.Admin)]
    public Task<IReadOnlyList<TherapistFigures>> Therapists(DateOnly from, DateOnly to, CancellationToken ct) =>
        insights.Therapists(User.TenantId(), from, to, ct);
}
