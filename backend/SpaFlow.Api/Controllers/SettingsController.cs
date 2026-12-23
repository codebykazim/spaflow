using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SpaFlow.Api.Auth;
using SpaFlow.Application.Abstractions;
using SpaFlow.Application.Tenants;
using SpaFlow.Domain;

namespace SpaFlow.Api.Controllers;

[ApiController]
[Route("api/settings/tenant")]
public sealed class SettingsController(TenantService tenants) : ControllerBase
{
    [HttpGet, Authorize(Roles = $"{Roles.SpaAdmin},{Roles.Receptionist}")]
    public Task<TenantSettings> Get(CancellationToken ct) => tenants.GetSettings(User.TenantId(), ct);

    [HttpPut, Authorize(Roles = Roles.SpaAdmin)]
    public async Task<IActionResult> Update(TenantSettings settings, CancellationToken ct)
    {
        await tenants.UpdateSettings(User.TenantId(), User.UserId(), settings, ct);
        return NoContent();
    }
}
