using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Security;

public sealed class AccessAdministratorGuard
{
    private readonly IAppDbContext _db;

    public AccessAdministratorGuard(IAppDbContext db) => _db = db;

    public const string LastAdministratorCode = "LAST_ACCESS_ADMINISTRATOR";

    public async Task<T> RunAsync<T>(Guid hospitalId, Func<Task<T>> change, CancellationToken cancellationToken = default)
    {
        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM \"Hospitals\" WHERE \"Id\" = {hospitalId} FOR UPDATE", cancellationToken);

            var result = await change();
            await _db.SaveChangesAsync(cancellationToken);

            if (await CountAccessAdministratorsAsync(hospitalId, cancellationToken) == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                throw AppException.Conflict(LastAdministratorCode,
                    "This change would leave the hospital with no active user who can manage roles and users.");
            }

            await transaction.CommitAsync(cancellationToken);
            return result;
        });
    }

    public Task<int> CountAccessAdministratorsAsync(Guid hospitalId, CancellationToken cancellationToken = default)
    {
        var rolesManage = Permissions.RolesManage;
        var usersManage = Permissions.UsersManage;
        return _db.Users.IgnoreQueryFilters()
            .Where(u => u.HospitalId == hospitalId && u.IsActive && !u.IsDeleted && !u.IsPlatformAdmin)
            .Where(u => u.Roles.Any(ur => ur.HospitalId == hospitalId && ur.Role.IsActive && !ur.Role.IsDeleted
                        && ur.Role.Permissions.Any(rp => rp.Permission.IsActive && rp.Permission.Code == rolesManage)))
            .Where(u => u.Roles.Any(ur => ur.HospitalId == hospitalId && ur.Role.IsActive && !ur.Role.IsDeleted
                        && ur.Role.Permissions.Any(rp => rp.Permission.IsActive && rp.Permission.Code == usersManage)))
            .CountAsync(cancellationToken);
    }
}
