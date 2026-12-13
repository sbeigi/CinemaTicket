using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Payments.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DurablePaymentRefunds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "refunds",
                schema: "payments",
                columns: table => new
                {
                    payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    refund_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reservation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    gateway_index = table.Column<int>(type: "integer", nullable: false),
                    provider_operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount_minor = table.Column<long>(type: "bigint", nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_refunds", x => x.payment_id);
                    table.CheckConstraint("ck_payment_refund", "amount_minor > 0 AND status BETWEEN 0 AND 1 AND gateway_index BETWEEN 0 AND 2");
                    table.ForeignKey(
                        name: "FK_refunds_intents_payment_id",
                        column: x => x.payment_id,
                        principalSchema: "payments",
                        principalTable: "intents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_refunds_simulator_operations_gateway_index_provider_operati~",
                        columns: x => new { x.gateway_index, x.provider_operation_id },
                        principalSchema: "payments",
                        principalTable: "simulator_operations",
                        principalColumns: new[] { "gateway_index", "operation_id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "simulator_refund_operations",
                schema: "payments",
                columns: table => new
                {
                    refund_id = table.Column<Guid>(type: "uuid", nullable: false),
                    gateway_index = table.Column<int>(type: "integer", nullable: false),
                    provider_operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount_minor = table.Column<long>(type: "bigint", nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_simulator_refund_operations", x => x.refund_id);
                    table.CheckConstraint("ck_simulator_refund_operation", "gateway_index BETWEEN 0 AND 2 AND amount_minor > 0");
                    table.ForeignKey(
                        name: "FK_simulator_refund_operations_simulator_operations_gateway_in~",
                        columns: x => new { x.gateway_index, x.provider_operation_id },
                        principalSchema: "payments",
                        principalTable: "simulator_operations",
                        principalColumns: new[] { "gateway_index", "operation_id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_refunds_gateway_index_provider_operation_id",
                schema: "payments",
                table: "refunds",
                columns: new[] { "gateway_index", "provider_operation_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_refunds_operation_id",
                schema: "payments",
                table: "refunds",
                column: "operation_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_refunds_refund_id",
                schema: "payments",
                table: "refunds",
                column: "refund_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_simulator_refund_operations_gateway_index_provider_operatio~",
                schema: "payments",
                table: "simulator_refund_operations",
                columns: new[] { "gateway_index", "provider_operation_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "refunds",
                schema: "payments");

            migrationBuilder.DropTable(
                name: "simulator_refund_operations",
                schema: "payments");
        }
    }
}
