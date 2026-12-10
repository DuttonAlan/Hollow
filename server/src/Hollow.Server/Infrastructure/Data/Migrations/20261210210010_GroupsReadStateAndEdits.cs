using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hollow.Server.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class GroupsReadStateAndEdits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "edited_at",
                table: "messages",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "owner_id",
                table: "conversations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "last_read_message_id",
                table: "conversation_members",
                type: "uuid",
                nullable: true);

            // Messages from before read state existed count as read.
            migrationBuilder.Sql(
                """
                UPDATE conversation_members AS cm
                SET last_read_message_id = (
                    SELECT m.id FROM messages AS m
                    WHERE m.conversation_id = cm.conversation_id
                    ORDER BY m.id DESC
                    LIMIT 1);
                """);

            migrationBuilder.CreateIndex(
                name: "ix_conversations_owner_id",
                table: "conversations",
                column: "owner_id");

            migrationBuilder.AddForeignKey(
                name: "fk_conversations_users_owner_id",
                table: "conversations",
                column: "owner_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_conversations_users_owner_id",
                table: "conversations");

            migrationBuilder.DropIndex(
                name: "ix_conversations_owner_id",
                table: "conversations");

            migrationBuilder.DropColumn(
                name: "edited_at",
                table: "messages");

            migrationBuilder.DropColumn(
                name: "owner_id",
                table: "conversations");

            migrationBuilder.DropColumn(
                name: "last_read_message_id",
                table: "conversation_members");
        }
    }
}
