using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hollow.Server.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class Attachments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_attachments_messages_message_id",
                table: "attachments");

            migrationBuilder.AlterColumn<Guid>(
                name: "message_id",
                table: "attachments",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<int>(
                name: "height",
                table: "attachments",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "position",
                table: "attachments",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "uploader_id",
                table: "attachments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<int>(
                name: "width",
                table: "attachments",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_attachments_uploader_id",
                table: "attachments",
                column: "uploader_id");

            migrationBuilder.AddForeignKey(
                name: "fk_attachments_messages_message_id",
                table: "attachments",
                column: "message_id",
                principalTable: "messages",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "fk_attachments_users_uploader_id",
                table: "attachments",
                column: "uploader_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_attachments_messages_message_id",
                table: "attachments");

            migrationBuilder.DropForeignKey(
                name: "fk_attachments_users_uploader_id",
                table: "attachments");

            migrationBuilder.DropIndex(
                name: "ix_attachments_uploader_id",
                table: "attachments");

            migrationBuilder.DropColumn(
                name: "height",
                table: "attachments");

            migrationBuilder.DropColumn(
                name: "position",
                table: "attachments");

            migrationBuilder.DropColumn(
                name: "uploader_id",
                table: "attachments");

            migrationBuilder.DropColumn(
                name: "width",
                table: "attachments");

            migrationBuilder.AlterColumn<Guid>(
                name: "message_id",
                table: "attachments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "fk_attachments_messages_message_id",
                table: "attachments",
                column: "message_id",
                principalTable: "messages",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
