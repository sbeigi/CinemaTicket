using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Booking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MessagingOutboxInbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "inbox_messages",
                schema: "booking",
                columns: table => new
                {
                    consumer = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false, collation: "C"),
                    message_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    contract_version = table.Column<int>(type: "integer", nullable: false),
                    payload_fingerprint = table.Column<byte[]>(type: "bytea", nullable: false),
                    received_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    processed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inbox_messages", x => new { x.consumer, x.message_id });
                    table.CheckConstraint("ck_inbox_messages_contract_version", "contract_version > 0");
                    table.CheckConstraint("ck_inbox_messages_fingerprint", "octet_length(payload_fingerprint) = 32");
                });

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                schema: "booking",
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

            migrationBuilder.CreateIndex(
                name: "ix_outbox_pending",
                schema: "booking",
                table: "outbox_messages",
                columns: new[] { "next_attempt_at_utc", "message_id" },
                filter: "state = 'pending'");

            migrationBuilder.CreateIndex(
                name: "ix_outbox_processing",
                schema: "booking",
                table: "outbox_messages",
                columns: new[] { "lease_expires_at_utc", "message_id" },
                filter: "state = 'processing'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "inbox_messages",
                schema: "booking");

            migrationBuilder.DropTable(
                name: "outbox_messages",
                schema: "booking");
        }
    }
}
