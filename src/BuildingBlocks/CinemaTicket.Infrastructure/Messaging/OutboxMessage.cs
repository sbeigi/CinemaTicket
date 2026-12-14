using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace CinemaTicket.Infrastructure.Messaging;

public sealed class OutboxMessage
{
    private OutboxMessage() { }

    public Guid MessageId { get; private init; }
    public string EventType { get; private init; } = null!;
    public int ContractVersion { get; private init; }
    public string Payload { get; private init; } = null!;
    public DateTimeOffset OccurredAtUtc { get; private init; }
    public Guid CorrelationId { get; private init; }
    public Guid? CausationId { get; private init; }
    public string State { get; private init; } = "pending";
    public int AttemptCount { get; private init; }
    public DateTimeOffset NextAttemptAtUtc { get; private init; }
    public DateTimeOffset? PublishedAtUtc { get; private init; }
    public string? LastFailure { get; private init; }
    public Guid? LeaseOwner { get; private init; }
    public DateTimeOffset? LeaseExpiresAtUtc { get; private init; }
    public long FencingToken { get; private init; }

    public static OutboxMessage Create<T>(Guid messageId, string eventType, int contractVersion,
        DateTimeOffset occurredAtUtc, Guid correlationId, Guid? causationId, T payload) => new()
    {
        MessageId = messageId,
        EventType = eventType,
        ContractVersion = contractVersion,
        OccurredAtUtc = occurredAtUtc,
        CorrelationId = correlationId,
        CausationId = causationId,
        Payload = JsonSerializer.Serialize(payload, JsonSerializerOptions.Web)
    };

    public static void Configure(ModelBuilder modelBuilder, string schema)
    {
        var entity = modelBuilder.Entity<OutboxMessage>();
        entity.ToTable("outbox_messages", schema, table =>
        {
            table.HasCheckConstraint("ck_outbox_lifecycle", """
                (state = 'pending' AND lease_owner IS NULL AND lease_expires_at_utc IS NULL AND published_at_utc IS NULL)
                OR (state = 'processing' AND lease_owner IS NOT NULL AND lease_expires_at_utc IS NOT NULL AND published_at_utc IS NULL)
                OR (state = 'published' AND lease_owner IS NULL AND lease_expires_at_utc IS NULL AND published_at_utc IS NOT NULL)
                OR (state = 'failed' AND lease_owner IS NULL AND lease_expires_at_utc IS NULL AND published_at_utc IS NULL)
                """);
            table.HasCheckConstraint("ck_outbox_counters", "contract_version > 0 AND attempt_count >= 0 AND fencing_token >= attempt_count");
        });
        entity.HasKey(x => x.MessageId);
        entity.Property(x => x.MessageId).HasColumnName("message_id").ValueGeneratedNever();
        entity.Property(x => x.EventType).HasColumnName("event_type").HasMaxLength(120).IsRequired();
        entity.Property(x => x.ContractVersion).HasColumnName("contract_version");
        entity.Property(x => x.Payload).HasColumnName("payload").HasColumnType("jsonb").IsRequired();
        entity.Property(x => x.OccurredAtUtc).HasColumnName("occurred_at_utc");
        entity.Property(x => x.CorrelationId).HasColumnName("correlation_id");
        entity.Property(x => x.CausationId).HasColumnName("causation_id");
        entity.Property(x => x.State).HasColumnName("state").HasMaxLength(10).IsRequired();
        entity.Property(x => x.AttemptCount).HasColumnName("attempt_count");
        entity.Property(x => x.NextAttemptAtUtc).HasColumnName("next_attempt_at_utc").HasDefaultValueSql("statement_timestamp()");
        entity.Property(x => x.PublishedAtUtc).HasColumnName("published_at_utc");
        entity.Property(x => x.LastFailure).HasColumnName("last_failure").HasMaxLength(40);
        entity.Property(x => x.LeaseOwner).HasColumnName("lease_owner");
        entity.Property(x => x.LeaseExpiresAtUtc).HasColumnName("lease_expires_at_utc");
        entity.Property(x => x.FencingToken).HasColumnName("fencing_token");
        entity.HasIndex(x => new { x.NextAttemptAtUtc, x.MessageId }).HasDatabaseName("ix_outbox_pending")
            .HasFilter("state = 'pending'");
        entity.HasIndex(x => new { x.LeaseExpiresAtUtc, x.MessageId }).HasDatabaseName("ix_outbox_processing")
            .HasFilter("state = 'processing'");
        entity.HasIndex(x => new { x.PublishedAtUtc, x.MessageId }).HasDatabaseName("ix_outbox_published_retention")
            .HasFilter("state = 'published'");
    }
}
