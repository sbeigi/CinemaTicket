using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fulfillment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialFulfillment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "fulfillment");

            migrationBuilder.CreateTable(
                name: "inbox",
                schema: "fulfillment",
                columns: table => new
                {
                    message_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fingerprint = table.Column<byte[]>(type: "bytea", nullable: false),
                    processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inbox", x => x.message_id);
                    table.CheckConstraint("ck_fulfillment_fingerprint", "octet_length(fingerprint) = 32");
                });

            migrationBuilder.CreateTable(
                name: "processes",
                schema: "fulfillment",
                columns: table => new
                {
                    reservation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_id = table.Column<Guid>(type: "uuid", nullable: true),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: true),
                    effect = table.Column<int>(type: "integer", nullable: true),
                    state = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_processes", x => x.reservation_id);
                    table.CheckConstraint("ck_fulfillment_state", "(state IN (0, 6) AND payment_id IS NULL AND operation_id IS NULL AND effect IS NULL)\nOR (state = 1 AND payment_id IS NOT NULL AND operation_id IS NULL AND effect IS NULL)\nOR (state IN (2, 4) AND payment_id IS NOT NULL AND operation_id IS NOT NULL AND effect IS NOT DISTINCT FROM 1)\nOR (state IN (3, 5) AND payment_id IS NOT NULL AND operation_id IS NOT NULL AND effect IS NOT DISTINCT FROM 2)\nOR (state = 7 AND payment_id IS NOT NULL AND operation_id IS NOT NULL AND effect IS NOT NULL AND effect IN (1, 2))");
                });

            migrationBuilder.CreateTable(
                name: "jobs",
                schema: "fulfillment",
                columns: table => new
                {
                    reservation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    due_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    lease_owner = table.Column<Guid>(type: "uuid", nullable: true),
                    lease_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    fence = table.Column<long>(type: "bigint", nullable: false),
                    retries = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_jobs", x => x.reservation_id);
                    table.CheckConstraint("ck_fulfillment_job", "fence >= 0 AND retries >= 0 AND (lease_owner IS NULL) = (lease_until IS NULL) AND (due_at IS NOT NULL OR lease_owner IS NULL)");
                    table.ForeignKey(
                        name: "FK_jobs_processes_reservation_id",
                        column: x => x.reservation_id,
                        principalSchema: "fulfillment",
                        principalTable: "processes",
                        principalColumn: "reservation_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_jobs_due_at_reservation_id",
                schema: "fulfillment",
                table: "jobs",
                columns: new[] { "due_at", "reservation_id" },
                filter: "due_at IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_processes_operation_id",
                schema: "fulfillment",
                table: "processes",
                column: "operation_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_fulfillment_payment",
                schema: "fulfillment",
                table: "processes",
                column: "payment_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "inbox",
                schema: "fulfillment");

            migrationBuilder.DropTable(
                name: "jobs",
                schema: "fulfillment");

            migrationBuilder.DropTable(
                name: "processes",
                schema: "fulfillment");
        }
    }
}
