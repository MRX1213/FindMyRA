using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HousingApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class EnforceRaGroupLimit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "LimitedRaCreatorUserId",
                table: "conversations",
                type: "uuid",
                nullable: true);

            migrationBuilder.Sql(
                """
                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT c."CreatedByUserId"
                        FROM conversations c
                        INNER JOIN users u ON u."Id" = c."CreatedByUserId"
                        WHERE c."IsActive" = TRUE
                          AND c."Type" = 'SectionGroup'
                          AND u."Role" = 'RA'
                        GROUP BY c."CreatedByUserId"
                        HAVING COUNT(*) > 1
                    ) THEN
                        RAISE EXCEPTION 'Cannot enforce the RA group limit: an RA already owns multiple active section groups.';
                    END IF;

                    UPDATE conversations c
                    SET "LimitedRaCreatorUserId" = c."CreatedByUserId"
                    FROM users u
                    WHERE u."Id" = c."CreatedByUserId"
                      AND u."Role" = 'RA'
                      AND c."Type" = 'SectionGroup'
                      AND c."IsActive" = TRUE;
                END $$;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_conversations_LimitedRaCreatorUserId",
                table: "conversations",
                column: "LimitedRaCreatorUserId",
                unique: true,
                filter: "\"LimitedRaCreatorUserId\" IS NOT NULL AND \"IsActive\" = TRUE");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_conversations_LimitedRaCreatorUserId",
                table: "conversations");

            migrationBuilder.DropColumn(
                name: "LimitedRaCreatorUserId",
                table: "conversations");
        }
    }
}
