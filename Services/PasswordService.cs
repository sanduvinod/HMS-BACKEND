using System;
using System.Security.Cryptography;
using HMS.Application.Common.Interfaces;

namespace HMS.Application.Services;

/// <summary>
/// PBKDF2-SHA256 password hashing. New hashes are "v2$iterations$salt$hash" so the work factor can be raised later;
/// older "salt.hash" values (50,000 iterations) still verify and are upgraded at the next successful sign-in.
/// </summary>
public class PasswordService : IPasswordService
{
    private const int SaltSize = 16;
    private const int KeySize = 32;
    public const int CurrentIterations = 600_000;
    private const int LegacyIterations = 50_000;
    private const int MaximumIterations = 5_000_000;
    private static readonly HashAlgorithmName Algorithm = HashAlgorithmName.SHA256;

    public string HashPassword(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, CurrentIterations, Algorithm, KeySize);
        return $"v2${CurrentIterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public bool VerifyPassword(string password, string hashedPassword)
    {
        try
        {
            if (!TryParse(hashedPassword, out var iterations, out var salt, out var hash)) return false;
            byte[] test = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, Algorithm, hash.Length);
            return CryptographicOperations.FixedTimeEquals(hash, test);
        }
        catch
        {
            return false;
        }
    }

    public bool NeedsRehash(string hashedPassword) =>
        !TryParse(hashedPassword, out var iterations, out _, out _) || iterations < CurrentIterations;

    private static bool TryParse(string? stored, out int iterations, out byte[] salt, out byte[] hash)
    {
        iterations = 0; salt = Array.Empty<byte>(); hash = Array.Empty<byte>();
        if (string.IsNullOrEmpty(stored)) return false;
        try
        {
            if (stored.StartsWith("v2$", StringComparison.Ordinal))
            {
                var p = stored.Split('$');
                if (p.Length != 4 || !int.TryParse(p[1], out iterations) || iterations < LegacyIterations || iterations > MaximumIterations) return false;
                salt = Convert.FromBase64String(p[2]);
                hash = Convert.FromBase64String(p[3]);
                return salt.Length >= 8 && hash.Length == KeySize;
            }
            var parts = stored.Split('.', 2);
            if (parts.Length != 2) return false;
            iterations = LegacyIterations;
            salt = Convert.FromBase64String(parts[0]);
            hash = Convert.FromBase64String(parts[1]);
            return hash.Length == KeySize;
        }
        catch { return false; }
    }
}
