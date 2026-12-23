using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SpaFlow.Api.Auth;
using SpaFlow.Application.Abstractions;
using SpaFlow.Application.Users;
using SpaFlow.Domain;

namespace SpaFlow.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Roles = Roles.SpaAdmin)]
public sealed class UsersController(UserService users) : ControllerBase
{
    [HttpGet]
    public Task<Page<UserSummary>> List([FromQuery] PageRequest query, CancellationToken ct) =>
        users.List(User.TenantId(), query, ct);

    [HttpPost]
    public async Task<ActionResult<CreatedUser>> Create(CreateUserRequest request, CancellationToken ct)
    {
        var created = await users.Create(User.TenantId(), User.UserId(), request, ct);
        return Created($"/api/users/{created.User.Id}", created);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UpdateUserRequest request, CancellationToken ct)
    {
        await users.Update(User.TenantId(), User.UserId(), id, request, ct);
        return NoContent();
    }

    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> SetStatus(int id, UserStatusRequest request, CancellationToken ct)
    {
        await users.SetActive(User.TenantId(), User.UserId(), id, request.IsActive, ct);
        return NoContent();
    }

    [HttpPost("{id:int}/reset-password")]
    public Task<TemporaryPassword> ResetPassword(int id, CancellationToken ct) =>
        users.ResetPassword(User.TenantId(), User.UserId(), id, ct);
}
