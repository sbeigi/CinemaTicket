using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Payments.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialPayments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "payments");

            migrationBuilder.CreateTable(
                name: "intents",
                schema: "payments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    reservation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    amount_minor = table.Column<long>(type: "bigint", nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    expires_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    gateway_index = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_intents", x => x.id);
                    table.CheckConstraint("ck_payment_intent", "amount_minor > 0 AND status BETWEEN 0 AND 4 AND gateway_index BETWEEN 0 AND 2");
                });

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                schema: "payments",
                columns: table => new
                {
                    message_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    contract_version = table.Column<int>(type: "integer", nullable: false),
                    payload = table.Column<string>(type: "jsonb", nullable: false),
                    occurred_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    correlation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    causation_id = table.Column<Guid>(type: "uuid", nullable: true),
                    state = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    attempt_count = table.Column<int>(type: "integer", nullable: false),
                    next_attempt_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "statement_timestamp()"),
                    published_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_failure = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    lease_owner = table.Column<Guid>(type: "uuid", nullable: true),
                    lease_expires_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    fencing_token = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outbox_messages", x => x.message_id);
                    table.CheckConstraint("ck_outbox_counters", "contract_version > 0 AND attempt_count >= 0 AND fencing_token >= attempt_count");
                    table.CheckConstraint("ck_outbox_lifecycle", "(state = 'pending' AND lease_owner IS NULL AND lease_expires_at_utc IS NULL AND published_at_utc IS NULL)\nOR (state = 'processing' AND lease_owner IS NOT NULL AND lease_expires_at_utc IS NOT NULL AND published_at_utc IS NULL)\nOR (state = 'published' AND lease_owner IS NULL AND lease_expires_at_utc IS NULL AND published_at_utc IS NOT NULL)\nOR (state = 'failed' AND lease_owner IS NULL AND lease_expires_at_utc IS NULL AND published_at_utc IS NULL)");
                });

            migrationBuilder.CreateTable(
                name: "simulator_operations",
                schema: "payments",
                columns: table => new
                {
                    gateway_index = table.Column<int>(type: "integer", nullable: false),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount_minor = table.Column<long>(type: "bigint", nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    decision = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_simulator_operations", x => new { x.gateway_index, x.operation_id });
                    table.CheckConstraint("ck_simulator_operation", "gateway_index BETWEEN 0 AND 2 AND amount_minor > 0 AND decision BETWEEN 1 AND 3");
                });

            migrationBuilder.CreateTable(
                name: "simulator_webhook_inbox",
                schema: "payments",
                columns: table => new
                {
                    gateway_index = table.Column<int>(type: "integer", nullable: false),
                    notification_id = table.Column<Guid>(type: "uuid", nullable: false),
                    attempt_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_simulator_webhook_inbox", x => new { x.gateway_index, x.notification_id });
                });

            migrationBuilder.CreateTable(
                name: "attempts",
                schema: "payments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    gateway_index = table.Column<int>(type: "integer", nullable: false),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    decision = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_attempts", x => x.id);
                    table.CheckConstraint("ck_payment_attempt", "gateway_index BETWEEN 0 AND 2 AND decision BETWEEN 0 AND 3");
                    table.ForeignKey(
                        name: "FK_attempts_intents_payment_id",
                        column: x => x.payment_id,
                        principalSchema: "payments",
                        principalTable: "intents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "booking_confirmation_inbox",
                schema: "payments",
                columns: table => new
                {
                    message_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_booking_confirmation_inbox", x => x.message_id);
                    table.ForeignKey(
                        name: "FK_booking_confirmation_inbox_intents_payment_id",
                        column: x => x.payment_id,
                        principalSchema: "payments",
                        principalTable: "intents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "jobs",
                schema: "payments",
                columns: table => new
                {
                    payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    next_run_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    lease_owner = table.Column<Guid>(type: "uuid", nullable: true),
                    lease_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    fence = table.Column<long>(type: "bigint", nullable: false),
                    failures = table.Column<int>(type: "integer", nullable: false),
                    capture_message_id = table.Column<Guid>(type: "uuid", nullable: true),
                    booking_disposition = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_jobs", x => x.payment_id);
                    table.CheckConstraint("ck_payment_job", "fence >= 0 AND failures >= 0 AND booking_disposition BETWEEN 0 AND 4 AND (lease_owner IS NULL) = (lease_until IS NULL)");
                    table.ForeignKey(
                        name: "FK_jobs_intents_payment_id",
                        column: x => x.payment_id,
                        principalSchema: "payments",
                        principalTable: "intents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_attempts_operation_id",
                schema: "payments",
                table: "attempts",
                column: "operation_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_attempts_payment_id_gateway_index",
                schema: "payments",
                table: "attempts",
                columns: new[] { "payment_id", "gateway_index" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_booking_confirmation_inbox_payment_id",
                schema: "payments",
                table: "booking_confirmation_inbox",
                column: "payment_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_intents_reservation_id",
                schema: "payments",
                table: "intents",
                column: "reservation_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_jobs_next_run_at_payment_id",
                schema: "payments",
                table: "jobs",
                columns: new[] { "next_run_at", "payment_id" },
                filter: "next_run_at IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_outbox_pending",
                schema: "payments",
                table: "outbox_messages",
                columns: new[] { "next_attempt_at_utc", "message_id" },
                filter: "state = 'pending'");

            migrationBuilder.CreateIndex(
                name: "ix_outbox_processing",
                schema: "payments",
                table: "outbox_messages",
                columns: new[] { "lease_expires_at_utc", "message_id" },
                filter: "state = 'processing'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "attempts",
                schema: "payments");

            migrationBuilder.DropTable(
                name: "booking_confirmation_inbox",
                schema: "payments");

            migrationBuilder.DropTable(
                name: "jobs",
                schema: "payments");

            migrationBuilder.DropTable(
                name: "outbox_messages",
                schema: "payments");

            migrationBuilder.DropTable(
                name: "simulator_operations",
                schema: "payments");

            migrationBuilder.DropTable(
                name: "simulator_webhook_inbox",
                schema: "payments");

            migrationBuilder.DropTable(
                name: "intents",
                schema: "payments");
        }
    }
}
