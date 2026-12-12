namespace HMS.Application.Common.Interfaces;

public interface IPasswordService
{
    string HashPassword(string password);
    bool VerifyPassword(string password, string hashedPassword);
    /// <summary>True when the stored hash uses an older format or a lower work factor than the current one.</summary>
    bool NeedsRehash(string hashedPassword);
}
