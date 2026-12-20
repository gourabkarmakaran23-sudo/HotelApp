using HotelRestaurant.Core.Entities;
using HotelRestaurant.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HotelRestaurant.Infrastructure.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20261220220800_GuestMobileUniquenessAndGstin")]
    public partial class GuestMobileUniquenessAndGstin : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                WITH ranked_guests AS (
                    SELECT ""Id"",
                           FIRST_VALUE(""Id"") OVER (
                               PARTITION BY ""HotelId"", regexp_replace(""Phone"", '\D', '', 'g')
                               ORDER BY ""Id""
                           ) AS canonical_id,
                           regexp_replace(""Phone"", '\D', '', 'g') AS normalized_phone
                    FROM ""Guests""
                )
                UPDATE ""Bookings"" AS booking
                SET ""GuestId"" = ranked_guests.canonical_id
                FROM ranked_guests
                WHERE booking.""GuestId"" = ranked_guests.""Id""
                  AND ranked_guests.""Id"" <> ranked_guests.canonical_id
                  AND ranked_guests.normalized_phone <> ''
                  AND ranked_guests.normalized_phone !~ '^0+$';

                WITH ranked_guests AS (
                    SELECT ""Id"",
                           FIRST_VALUE(""Id"") OVER (
                               PARTITION BY ""HotelId"", regexp_replace(""Phone"", '\D', '', 'g')
                               ORDER BY ""Id""
                           ) AS canonical_id,
                           regexp_replace(""Phone"", '\D', '', 'g') AS normalized_phone
                    FROM ""Guests""
                )
                UPDATE ""Reservation"" AS reservation
                SET ""GuestId"" = ranked_guests.canonical_id
                FROM ranked_guests
                WHERE reservation.""GuestId"" = ranked_guests.""Id""
                  AND ranked_guests.""Id"" <> ranked_guests.canonical_id
                  AND ranked_guests.normalized_phone <> ''
                  AND ranked_guests.normalized_phone !~ '^0+$';

                WITH ranked_guests AS (
                    SELECT ""Id"",
                           FIRST_VALUE(""Id"") OVER (
                               PARTITION BY ""HotelId"", regexp_replace(""Phone"", '\D', '', 'g')
                               ORDER BY ""Id""
                           ) AS canonical_id,
                           regexp_replace(""Phone"", '\D', '', 'g') AS normalized_phone
                    FROM ""Guests""
                )
                UPDATE ""Orders"" AS order_record
                SET ""GuestId"" = ranked_guests.canonical_id
                FROM ranked_guests
                WHERE order_record.""GuestId"" = ranked_guests.""Id""
                  AND ranked_guests.""Id"" <> ranked_guests.canonical_id
                  AND ranked_guests.normalized_phone <> ''
                  AND ranked_guests.normalized_phone !~ '^0+$';

                WITH ranked_guests AS (
                    SELECT ""Id"",
                           FIRST_VALUE(""Id"") OVER (
                               PARTITION BY ""HotelId"", regexp_replace(""Phone"", '\D', '', 'g')
                               ORDER BY ""Id""
                           ) AS canonical_id,
                           regexp_replace(""Phone"", '\D', '', 'g') AS normalized_phone
                    FROM ""Guests""
                )
                DELETE FROM ""Guests"" AS guest
                USING ranked_guests
                WHERE guest.""Id"" = ranked_guests.""Id""
                  AND ranked_guests.""Id"" <> ranked_guests.canonical_id
                  AND ranked_guests.normalized_phone <> ''
                  AND ranked_guests.normalized_phone !~ '^0+$';

                UPDATE ""Guests""
                SET ""Phone"" = regexp_replace(""Phone"", '\D', '', 'g')
                WHERE regexp_replace(""Phone"", '\D', '', 'g') <> '';
            ");

            migrationBuilder.AddColumn<string>(
                name: "Gstin",
                table: "Guests",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_Guests_HotelId_Phone",
                table: "Guests",
                columns: new[] { "HotelId", "Phone" },
                unique: true,
                filter: "\"Phone\" <> '' AND \"Phone\" !~ '^0+$'");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Guests_HotelId_Phone",
                table: "Guests");

            migrationBuilder.DropColumn(
                name: "Gstin",
                table: "Guests");
        }

        protected override void BuildTargetModel(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Guest>(entity =>
            {
                entity.ToTable("Guests");
                entity.HasKey(guest => guest.Id);
                entity.Property(guest => guest.Gstin).HasMaxLength(20);
                entity.HasIndex(guest => new { guest.HotelId, guest.Phone })
                    .IsUnique()
                    .HasFilter("\"Phone\" <> '' AND \"Phone\" !~ '^0+$'");
            });
        }
    }
}
