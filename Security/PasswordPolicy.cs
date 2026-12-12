using System;
using System.Linq;

namespace HMS.Application.Security;

public static class PasswordPolicy
{
    public const int MinimumLength = 10;
    public const int MaximumLength = 128;
    public const string Summary = "Use 10 or more characters with an upper-case letter, a lower-case letter and a number.";

    private static readonly string[] Common =
    {
        "password", "password1", "password12", "password123", "passw0rd123", "p@ssw0rd123", "qwerty1234", "qwerty12345", "1234567890", "12345678910",
        "welcome123", "welcome1234", "admin12345", "admin@123", "admin@1234", "superadmin@123", "letmein1234", "iloveyou123", "changeme123",
        "hospital123", "hospital@123", "hospital1234", "abcd123456", "abc1234567", "123456789a", "a123456789",
    };

    public static string? Check(string? password, params string?[] personal)
    {
        if (string.IsNullOrEmpty(password) || password.Length < MinimumLength) return $"Password must be at least {MinimumLength} characters long. {Summary}";
        if (password.Length > MaximumLength) return $"Password must be at most {MaximumLength} characters long.";
        if (!password.Any(char.IsUpper) || !password.Any(char.IsLower) || !password.Any(char.IsDigit)) return Summary;
        var plain = new string(password.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        if (Common.Any(c => plain == new string(c.Where(char.IsLetterOrDigit).ToArray()))) return "That password is too common. Choose something harder to guess.";
        foreach (var p in personal)
            if (!string.IsNullOrWhiteSpace(p) && p.Trim().Length >= 3 && password.Contains(p.Trim(), StringComparison.OrdinalIgnoreCase))
                return "Password must not contain your username or email.";
        return null;
    }
}
