using System.Text;
using HMS.Infrastructure.Persistence;
using HMS.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace HMS.Tests;

[Collection("api")]
public sealed class UsernameIndexTests
{
    private readonly TestEnvironment _env;
    public UsernameIndexTests(TestEnvironment env) => _env = env;

    private static AppDbContext Context(string connectionString) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options, new NoUser());

    private static async Task<object?> ScalarAsync(string connectionString, string sql, params (string, object)[] args)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, value);
        return await cmd.ExecuteScalarAsync();
    }

    [Fact]
    public async Task Lookup_indexes_exist_and_the_username_one_is_unique()
    {
        Assert.Equal(true, await ScalarAsync(_env.ConnectionString,
            "SELECT indisunique FROM pg_index i JOIN pg_class c ON c.oid = i.indexrelid WHERE c.relname = 'IX_Users_Username_lower' AND i.indisvalid"));
        Assert.Equal(false, await ScalarAsync(_env.ConnectionString,
            "SELECT indisunique FROM pg_index i JOIN pg_class c ON c.oid = i.indexrelid WHERE c.relname = 'IX_Users_Email_lower' AND i.indisvalid"));
    }

    [Fact]
    public async Task Database_refuses_a_user_name_that_differs_only_by_case()
    {
        var ex = await Assert.ThrowsAsync<PostgresException>(() => ScalarAsync(_env.ConnectionString,
            "UPDATE \"Users\" SET \"Username\" = upper(@name) WHERE \"Id\" = @id",
            ("name", _env.A.AdminUsername), ("id", _env.B.AdminUserId)));
        Assert.Equal("23505", ex.SqlState);
        Assert.Equal("IX_Users_Username_lower", ex.ConstraintName);
    }

    [Fact]
    public void Sign_in_queries_compare_lower_of_the_column_so_the_index_applies()
    {
        using var context = Context("Host=localhost;Database=model_only");
        var login = "someone";
        var sql = context.Users.IgnoreQueryFilters().Where(u => !u.IsDeleted && u.Username.ToLower() == login).ToQueryString();
        Assert.Contains("lower(u.\"Username\")", sql);
        var reset = context.Users.IgnoreQueryFilters().Where(u => u.Email != null && u.Email.ToLower() == login).ToQueryString();
        Assert.Contains("lower(u.\"Email\")", reset);
    }

    [Fact]
    public async Task Planner_can_use_the_index_for_the_sign_in_lookup()
    {
        await using var conn = new NpgsqlConnection(_env.ConnectionString);
        await conn.OpenAsync();
        await using (var off = new NpgsqlCommand("SET enable_seqscan = off", conn)) await off.ExecuteNonQueryAsync();
        await using var cmd = new NpgsqlCommand("EXPLAIN SELECT \"Id\" FROM \"Users\" WHERE lower(\"Username\") = 'someone'", conn);
        var plan = new StringBuilder();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync()) plan.AppendLine(reader.GetString(0));
        Assert.Contains("IX_Users_Username_lower", plan.ToString());
    }
}
