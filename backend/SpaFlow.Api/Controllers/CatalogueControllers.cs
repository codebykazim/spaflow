using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SpaFlow.Api.Auth;
using SpaFlow.Application.Abstractions;
using SpaFlow.Application.Catalogue;
using SpaFlow.Domain;

namespace SpaFlow.Api.Controllers;

internal static class Access
{
    public const string Admin = Roles.SpaAdmin;
    public const string FrontDesk = $"{Roles.SpaAdmin},{Roles.Receptionist}";
    public const string Staff = $"{Roles.SpaAdmin},{Roles.Receptionist},{Roles.Therapist}";
}

/// <summary>List, read and admin-only changes. Each subclass says who may read.</summary>
[ApiController]
public abstract class CatalogueController<TRow, TDetail, TInput>(CrudService<TRow, TDetail, TInput> items) : ControllerBase
{
    protected int TenantId => User.TenantId();
    protected CrudService<TRow, TDetail, TInput> Items => items;

    [HttpGet]
    public virtual Task<Page<TRow>> List([FromQuery] PageRequest query, CancellationToken ct) => items.List(TenantId, query, ct);

    [HttpGet("{id:int}")]
    public virtual Task<TDetail> Get(int id, CancellationToken ct) => items.Get(TenantId, id, ct);

    [HttpPost, Authorize(Roles = Access.Admin)]
    public async Task<IActionResult> Create(TInput input, CancellationToken ct)
    {
        var id = await items.Create(TenantId, input, ct);
        return Created($"{Request.Path}/{id}", new { id });
    }

    [HttpPut("{id:int}"), Authorize(Roles = Access.Admin)]
    public async Task<IActionResult> Update(int id, TInput input, CancellationToken ct)
    {
        await items.Update(TenantId, id, input, ct);
        return NoContent();
    }

    [HttpDelete("{id:int}"), Authorize(Roles = Access.Admin)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await items.Delete(TenantId, id, ct);
        return NoContent();
    }
}

[Route("api/services"), Authorize(Roles = Access.Staff)]
public sealed class ServicesController(
    CrudService<ServiceRow, ServiceDetail, ServiceInput> services, ICatalogueRepository catalogue)
    : CatalogueController<ServiceRow, ServiceDetail, ServiceInput>(services)
{
    [HttpPut("{id:int}/therapists"), Authorize(Roles = Access.Admin)]
    public async Task<IActionResult> SetTherapists(int id, TherapistIdsRequest request, CancellationToken ct)
    {
        await Items.Get(TenantId, id, ct);
        await catalogue.SetServiceTherapists(TenantId, id, request.TherapistIds, ct);
        return NoContent();
    }
}

[Route("api/rooms"), Authorize(Roles = Access.FrontDesk)]
public sealed class RoomsController(CrudService<RoomRow, RoomDetail, RoomInput> rooms, ICatalogueRepository catalogue)
    : CatalogueController<RoomRow, RoomDetail, RoomInput>(rooms)
{
    [HttpPatch("{id:int}/status"), Authorize(Roles = Access.Admin)]
    public async Task<IActionResult> SetStatus(int id, RoomStatusRequest request, CancellationToken ct)
    {
        await Items.Get(TenantId, id, ct);
        await catalogue.SetRoomStatus(TenantId, id, request.Status, ct);
        return NoContent();
    }

    [HttpPut("{id:int}/services"), Authorize(Roles = Access.Admin)]
    public async Task<IActionResult> SetServices(int id, ServiceIdsRequest request, CancellationToken ct)
    {
        await Items.Get(TenantId, id, ct);
        await catalogue.SetRoomServices(TenantId, id, request.ServiceIds, ct);
        return NoContent();
    }
}

