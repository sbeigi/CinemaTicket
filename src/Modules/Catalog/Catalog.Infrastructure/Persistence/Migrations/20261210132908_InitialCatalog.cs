using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Catalog.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "catalog");

            migrationBuilder.CreateTable(
                name: "cinemas",
                schema: "catalog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    address_city = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    address_country = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    address_postal_code = table.Column<string>(type: "text", nullable: true),
                    address_street = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cinemas", x => x.id);
                    table.CheckConstraint("ck_cinemas_status_valid", "status IN (0, 1)");
                });

            migrationBuilder.CreateTable(
                name: "movies",
                schema: "catalog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "text", nullable: false),
                    duration = table.Column<TimeSpan>(type: "interval", nullable: false),
                    classification = table.Column<string>(type: "text", nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_movies", x => x.id);
                    table.CheckConstraint("ck_movies_duration_positive", "duration > INTERVAL '0'");
                    table.CheckConstraint("ck_movies_status_valid", "status IN (0, 1, 2)");
                });

            migrationBuilder.CreateTable(
                name: "auditoriums",
                schema: "catalog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cinema_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    layout_version = table.Column<int>(type: "integer", nullable: false),
                    revision = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_auditoriums", x => x.id);
                    table.CheckConstraint("ck_auditoriums_layout_version_nonnegative", "layout_version >= 0");
                    table.CheckConstraint("ck_auditoriums_revision_nonnegative", "revision >= 0");
                    table.CheckConstraint("ck_auditoriums_status_valid", "status IN (0, 1)");
                    table.ForeignKey(
                        name: "FK_auditoriums_cinemas_cinema_id",
                        column: x => x.cinema_id,
                        principalSchema: "catalog",
                        principalTable: "cinemas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "seats",
                schema: "catalog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    row_number = table.Column<int>(type: "integer", nullable: false),
                    seat_position = table.Column<int>(type: "integer", nullable: false),
                    seat_type = table.Column<int>(type: "integer", nullable: false),
                    enabled = table.Column<bool>(type: "boolean", nullable: false),
                    auditorium_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_seats", x => x.id);
                    table.CheckConstraint("ck_seats_position_positive", "seat_position > 0");
                    table.CheckConstraint("ck_seats_row_positive", "row_number > 0");
                    table.CheckConstraint("ck_seats_type_valid", "seat_type IN (0, 1, 2)");
                    table.ForeignKey(
                        name: "FK_seats_auditoriums_auditorium_id",
                        column: x => x.auditorium_id,
                        principalSchema: "catalog",
                        principalTable: "auditoriums",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ux_auditoriums_cinema_id_name",
                schema: "catalog",
                table: "auditoriums",
                columns: new[] { "cinema_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_seats_auditorium_id",
                schema: "catalog",
                table: "seats",
                column: "auditorium_id");

            // These constraints are intentionally managed outside the EF model. Keeping them
            // out of model indexes avoids EF's unique-index command sorter imposing a cycle on
            // valid seat swaps; PostgreSQL checks the final state at transaction commit.
            migrationBuilder.Sql("""
                ALTER TABLE catalog.seats
                    ADD CONSTRAINT uq_seats_auditorium_number
                    UNIQUE (auditorium_id, number)
                    DEFERRABLE INITIALLY DEFERRED;
                """);
            migrationBuilder.Sql("""
                ALTER TABLE catalog.seats
                    ADD CONSTRAINT uq_seats_auditorium_row_position
                    UNIQUE (auditorium_id, row_number, seat_position)
                    DEFERRABLE INITIALLY DEFERRED;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "movies",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "seats",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "auditoriums",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "cinemas",
                schema: "catalog");
        }
    }
}
