using PlayStationHub.Application.Common;

namespace PlayStationHub.Application.Security;

public static class PasswordPolicy
{
    public const int MinimumLength = 8;
    public const int MaximumLength = 128;

    public static void EnsureValid(string? password, string field)
    {
        if (string.IsNullOrEmpty(password) || password.Length < MinimumLength)
        {
            throw new RequestValidationException(field, $"A senha deve ter pelo menos {MinimumLength} caracteres.");
        }

        if (password.Length > MaximumLength)
        {
            throw new RequestValidationException(field, $"A senha deve ter no máximo {MaximumLength} caracteres.");
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            throw new RequestValidationException(field, "A senha não pode conter apenas espaços.");
        }
    }
}
