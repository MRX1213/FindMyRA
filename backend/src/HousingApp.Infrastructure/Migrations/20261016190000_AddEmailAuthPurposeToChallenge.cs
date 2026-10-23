using HousingApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HousingApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(HousingDbContext))]
    [Migration("20261016190000_AddEmailAuthPurposeToChallenge")]
    public partial class AddEmailAuthPurposeToChallenge : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Purpose",
                table: "email_login_challenges",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Login");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Purpose",
                table: "email_login_challenges");
        }
    }
}
