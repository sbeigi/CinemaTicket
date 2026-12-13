using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ticketing.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialTicketing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "ticketing");

            migrationBuilder.CreateTable(
                name: "ticket_issuances",
                schema: "ticketing",
                columns: table => new
                {
                    operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reservation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    issued_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ticket_issuances", x => x.operation_id);
                    table.CheckConstraint("ck_ticket_issuances_nonempty_ids", "operation_id <> '00000000-0000-0000-0000-000000000000'::uuid AND reservation_id <> '00000000-0000-0000-0000-000000000000'::uuid AND payment_id <> '00000000-0000-0000-0000-000000000000'::uuid");
                });

            migrationBuilder.CreateTable(
                name: "tickets",
                schema: "ticketing",
                columns: table => new
                {
                    ticket_id = table.Column<Guid>(type: "uuid", nullable: false),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    seat_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tickets", x => x.ticket_id);
                    table.CheckConstraint("ck_tickets_nonempty_ids", "ticket_id <> '00000000-0000-0000-0000-000000000000'::uuid AND seat_id <> '00000000-0000-0000-0000-000000000000'::uuid");
                    table.ForeignKey(
                        name: "fk_tickets_ticket_issuances_operation_id",
                        column: x => x.operation_id,
                        principalSchema: "ticketing",
                        principalTable: "ticket_issuances",
                        principalColumn: "operation_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ux_ticket_issuances_payment",
                schema: "ticketing",
                table: "ticket_issuances",
                column: "payment_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_ticket_issuances_reservation",
                schema: "ticketing",
                table: "ticket_issuances",
                column: "reservation_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_tickets_operation_seat",
                schema: "ticketing",
                table: "tickets",
                columns: new[] { "operation_id", "seat_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tickets",
                schema: "ticketing");

            migrationBuilder.DropTable(
                name: "ticket_issuances",
                schema: "ticketing");
        }
    }
}
