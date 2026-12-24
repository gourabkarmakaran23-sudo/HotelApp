using HotelRestaurant.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HotelRestaurant.Infrastructure.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20261001120000_AddReservationOperations")]
    public partial class AddReservationOperations : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BookingDueTransfers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    HotelId = table.Column<int>(type: "integer", nullable: false),
                    SourceBookingId = table.Column<int>(type: "integer", nullable: false),
                    TargetBookingId = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingDueTransfers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BookingDueTransfers_Bookings_SourceBookingId",
                        column: x => x.SourceBookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingDueTransfers_Bookings_TargetBookingId",
                        column: x => x.TargetBookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingDueTransfers_Hotels_HotelId",
                        column: x => x.HotelId,
                        principalTable: "Hotels",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex("IX_BookingDueTransfers_HotelId", "BookingDueTransfers", "HotelId");
            migrationBuilder.CreateIndex("IX_BookingDueTransfers_SourceBookingId", "BookingDueTransfers", "SourceBookingId");
            migrationBuilder.CreateIndex("IX_BookingDueTransfers_TargetBookingId", "BookingDueTransfers", "TargetBookingId");

            migrationBuilder.Sql("""
                INSERT INTO "ApplicationMenus" ("Route", "Label", "Category", "SortOrder", "IsSuperAdminOnly") VALUES
                ('legacy-booking', 'Legacy Booking', 'Reservations', 115, FALSE),
                ('cancellation', 'Cancel Reservation', 'Reservations', 116, FALSE),
                ('extended-checkout', 'Extended Checkout', 'Reservations', 117, FALSE),
                ('due-transfer', 'Due Transfer', 'Reservations', 118, FALSE),
                ('release-room', 'Release Room', 'Reservations', 119, FALSE)
                ON CONFLICT ("Route") DO NOTHING;

                INSERT INTO "RoleMenuPermissions" ("RoleName", "MenuId")
                SELECT roles."RoleName", menu."Id"
                FROM (VALUES ('Admin'), ('User')) AS roles("RoleName")
                CROSS JOIN "ApplicationMenus" menu
                WHERE menu."Route" IN ('legacy-booking', 'cancellation', 'extended-checkout', 'due-transfer', 'release-room')
                  AND NOT EXISTS (
                    SELECT 1 FROM "RoleMenuPermissions" permission
                    WHERE permission."RoleName" = roles."RoleName"
                      AND permission."MenuId" = menu."Id");
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM "RoleMenuPermissions"
                WHERE "MenuId" IN (
                    SELECT "Id" FROM "ApplicationMenus"
                    WHERE "Route" IN ('legacy-booking', 'cancellation', 'extended-checkout', 'due-transfer', 'release-room'));
                DELETE FROM "ApplicationMenus"
                WHERE "Route" IN ('legacy-booking', 'cancellation', 'extended-checkout', 'due-transfer', 'release-room');
                """);

            migrationBuilder.DropTable(name: "BookingDueTransfers");
        }
    }
}
