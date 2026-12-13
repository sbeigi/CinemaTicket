using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Booking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PaymentBoundConfirmation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "confirming_payment_id",
                schema: "booking",
                table: "reservations",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ux_reservations_confirming_payment",
                schema: "booking",
                table: "reservations",
                column: "confirming_payment_id",
                unique: true,
                filter: "confirming_payment_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_reservations_confirming_payment",
                schema: "booking",
                table: "reservations",
                sql: "confirming_payment_id IS NULL OR status = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_reservations_confirming_payment",
                schema: "booking",
                table: "reservations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_reservations_confirming_payment",
                schema: "booking",
                table: "reservations");

            migrationBuilder.DropColumn(
                name: "confirming_payment_id",
                schema: "booking",
                table: "reservations");
        }
    }
}
