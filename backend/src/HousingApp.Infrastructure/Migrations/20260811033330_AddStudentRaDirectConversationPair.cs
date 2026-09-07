using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HousingApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddStudentRaDirectConversationPair : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DirectRaId",
                table: "conversations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DirectStudentId",
                table: "conversations",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_conversations_DirectRaId",
                table: "conversations",
                column: "DirectRaId");

            migrationBuilder.CreateIndex(
                name: "IX_conversations_DirectStudentId_DirectRaId",
                table: "conversations",
                columns: new[] { "DirectStudentId", "DirectRaId" },
                unique: true,
                filter: "\"DirectStudentId\" IS NOT NULL AND \"DirectRaId\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_conversations_users_DirectRaId",
                table: "conversations",
                column: "DirectRaId",
                principalTable: "users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_conversations_users_DirectStudentId",
                table: "conversations",
                column: "DirectStudentId",
                principalTable: "users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_conversations_users_DirectRaId",
                table: "conversations");

            migrationBuilder.DropForeignKey(
                name: "FK_conversations_users_DirectStudentId",
                table: "conversations");

            migrationBuilder.DropIndex(
                name: "IX_conversations_DirectRaId",
                table: "conversations");

            migrationBuilder.DropIndex(
                name: "IX_conversations_DirectStudentId_DirectRaId",
                table: "conversations");

            migrationBuilder.DropColumn(
                name: "DirectRaId",
                table: "conversations");

            migrationBuilder.DropColumn(
                name: "DirectStudentId",
                table: "conversations");
        }
    }
}
