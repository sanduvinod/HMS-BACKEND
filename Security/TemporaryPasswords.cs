using System;
using System.Security.Cryptography;

namespace HMS.Application.Security;

public static class TemporaryPasswords
{
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    public static string New()
    {
        Span<char> chars = stackalloc char[14];
        var n = 0;
        for (var i = 0; i < 12; i++)
        {
            if (i is 4 or 8) chars[n++] = '-';
            chars[n++] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        }
        return new string(chars);
    }
}
