using HotelRestaurant.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HotelRestaurant.Infrastructure.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20261222120000_HotelOperationalSettings")]
    public partial class HotelOperationalSettings : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ChildExtraBedAgeThreshold",
                table: "Hotels",
                type: "integer",
                nullable: false,
                defaultValue: 6);

            migrationBuilder.AddColumn<decimal>(
                name: "ChildExtraBedCharge",
                table: "Hotels",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 300m);

            migrationBuilder.AddColumn<int>(
                name: "CheckoutGracePeriodMinutes",
                table: "Hotels",
                type: "integer",
                nullable: false,
                defaultValue: 60);

            migrationBuilder.AddColumn<decimal>(
                name: "CheckoutHourlyCharge",
                table: "Hotels",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "LogoUrl",
                table: "Hotels",
                type: "character varying(2048)",
                maxLength: 2048,
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "ChildExtraBedAgeThreshold", table: "Hotels");
            migrationBuilder.DropColumn(name: "ChildExtraBedCharge", table: "Hotels");
            migrationBuilder.DropColumn(name: "CheckoutGracePeriodMinutes", table: "Hotels");
            migrationBuilder.DropColumn(name: "CheckoutHourlyCharge", table: "Hotels");
            migrationBuilder.DropColumn(name: "LogoUrl", table: "Hotels");
        }
    }
}
