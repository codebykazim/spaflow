using System.Security.Cryptography;
using FluentValidation;

namespace SpaFlow.Application.Auth;

public sealed record LoginRequest(string Email, string Password);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public static class Passwords
{
    public const int MinimumLength = 12;

    // No look-alike characters, because an admin reads this to a colleague.
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";

    public static string Temporary() => RandomNumberGenerator.GetString(Alphabet, 16);
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(254);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
    }
}

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty().MaximumLength(128);
        RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(Passwords.MinimumLength).MaximumLength(128)
            .NotEqual(x => x.CurrentPassword).WithMessage("Choose a password you have not just used.");
    }
}
