using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SpaFlow.Api.Auth;
using SpaFlow.Application.Abstractions;
using SpaFlow.Application.Appointments;
using SpaFlow.Application.Catalogue;

namespace SpaFlow.Api.Controllers;

internal static class CallerExtensions
{
    public static Caller Caller(this ControllerBase controller) => new(
        controller.User.TenantId(), controller.User.UserId(), controller.User.FindFirst(ClaimNames.Role)!.Value);
}

[ApiController]
[Route("api/appointments"), Authorize(Roles = Access.Staff)]
public sealed class AppointmentsController(AppointmentService appointments) : ControllerBase
{
    [HttpGet]
    public Task<Page<AppointmentView>> List([FromQuery] AppointmentQuery query, CancellationToken ct) =>
        appointments.List(this.Caller(), query, ct);

    [HttpGet("{id:int}")]
    public Task<AppointmentView> Get(int id, CancellationToken ct) => appointments.Get(this.Caller(), id, ct);

    [HttpGet("availability"), Authorize(Roles = Access.FrontDesk)]
    public Task<IReadOnlyList<SlotView>> Slots(
        int serviceId, DateOnly date, int? therapistId, int? ignoreAppointmentId, CancellationToken ct) =>
        appointments.Slots(User.TenantId(), serviceId, date, therapistId, ignoreAppointmentId, ct);

    [HttpPost, Authorize(Roles = Access.FrontDesk)]
    public async Task<IActionResult> Book(BookRequest request, CancellationToken ct)
    {
        var booked = await appointments.Book(this.Caller(), request, ct);
        return Created($"/api/appointments/{booked.Id}", booked);
    }

    [HttpPut("{id:int}"), Authorize(Roles = Access.FrontDesk)]
    public async Task<IActionResult> SetNotes(int id, NotesRequest request, CancellationToken ct)
    {
        await appointments.SetNotes(this.Caller(), id, request, ct);
        return NoContent();
    }

    [HttpPost("{id:int}/reschedule"), Authorize(Roles = Access.FrontDesk)]
    public async Task<IActionResult> Reschedule(int id, RescheduleRequest request, CancellationToken ct)
    {
        await appointments.Reschedule(this.Caller(), id, request, ct);
        return NoContent();
    }

    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> ChangeStatus(int id, StatusRequest request, CancellationToken ct)
    {
        await appointments.ChangeStatus(this.Caller(), id, request, ct);
        return NoContent();
    }

    [HttpDelete("{id:int}"), Authorize(Roles = Access.FrontDesk)]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        await appointments.Cancel(this.Caller(), id, ct);
        return NoContent();
    }

    [HttpGet("/api/guests/{id:int}/appointments"), Authorize(Roles = Access.FrontDesk)]
    public async Task<Page<AppointmentView>> ForGuest(
        int id, [FromServices] CrudService<GuestRow, GuestDetail, GuestInput> guests, CancellationToken ct)
    {
        await guests.Get(User.TenantId(), id, ct);
        return await appointments.List(this.Caller(), new AppointmentQuery(GuestId: id, PageSize: 200), ct);
    }

    [HttpGet("/api/therapists/{id:int}/appointments")]
    public async Task<Page<AppointmentView>> ForTherapist(
        int id, [FromServices] CrudService<TherapistRow, TherapistDetail, TherapistInput> therapists, CancellationToken ct)
    {
        var therapist = await therapists.Get(User.TenantId(), id, ct);
        if (User.IsInRole(SpaFlow.Domain.Roles.Therapist) && therapist.UserId != User.UserId())
            throw SpaFlow.Domain.AppException.NotFound();
        return await appointments.List(this.Caller(), new AppointmentQuery(TherapistId: id, PageSize: 200), ct);
    }
}
