using System;
using System.IO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using HMS.Application.Common.Interfaces;

namespace HMS.Infrastructure.Persistence;

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var apiPath = Path.Combine(Directory.GetCurrentDirectory(), "HMS.API");
        var targetDir = Directory.Exists(apiPath) ? apiPath : Directory.GetCurrentDirectory();

        var config = new ConfigurationBuilder()
            .SetBasePath(targetDir)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connection = Environment.GetEnvironmentVariable("HMS_MIGRATIONS_CONNECTION")
                         ?? DbInitializer.ResolveConnectionString(config);

        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options;
        return new AppDbContext(options, new NoCaller());
    }

    private sealed class NoCaller : ICurrentUserService
    {
        public Guid? UserId => null;
        public string? Username => null;
        public Guid? HospitalId => null;
        public bool IsPlatformAdmin => false;
        public bool Has(string permission) => false;
        public string? IpAddress => null;
    }
}
