using EventServiceApi.IntegrationTests.TestHelpers;

using Microsoft.EntityFrameworkCore;

namespace EventServiceApi.IntegrationTests;

/// <summary>
/// Тесты, проверяющие, что миграции реально создали ожидаемую схему в PostgreSQL.
/// </summary>
public class SchemaTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task Schema_HasForeignKeyFromBookingsToEvents_WithCascadeDelete()
    {
        var connection = Context.Database.GetDbConnection();
        await connection.OpenAsync();
        try
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
                SELECT COUNT(*)
                FROM information_schema.referential_constraints
                WHERE constraint_name = 'FK_Bookings_Events_EventId'
                  AND delete_rule = 'CASCADE'";
            var result = await cmd.ExecuteScalarAsync();

            Assert.True(Convert.ToInt64(result) == 1,
                "Ожидался FK FK_Bookings_Events_EventId с ON DELETE CASCADE, но он не найден.");
        }
        finally
        {
            await connection.CloseAsync();
        }
    }

    [Fact]
    public async Task Schema_HasIndexOnBookingsEventId()
    {
        var connection = Context.Database.GetDbConnection();
        await connection.OpenAsync();
        try
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
                SELECT COUNT(*)
                FROM pg_indexes
                WHERE tablename = 'Bookings'
                  AND indexname = 'IX_Bookings_EventId'";
            var result = await cmd.ExecuteScalarAsync();

            Assert.True(Convert.ToInt64(result) == 1,
                "Ожидался индекс IX_Bookings_EventId, но он не найден.");
        }
        finally
        {
            await connection.CloseAsync();
        }
    }

    [Fact]
    public async Task Schema_HasUniqueIndexOnUsersLogin()
    {
        var connection = Context.Database.GetDbConnection();
        await connection.OpenAsync();
        try
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
            SELECT COUNT(*) FROM pg_indexes
            WHERE tablename = 'Users'
              AND indexname = 'IX_Users_Login'
              AND indexdef ILIKE '%UNIQUE%'";
            var result = await cmd.ExecuteScalarAsync();
            Assert.True(Convert.ToInt64(result) == 1,
                "Ожидался UNIQUE-индекс IX_Users_Login.");
        }
        finally { await connection.CloseAsync(); }
    }

    [Fact]
    public async Task Schema_HasForeignKeyFromBookingsToUsers()
    {
        var connection = Context.Database.GetDbConnection();
        await connection.OpenAsync();
        try
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
            SELECT COUNT(*) FROM information_schema.referential_constraints
            WHERE constraint_name = 'FK_Bookings_Users_UserId'";
            var result = await cmd.ExecuteScalarAsync();
            Assert.True(Convert.ToInt64(result) == 1,
                "Ожидался FK FK_Bookings_Users_UserId.");
        }
        finally { await connection.CloseAsync(); }
    }
}