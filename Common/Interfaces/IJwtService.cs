using HMS.Domain.Entities;

namespace HMS.Application.Common.Interfaces;

public interface IJwtService
{
    string GenerateToken(User user, long? sessionStartUnix = null);
    TimeSpan MaxSession { get; }
}
