using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hollow.Server.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AvatarColor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "avatar_color",
                table: "users",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Existing users get the colors in turn, in the order they registered (IDs are UUIDv7).
            migrationBuilder.Sql(
                """
                UPDATE users SET avatar_color = numbered.color
                FROM (SELECT id, (row_number() OVER (ORDER BY id) - 1) % 8 + 1 AS color FROM users) AS numbered
                WHERE users.id = numbered.id;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "avatar_color",
                table: "users");
        }
    }
}
