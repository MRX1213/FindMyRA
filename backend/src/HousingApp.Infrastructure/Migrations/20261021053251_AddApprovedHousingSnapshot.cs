using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HousingApp.Infrastructure.Migrations
{
    public partial class AddApprovedHousingSnapshot : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Refuse ambiguous legacy data rather than silently choosing trusted placements.
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM housing_assignments WHERE "Status" = 'Active' GROUP BY "UserId" HAVING COUNT(*) > 1) THEN
                        RAISE EXCEPTION 'Resolve duplicate Active housing assignments through an operator-reviewed data repair before applying AddApprovedHousingSnapshot';
                    END IF;
                END $$;
                """);
            migrationBuilder.AddColumn<string>("ApprovedHouseCode", "housing_assignments", type: "character varying(64)", maxLength: 64, nullable: true);
            migrationBuilder.AddColumn<string>("ApprovedFloorCode", "housing_assignments", type: "character varying(64)", maxLength: 64, nullable: true);
            migrationBuilder.AddColumn<string>("ApprovedRoomCode", "housing_assignments", type: "character varying(64)", maxLength: 64, nullable: true);
            migrationBuilder.AddColumn<string>("ApprovedBedLocationCode", "housing_assignments", type: "character varying(64)", maxLength: 64, nullable: true);
            migrationBuilder.AddColumn<string>("ApprovedClassStanding", "housing_assignments", type: "character varying(32)", maxLength: 32, nullable: true);
            migrationBuilder.AddColumn<DateTimeOffset>("ApprovedReportVersion", "housing_assignments", type: "timestamp with time zone", nullable: true);
            migrationBuilder.AddColumn<Guid>("ApprovedByUserId", "housing_assignments", type: "uuid", nullable: true);
            migrationBuilder.CreateIndex("UX_housing_assignments_ActiveUser", "housing_assignments", "UserId", unique: true, filter: "\"Status\" = 'Active'");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex("UX_housing_assignments_ActiveUser", "housing_assignments");
            foreach (var column in new[] { "ApprovedHouseCode", "ApprovedFloorCode", "ApprovedRoomCode", "ApprovedBedLocationCode", "ApprovedClassStanding", "ApprovedReportVersion", "ApprovedByUserId" })
                migrationBuilder.DropColumn(column, "housing_assignments");
        }
    }
}
