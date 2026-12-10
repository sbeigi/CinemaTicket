using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Booking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialBooking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "booking");

            migrationBuilder.CreateTable(
                name: "screening_inventories",
                schema: "booking",
                columns: table => new
                {
                    screening_id = table.Column<Guid>(type: "uuid", nullable: false),
                    layout_version = table.Column<int>(type: "integer", nullable: false),
                    snapshot_hash = table.Column<byte[]>(type: "bytea", nullable: false),
                    initialized_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_screening_inventories", x => x.screening_id);
                    table.CheckConstraint("ck_screening_inventories_layout_version", "layout_version >= 0");
                });

            migrationBuilder.CreateTable(
                name: "reservations",
                schema: "booking",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    screening_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<short>(type: "smallint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reservations", x => x.id);
                    table.UniqueConstraint("ak_reservations_screening_id", x => new { x.screening_id, x.id });
                    table.CheckConstraint("ck_reservations_expiry", "expires_at_utc > created_at_utc");
                    table.CheckConstraint("ck_reservations_status", "status IN (0, 1, 2)");
                    table.ForeignKey(
                        name: "FK_reservations_screening_inventories_screening_id",
                        column: x => x.screening_id,
                        principalSchema: "booking",
                        principalTable: "screening_inventories",
                        principalColumn: "screening_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "inventory_seats",
                schema: "booking",
                columns: table => new
                {
                    screening_id = table.Column<Guid>(type: "uuid", nullable: false),
                    seat_id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    row_number = table.Column<int>(type: "integer", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    category = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    availability = table.Column<short>(type: "smallint", nullable: false),
                    current_reservation_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inventory_seats", x => new { x.screening_id, x.seat_id });
                    table.CheckConstraint("ck_inventory_seats_availability", "availability IN (0, 1, 2)");
                    table.CheckConstraint("ck_inventory_seats_owner_state", "(availability = 0 AND current_reservation_id IS NULL) OR (availability IN (1, 2) AND current_reservation_id IS NOT NULL)");
                    table.CheckConstraint("ck_inventory_seats_position", "row_number > 0 AND position > 0");
                    table.ForeignKey(
                        name: "FK_inventory_seats_screening_inventories_screening_id",
                        column: x => x.screening_id,
                        principalSchema: "booking",
                        principalTable: "screening_inventories",
                        principalColumn: "screening_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "reservation_seats",
                schema: "booking",
                columns: table => new
                {
                    screening_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reservation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    seat_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reservation_seats", x => new { x.screening_id, x.reservation_id, x.seat_id });
                    table.ForeignKey(
                        name: "FK_reservation_seats_inventory_seats_screening_id_seat_id",
                        columns: x => new { x.screening_id, x.seat_id },
                        principalSchema: "booking",
                        principalTable: "inventory_seats",
                        principalColumns: new[] { "screening_id", "seat_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_reservation_seats_reservations_screening_id_reservation_id",
                        columns: x => new { x.screening_id, x.reservation_id },
                        principalSchema: "booking",
                        principalTable: "reservations",
                        principalColumns: new[] { "screening_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_inventory_seats_screening_id_current_reservation_id_seat_id",
                schema: "booking",
                table: "inventory_seats",
                columns: new[] { "screening_id", "current_reservation_id", "seat_id" });

            migrationBuilder.CreateIndex(
                name: "IX_reservation_seats_screening_id_seat_id",
                schema: "booking",
                table: "reservation_seats",
                columns: new[] { "screening_id", "seat_id" });

            migrationBuilder.CreateIndex(
                name: "ix_reservations_expiration_held",
                schema: "booking",
                table: "reservations",
                columns: new[] { "expires_at_utc", "id" },
                filter: "status = 0");

            migrationBuilder.AddForeignKey(
                name: "FK_inventory_seats_reservation_seats_screening_id_current_rese~",
                schema: "booking",
                table: "inventory_seats",
                columns: new[] { "screening_id", "current_reservation_id", "seat_id" },
                principalSchema: "booking",
                principalTable: "reservation_seats",
                principalColumns: new[] { "screening_id", "reservation_id", "seat_id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_inventory_seats_reservation_seats_screening_id_current_rese~",
                schema: "booking",
                table: "inventory_seats");

            migrationBuilder.DropTable(
                name: "reservation_seats",
                schema: "booking");

            migrationBuilder.DropTable(
                name: "inventory_seats",
                schema: "booking");

            migrationBuilder.DropTable(
                name: "reservations",
                schema: "booking");

            migrationBuilder.DropTable(
                name: "screening_inventories",
                schema: "booking");
        }
    }
}
