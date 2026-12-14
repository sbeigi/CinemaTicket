using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Scheduling.Infrastructure.Persistence.Migrations;

[DbContext(typeof(SchedulingDbContext))]
[Migration("20261214090000_PublishedOutboxRetention")]
public partial class PublishedOutboxRetention : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.CreateIndex(
        name: "ix_outbox_published_retention", schema: "scheduling", table: "outbox_messages",
        columns: new[] { "published_at_utc", "message_id" }, filter: "state = 'published'");

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropIndex(
        name: "ix_outbox_published_retention", schema: "scheduling", table: "outbox_messages");
}
