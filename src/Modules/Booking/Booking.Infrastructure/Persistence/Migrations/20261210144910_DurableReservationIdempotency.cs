using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Booking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DurableReservationIdempotency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "reservation_idempotency",
                schema: "booking",
                columns: table => new
                {
                    actor_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false, collation: "C"),
                    operation = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false, collation: "C"),
                    idempotency_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, collation: "C"),
                    fingerprint_version = table.Column<short>(type: "smallint", nullable: false),
                    request_fingerprint = table.Column<byte[]>(type: "bytea", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    reservation_id = table.Column<Guid>(type: "uuid", nullable: true),
                    screening_id = table.Column<Guid>(type: "uuid", nullable: true),
                    seat_ids = table.Column<Guid[]>(type: "uuid[]", nullable: true),
                    original_created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    original_expires_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reservation_idempotency", x => new { x.actor_id, x.operation, x.idempotency_key });
                    table.CheckConstraint("ck_reservation_idempotency_completion", "(completed_at_utc IS NULL AND reservation_id IS NULL AND screening_id IS NULL AND seat_ids IS NULL AND original_created_at_utc IS NULL AND original_expires_at_utc IS NULL) OR (completed_at_utc IS NOT NULL AND reservation_id IS NOT NULL AND screening_id IS NOT NULL AND seat_ids IS NOT NULL AND cardinality(seat_ids) BETWEEN 1 AND 20 AND original_created_at_utc IS NOT NULL AND original_expires_at_utc IS NOT NULL AND original_expires_at_utc > original_created_at_utc)");
                    table.CheckConstraint("ck_reservation_idempotency_fingerprint", "fingerprint_version > 0 AND octet_length(request_fingerprint) = 32");
                    table.CheckConstraint("ck_reservation_idempotency_key", "idempotency_key ~ '^[A-Za-z0-9._~-]{1,64}$'");
                    table.ForeignKey(
                        name: "FK_reservation_idempotency_reservations_screening_id_reservati~",
                        columns: x => new { x.screening_id, x.reservation_id },
                        principalSchema: "booking",
                        principalTable: "reservations",
                        principalColumns: new[] { "screening_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_reservation_idempotency_retention",
                schema: "booking",
                table: "reservation_idempotency",
                column: "completed_at_utc",
                filter: "completed_at_utc IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_reservation_idempotency_screening_id_reservation_id",
                schema: "booking",
                table: "reservation_idempotency",
                columns: new[] { "screening_id", "reservation_id" });

            migrationBuilder.Sql("""
                CREATE FUNCTION booking.require_completed_reservation_idempotency() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM booking.reservation_idempotency
                        WHERE actor_id = NEW.actor_id AND operation = NEW.operation AND idempotency_key = NEW.idempotency_key
                          AND completed_at_utc IS NULL
                    ) THEN
                        RAISE EXCEPTION USING
                            ERRCODE = '23514',
                            MESSAGE = 'A Booking idempotency claim must complete before commit.',
                            CONSTRAINT = 'ck_reservation_idempotency_complete_at_commit';
                    END IF;
                    RETURN NULL;
                END;
                $$;

                CREATE CONSTRAINT TRIGGER ck_reservation_idempotency_complete_at_commit
                AFTER INSERT OR UPDATE ON booking.reservation_idempotency
                DEFERRABLE INITIALLY DEFERRED FOR EACH ROW
                WHEN (NEW.completed_at_utc IS NULL)
                EXECUTE FUNCTION booking.require_completed_reservation_idempotency();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "reservation_idempotency",
                schema: "booking");

            migrationBuilder.Sql("DROP FUNCTION booking.require_completed_reservation_idempotency();");
        }
    }
}
