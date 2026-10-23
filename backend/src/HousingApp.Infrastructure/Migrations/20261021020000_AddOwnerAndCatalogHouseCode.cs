using HousingApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HousingApp.Infrastructure.Migrations
{
    [DbContext(typeof(HousingDbContext))]
    [Migration("20261021020000_AddOwnerAndCatalogHouseCode")]
    public partial class AddOwnerAndCatalogHouseCode : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsOwner",
                table: "users",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "CatalogHouseCode",
                table: "residence_halls",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_users_SingleOwner",
                table: "users",
                column: "IsOwner",
                unique: true,
                filter: "\"IsOwner\" = TRUE");

            migrationBuilder.CreateIndex(
                name: "UX_residence_halls_CatalogHouseCode",
                table: "residence_halls",
                column: "CatalogHouseCode",
                unique: true,
                filter: "\"CatalogHouseCode\" IS NOT NULL");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_residence_halls_CatalogHouseCode",
                table: "residence_halls");

            migrationBuilder.DropIndex(
                name: "UX_users_SingleOwner",
                table: "users");

            migrationBuilder.DropColumn(
                name: "CatalogHouseCode",
                table: "residence_halls");

            migrationBuilder.DropColumn(
                name: "IsOwner",
                table: "users");
        }
    }
}
