using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SpaFlow.Api.Auth;
using SpaFlow.Application.Abstractions;
using SpaFlow.Application.Tenants;
using SpaFlow.Domain;

namespace SpaFlow.Api.Controllers;

[ApiController]
[Route("api/platform")]
[Authorize(Roles = Roles.SuperAdmin)]
public sealed class PlatformController(TenantService tenants) : ControllerBase
{
    [HttpGet("tenants")]
    public Task<Page<TenantSummary>> List([FromQuery] PageRequest query, CancellationToken ct) => tenants.List(query, ct);

    [HttpGet("tenants/{id:int}")]
    public Task<TenantSummary> Get(int id, CancellationToken ct) => tenants.Find(id, ct);

    [HttpPost("tenants")]
    public async Task<ActionResult<CreatedTenant>> Create(CreateTenantRequest request, CancellationToken ct)
    {
        var created = await tenants.Create(User.UserId(), request, ct);
        return Created($"/api/platform/tenants/{created.Id}", created);
    }

    [HttpPatch("tenants/{id:int}/status")]
    public async Task<IActionResult> SetStatus(int id, TenantStatusRequest request, CancellationToken ct)
    {
        await tenants.SetStatus(User.UserId(), id, request.Status, ct);
        return NoContent();
    }

    [HttpGet("statistics")]
    public Task<PlatformStatistics> Statistics(CancellationToken ct) => tenants.Statistics(ct);
}
