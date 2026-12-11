using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hollow.Server.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class Profiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "availability",
                table: "users",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "avatar_id",
                table: "users",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "status_emoji",
                table: "users",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "status_expires_at",
                table: "users",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "status_text",
                table: "users",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "avatar_id",
                table: "conversations",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_users_status_expires_at",
                table: "users",
                column: "status_expires_at",
                filter: "status_expires_at IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_users_status_expires_at",
                table: "users");

            migrationBuilder.DropColumn(
                name: "availability",
                table: "users");

            migrationBuilder.DropColumn(
                name: "avatar_id",
                table: "users");

            migrationBuilder.DropColumn(
                name: "status_emoji",
                table: "users");

            migrationBuilder.DropColumn(
                name: "status_expires_at",
                table: "users");

            migrationBuilder.DropColumn(
                name: "status_text",
                table: "users");

            migrationBuilder.DropColumn(
                name: "avatar_id",
                table: "conversations");
        }
    }
}
