using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventServiceApi.Migrations;

/// <inheritdoc />
public partial class _20270101114427_AddUsersAndBookingsUser : Migration
{
    // Служебный пользователь, которому назначаются брони,
    // созданные до появления таблицы Users.
    private static readonly Guid LegacyUserId = new("11111111-1111-1111-1111-111111111111");

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // 1) Сначала создаём таблицу пользователей.
        migrationBuilder.CreateTable(
            name: "Users",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Login = table.Column<string>(type: "text", nullable: false),
                PasswordHash = table.Column<string>(type: "text", nullable: false),
                Role = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Users", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Users_Login",
            table: "Users",
            column: "Login",
            unique: true);

        // 2) UserId добавляем как nullable — старые строки получат NULL,
        //    а не Guid.Empty, иначе FK не построится.
        migrationBuilder.AddColumn<Guid>(
            name: "UserId",
            table: "Bookings",
            type: "uuid",
            nullable: true);

        // 3) Если в Bookings есть «бесхозные» строки, создаём служебного
        //    пользователя и назначаем его владельцем этих броней.
        //    Пароль-заглушка '!' не пройдёт PasswordHasher.Verify.
        migrationBuilder.Sql($@"
            INSERT INTO ""Users"" (""Id"", ""Login"", ""PasswordHash"", ""Role"")
            SELECT '{LegacyUserId}', '__legacy__', '!', 0
            WHERE EXISTS (SELECT 1 FROM ""Bookings"" WHERE ""UserId"" IS NULL)
            ON CONFLICT DO NOTHING;");

        migrationBuilder.Sql($@"
            UPDATE ""Bookings""
            SET ""UserId"" = '{LegacyUserId}'
            WHERE ""UserId"" IS NULL;");

        // 4) Теперь NULL-значений нет — переводим колонку в NOT NULL.
        migrationBuilder.AlterColumn<Guid>(
            name: "UserId",
            table: "Bookings",
            type: "uuid",
            nullable: false,
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldNullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Bookings_UserId",
            table: "Bookings",
            column: "UserId");

        migrationBuilder.AddForeignKey(
            name: "FK_Bookings_Users_UserId",
            table: "Bookings",
            column: "UserId",
            principalTable: "Users",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Bookings_Users_UserId",
            table: "Bookings");

        migrationBuilder.DropTable(
            name: "Users");

        migrationBuilder.DropIndex(
            name: "IX_Bookings_UserId",
            table: "Bookings");

        migrationBuilder.DropColumn(
            name: "UserId",
            table: "Bookings");
    }
}