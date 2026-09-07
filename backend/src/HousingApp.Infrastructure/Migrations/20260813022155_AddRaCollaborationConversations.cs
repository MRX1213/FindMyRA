using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HousingApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddRaCollaborationConversations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DirectRaOneId",
                table: "conversations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DirectRaTwoId",
                table: "conversations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ResidenceHallId",
                table: "conversations",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_conversations_DirectRaOneId_DirectRaTwoId",
                table: "conversations",
                columns: new[] { "DirectRaOneId", "DirectRaTwoId" },
                unique: true,
                filter: "\"DirectRaOneId\" IS NOT NULL AND \"DirectRaTwoId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_conversations_DirectRaTwoId",
                table: "conversations",
                column: "DirectRaTwoId");

            migrationBuilder.CreateIndex(
                name: "IX_conversations_ResidenceHallId",
                table: "conversations",
                column: "ResidenceHallId");

            migrationBuilder.AddForeignKey(
                name: "FK_conversations_residence_halls_ResidenceHallId",
                table: "conversations",
                column: "ResidenceHallId",
                principalTable: "residence_halls",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_conversations_users_DirectRaOneId",
                table: "conversations",
                column: "DirectRaOneId",
                principalTable: "users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_conversations_users_DirectRaTwoId",
                table: "conversations",
                column: "DirectRaTwoId",
                principalTable: "users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_conversations_residence_halls_ResidenceHallId",
                table: "conversations");

            migrationBuilder.DropForeignKey(
                name: "FK_conversations_users_DirectRaOneId",
                table: "conversations");

            migrationBuilder.DropForeignKey(
                name: "FK_conversations_users_DirectRaTwoId",
                table: "conversations");

            migrationBuilder.DropIndex(
                name: "IX_conversations_DirectRaOneId_DirectRaTwoId",
                table: "conversations");

            migrationBuilder.DropIndex(
                name: "IX_conversations_DirectRaTwoId",
                table: "conversations");

            migrationBuilder.DropIndex(
                name: "IX_conversations_ResidenceHallId",
                table: "conversations");

            migrationBuilder.DropColumn(
                name: "DirectRaOneId",
                table: "conversations");

            migrationBuilder.DropColumn(
                name: "DirectRaTwoId",
                table: "conversations");

            migrationBuilder.DropColumn(
                name: "ResidenceHallId",
                table: "conversations");
        }
    }
}
