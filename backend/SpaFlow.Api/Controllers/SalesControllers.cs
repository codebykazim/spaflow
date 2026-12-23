using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SpaFlow.Api.Auth;
using SpaFlow.Application.Abstractions;
using SpaFlow.Application.Sales;
using SpaFlow.Domain;

namespace SpaFlow.Api.Controllers;

[ApiController]
[Route("api"), Authorize(Roles = Access.FrontDesk)]
public sealed class PlansController(IMoneyRepository money, SalesService sales) : ControllerBase
{
    [HttpGet("membership-plans")]
    public Task<IReadOnlyList<MembershipPlan>> Plans(CancellationToken ct) => money.Plans(User.TenantId(), ct);

    [HttpPost("membership-plans"), Authorize(Roles = Access.Admin)]
    public async Task<IActionResult> AddPlan(MembershipPlanInput input, CancellationToken ct) =>
        Saved(await money.SavePlan(User.TenantId(), null, input, ct));

    [HttpPut("membership-plans/{id:int}"), Authorize(Roles = Access.Admin)]
    public async Task<IActionResult> UpdatePlan(int id, MembershipPlanInput input, CancellationToken ct) =>
        await money.SavePlan(User.TenantId(), id, input, ct) is null ? throw AppException.NotFound() : NoContent();

    [HttpGet("packages")]
    public Task<IReadOnlyList<Package>> Packages(CancellationToken ct) => money.Packages(User.TenantId(), ct);

    [HttpPost("packages"), Authorize(Roles = Access.Admin)]
    public async Task<IActionResult> AddPackage(PackageInput input, CancellationToken ct) =>
        Saved(await money.SavePackage(User.TenantId(), null, input, ct));

    [HttpPut("packages/{id:int}"), Authorize(Roles = Access.Admin)]
    public async Task<IActionResult> UpdatePackage(int id, PackageInput input, CancellationToken ct) =>
        await money.SavePackage(User.TenantId(), id, input, ct) is null ? throw AppException.NotFound() : NoContent();

    [HttpGet("guests/{id:int}/memberships")]
    public async Task<IReadOnlyList<GuestMembershipView>> GuestMemberships(int id, CancellationToken ct)
    {
        await RequireGuest(id, ct);
        return await money.GuestMemberships(User.TenantId(), id, await sales.Today(User.TenantId(), ct), ct);
    }

    [HttpGet("guests/{id:int}/packages")]
    public async Task<IReadOnlyList<GuestPackageView>> GuestPackages(int id, CancellationToken ct)
    {
        await RequireGuest(id, ct);
        return await money.GuestPackages(User.TenantId(), id, await sales.Today(User.TenantId(), ct), ct);
    }

    private async Task RequireGuest(int id, CancellationToken ct)
    {
        if (!await money.GuestExists(User.TenantId(), id, ct)) throw AppException.NotFound();
    }

    private CreatedResult Saved(int? id) => Created($"{Request.Path}/{id}", new { id });
}

[ApiController]
[Route("api/transactions"), Authorize(Roles = Access.FrontDesk)]
public sealed class TransactionsController(SalesService sales, IMoneyRepository money) : ControllerBase
{
    private string Role => User.FindFirst(ClaimNames.Role)!.Value;

    [HttpPost("quote")]
    public Task<Quote> Quote(SaleRequest request, CancellationToken ct) => sales.Quote(User.TenantId(), Role, request, ct);

    [HttpGet]
    public Task<Page<SaleSummary>> List([FromQuery] PageRequest query, CancellationToken ct) =>
        money.Sales(User.TenantId(), query, ct);

    [HttpPost]
    public async Task<IActionResult> Create(SaleRequest request, CancellationToken ct)
    {
        var id = await sales.Create(User.TenantId(), User.UserId(), Role, request, ct);
        return Created($"/api/transactions/{id}", new { id });
    }

    [HttpGet("{id:int}"), HttpGet("{id:int}/receipt")]
    public Task<SaleDetail> Get(int id, CancellationToken ct) => sales.Get(User.TenantId(), id, ct);

    [HttpPost("{id:int}/pay")]
    public async Task<ActionResult<SaleDetail>> Pay(
        int id, PayRequest request, [FromHeader(Name = "Idempotency-Key")] string key, CancellationToken ct)
    {
        if (key.Length > 64) return ValidationProblem("The Idempotency-Key is too long.");
        return await sales.Pay(User.TenantId(), User.UserId(), id, key, request, ct);
    }

    [HttpPost("{id:int}/cancel")]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        await sales.Cancel(User.TenantId(), User.UserId(), id, ct);
        return NoContent();
    }

    [HttpPost("{id:int}/refund"), Authorize(Roles = Access.Admin)]
    public async Task<IActionResult> Refund(int id, CancellationToken ct)
    {
        await sales.Refund(User.TenantId(), User.UserId(), id, ct);
        return NoContent();
    }
}
