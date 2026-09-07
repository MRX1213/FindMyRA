using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HousingApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class EnforceNormalizedRaDirectPair : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "CK_conversations_NormalizedRaDirectPair",
                table: "conversations",
                sql: "\"DirectRaOneId\" IS NULL AND \"DirectRaTwoId\" IS NULL OR \"DirectRaOneId\" IS NOT NULL AND \"DirectRaTwoId\" IS NOT NULL AND \"DirectRaOneId\" < \"DirectRaTwoId\"");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_conversations_NormalizedRaDirectPair",
                table: "conversations");
        }
    }
}
