using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HousingApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Phase2SupplyAndRestChat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CreatedByUserId",
                table: "conversations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Title",
                table: "conversations",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_conversations_CreatedByUserId",
                table: "conversations",
                column: "CreatedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_conversations_users_CreatedByUserId",
                table: "conversations",
                column: "CreatedByUserId",
                principalTable: "users",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.Sql("""
                UPDATE supply_items
                SET "Name" = 'Small Trash Bags',
                    "Description" = 'Small wastebasket trash bags',
                    "DefaultMaximumQuantity" = 2,
                    "IsActive" = TRUE
                WHERE "Id" = '55555555-5555-5555-5555-555555555502';

                INSERT INTO supply_items ("Id", "Name", "Description", "IsActive", "DefaultMaximumQuantity")
                SELECT '55555555-5555-5555-5555-555555555503', 'Large Trash Bags', 'Large kitchen trash bags', TRUE, 1
                WHERE EXISTS (
                    SELECT 1 FROM supply_items
                    WHERE "Id" = '55555555-5555-5555-5555-555555555502')
                ON CONFLICT ("Id") DO UPDATE SET
                    "Name" = EXCLUDED."Name",
                    "Description" = EXCLUDED."Description",
                    "IsActive" = EXCLUDED."IsActive",
                    "DefaultMaximumQuantity" = EXCLUDED."DefaultMaximumQuantity";

                UPDATE conversations
                SET "Title" = 'North A Community',
                    "CreatedByUserId" = '11111111-1111-1111-1111-111111111103'
                WHERE "Id" = '99999999-9999-9999-9999-999999999901'
                  AND EXISTS (
                      SELECT 1 FROM users
                      WHERE "Id" = '11111111-1111-1111-1111-111111111103');

                UPDATE conversations
                SET "Title" = 'Student One and RA North A',
                    "CreatedByUserId" = '11111111-1111-1111-1111-111111111103'
                WHERE "Id" = '99999999-9999-9999-9999-999999999902'
                  AND EXISTS (
                      SELECT 1 FROM users
                      WHERE "Id" = '11111111-1111-1111-1111-111111111103');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE supply_items
                SET "Name" = 'Trash Bags',
                    "Description" = 'Standard kitchen trash bags',
                    "DefaultMaximumQuantity" = 1
                WHERE "Id" = '55555555-5555-5555-5555-555555555502';

                UPDATE supply_items
                SET "IsActive" = FALSE
                WHERE "Id" = '55555555-5555-5555-5555-555555555503';
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_conversations_users_CreatedByUserId",
                table: "conversations");

            migrationBuilder.DropIndex(
                name: "IX_conversations_CreatedByUserId",
                table: "conversations");

            migrationBuilder.DropColumn(
                name: "CreatedByUserId",
                table: "conversations");

            migrationBuilder.DropColumn(
                name: "Title",
                table: "conversations");
        }
    }
}