[Route("api/therapists"), Authorize(Roles = Access.Staff)]
public sealed class TherapistsController(
    CrudService<TherapistRow, TherapistDetail, TherapistInput> therapists, ICatalogueRepository catalogue)
    : CatalogueController<TherapistRow, TherapistDetail, TherapistInput>(therapists)
{
    [Authorize(Roles = Access.FrontDesk)]
    public override Task<Page<TherapistRow>> List([FromQuery] PageRequest query, CancellationToken ct) => base.List(query, ct);

    public override Task<TherapistDetail> Get(int id, CancellationToken ct) => Visible(id, ct);

    [HttpPut("{id:int}/services"), Authorize(Roles = Access.Admin)]
    public async Task<IActionResult> SetServices(int id, ServiceIdsRequest request, CancellationToken ct)
    {
        await Items.Get(TenantId, id, ct);
        await catalogue.SetTherapistServices(TenantId, id, request.ServiceIds, ct);
        return NoContent();
    }

    [HttpGet("{id:int}/schedule")]
    public async Task<TherapistSchedule> Schedule(int id, CancellationToken ct)
    {
        await Visible(id, ct);
        return await catalogue.Schedule(TenantId, id, ct);
    }

    [HttpPut("{id:int}/schedule"), Authorize(Roles = Access.Admin)]
    public async Task<IActionResult> SaveSchedule(int id, ScheduleInput schedule, CancellationToken ct)
    {
        await Items.Get(TenantId, id, ct);
        if (WeeklySchedule.FindProblem([.. schedule.Shifts], [.. schedule.Breaks]) is { } problem)
            throw new AppException(ErrorKind.Rule, "schedule.invalid", problem);
        await catalogue.SaveSchedule(TenantId, id, schedule, ct);
        return NoContent();
    }

    [HttpPost("{id:int}/time-off"), Authorize(Roles = Access.Admin)]
    public async Task<IActionResult> AddTimeOff(int id, TimeOffInput timeOff, CancellationToken ct)
    {
        await Items.Get(TenantId, id, ct);
        var timeOffId = await catalogue.AddTimeOff(TenantId, id, timeOff, ct);
        return Created($"{Request.Path}/{timeOffId}", new { id = timeOffId });
    }

    [HttpDelete("{id:int}/time-off/{timeOffId:int}"), Authorize(Roles = Access.Admin)]
    public async Task<IActionResult> RemoveTimeOff(int id, int timeOffId, CancellationToken ct)
    {
        if (!await catalogue.RemoveTimeOff(TenantId, id, timeOffId, ct)) throw AppException.NotFound();
        return NoContent();
    }

    /// <summary>A therapist sees only their own profile; anyone else's looks as if it does not exist.</summary>
    private async Task<TherapistDetail> Visible(int id, CancellationToken ct)
    {
        var therapist = await Items.Get(TenantId, id, ct);
        return User.IsInRole(Roles.Therapist) && therapist.UserId != User.UserId()
            ? throw AppException.NotFound()
            : therapist;
    }
}

[ApiController]
[Route("api/guests"), Authorize(Roles = Access.FrontDesk)]
public sealed class GuestsController(CrudService<GuestRow, GuestDetail, GuestInput> guests) : ControllerBase
{
    [HttpGet]
    public Task<Page<GuestRow>> List([FromQuery] PageRequest query, CancellationToken ct) =>
        guests.List(User.TenantId(), query, ct);

    [HttpGet("{id:int}")]
    public Task<GuestDetail> Get(int id, CancellationToken ct) => guests.Get(User.TenantId(), id, ct);

    [HttpPost]
    public async Task<IActionResult> Create(GuestInput input, CancellationToken ct)
    {
        var id = await guests.Create(User.TenantId(), input, ct);
        return Created($"/api/guests/{id}", new { id });
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, GuestInput input, CancellationToken ct)
    {
        await guests.Update(User.TenantId(), id, input, ct);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await guests.Delete(User.TenantId(), id, ct);
        return NoContent();
    }
}

[ApiController]
public sealed class LookupsController(ICatalogueRepository catalogue) : ControllerBase
{
    [HttpGet("api/service-categories"), Authorize(Roles = Access.FrontDesk)]
    public Task<IReadOnlyList<Lookup>> Categories(CancellationToken ct) =>
        catalogue.Lookups(User.TenantId(), LookupKind.ServiceCategory, ct);

    [HttpPost("api/service-categories"), Authorize(Roles = Access.Admin)]
    public Task<IActionResult> AddCategory(NameRequest request, CancellationToken ct) =>
        Add(LookupKind.ServiceCategory, request, ct);

    [HttpGet("api/room-types"), Authorize(Roles = Access.FrontDesk)]
    public Task<IReadOnlyList<Lookup>> RoomTypes(CancellationToken ct) =>
        catalogue.Lookups(User.TenantId(), LookupKind.RoomType, ct);

    [HttpPost("api/room-types"), Authorize(Roles = Access.Admin)]
    public Task<IActionResult> AddRoomType(NameRequest request, CancellationToken ct) => Add(LookupKind.RoomType, request, ct);

    private async Task<IActionResult> Add(LookupKind kind, NameRequest request, CancellationToken ct)
    {
        var id = await catalogue.AddLookup(User.TenantId(), kind, request.Name.Trim(), ct);
        return Created($"{Request.Path}/{id}", new { id });
    }
}
