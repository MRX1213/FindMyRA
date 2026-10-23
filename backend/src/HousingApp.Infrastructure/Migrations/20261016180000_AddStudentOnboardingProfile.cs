using System;
using HousingApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HousingApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(HousingDbContext))]
    [Migration("20261016180000_AddStudentOnboardingProfile")]
    public partial class AddStudentOnboardingProfile : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ClassStanding",
                table: "users",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FirstName",
                table: "users",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastName",
                table: "users",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "OnboardingCompletedAt",
                table: "users",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SelfReportedBedLocationCode",
                table: "users",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SelfReportedFloorCode",
                table: "users",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SelfReportedHouseCode",
                table: "users",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SelfReportedRoomCode",
                table: "users",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            // Existing provisioned accounts keep working without forced self-serve onboarding.
            migrationBuilder.Sql("""
                UPDATE users
                SET "OnboardingCompletedAt" = COALESCE("UpdatedAt", "CreatedAt")
                WHERE "OnboardingCompletedAt" IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ClassStanding",
                table: "users");

            migrationBuilder.DropColumn(
                name: "FirstName",
                table: "users");

            migrationBuilder.DropColumn(
                name: "LastName",
                table: "users");

            migrationBuilder.DropColumn(
                name: "OnboardingCompletedAt",
                table: "users");

            migrationBuilder.DropColumn(
                name: "SelfReportedBedLocationCode",
                table: "users");

            migrationBuilder.DropColumn(
                name: "SelfReportedFloorCode",
                table: "users");

            migrationBuilder.DropColumn(
                name: "SelfReportedHouseCode",
                table: "users");

            migrationBuilder.DropColumn(
                name: "SelfReportedRoomCode",
                table: "users");
        }
    }
}
