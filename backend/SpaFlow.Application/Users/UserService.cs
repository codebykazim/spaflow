using FluentValidation;
using Microsoft.AspNetCore.Identity;
using SpaFlow.Application.Abstractions;
using SpaFlow.Application.Auth;
using SpaFlow.Domain;

namespace SpaFlow.Application.Users;

public sealed record CreateUserRequest(string Email, string FirstName, string LastName, string Role);

public sealed record UpdateUserRequest(string FirstName, string LastName, string Role);

public sealed record UserStatusRequest(bool IsActive);

public sealed record CreatedUser(UserSummary User, string TemporaryPassword);

public sealed record TemporaryPassword(string Password);

public sealed class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(254);
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(80);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Role).Must(Roles.Staff.Contains).WithMessage("Choose a staff role.");
    }
}

public sealed class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserRequestValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(80);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Role).Must(Roles.Staff.Contains).WithMessage("Choose a staff role.");
    }
}

public sealed class UserService(
    IUserRepository users, IAuthRepository auth, IAuditLog audit, IPasswordHasher<object> hasher, TimeProvider clock)
{
    public Task<Page<UserSummary>> List(int tenantId, PageRequest page, CancellationToken ct) =>
        users.List(tenantId, page, ct);

    public async Task<CreatedUser> Create(int tenantId, int actorId, CreateUserRequest request, CancellationToken ct)
    {
        var password = Passwords.Temporary();
        var user = new NewUser(request.Email.Trim(), hasher.HashPassword(new object(), password),
            request.FirstName.Trim(), request.LastName.Trim(), request.Role);

        var id = await users.Create(tenantId, user, ct)
            ?? throw new AppException(ErrorKind.Conflict, "user.email_taken", "That email is already in use.");

        await audit.Write(tenantId, actorId, "user.created", "User", id, ct);
        return new CreatedUser(new UserSummary(id, user.Email, user.FirstName, user.LastName, user.Role, true), password);
    }

    public async Task Update(int tenantId, int actorId, int userId, UpdateUserRequest request, CancellationToken ct)
    {
        var user = await Require(tenantId, userId, ct);
        if (userId == actorId && user.Role != request.Role)
            throw OwnAccount("You cannot change your own role.");

        await users.Update(tenantId, userId, request.FirstName.Trim(), request.LastName.Trim(), request.Role, ct);
        await audit.Write(tenantId, actorId, "user.updated", "User", userId, ct);
    }

    public async Task SetActive(int tenantId, int actorId, int userId, bool isActive, CancellationToken ct)
    {
        await Require(tenantId, userId, ct);
        // Admins cannot deactivate themselves, so a tenant always keeps an active admin.
        if (userId == actorId)
            throw OwnAccount("You cannot change your own status.");

        await users.SetActive(tenantId, userId, isActive, ct);
        await audit.Write(tenantId, actorId, isActive ? "user.activated" : "user.deactivated", "User", userId, ct);
    }

    public async Task<TemporaryPassword> ResetPassword(int tenantId, int actorId, int userId, CancellationToken ct)
    {
        await Require(tenantId, userId, ct);
        if (userId == actorId)
            throw OwnAccount("Use Change password for your own account.");

        var password = Passwords.Temporary();
        await auth.ChangePassword(userId, hasher.HashPassword(new object(), password), mustChange: true,
            clock.GetUtcNow().UtcDateTime, ct);
        await audit.Write(tenantId, actorId, "user.password_reset", "User", userId, ct);
        return new TemporaryPassword(password);
    }

    private async Task<UserSummary> Require(int tenantId, int userId, CancellationToken ct) =>
        await users.Find(tenantId, userId, ct) ?? throw AppException.NotFound();

    private static AppException OwnAccount(string message) => new(ErrorKind.Rule, "user.own_account", message);
}
