using CinemaTicket.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;
using Payments.Contracts;
using Payments.Domain;

namespace Payments.Infrastructure;

public sealed class PaymentsDbContext(DbContextOptions<PaymentsDbContext> options) : DbContext(options)
{
    public const string Schema = "payments";
    internal DbSet<PaymentIntent> Intents => Set<PaymentIntent>();
    internal DbSet<PaymentJob> Jobs => Set<PaymentJob>();
    internal DbSet<PaymentAttempt> Attempts => Set<PaymentAttempt>();
    internal DbSet<GatewayOperation> GatewayOperations => Set<GatewayOperation>();
    internal DbSet<GatewayNotification> GatewayNotifications => Set<GatewayNotification>();
    internal DbSet<BookingReceipt> BookingReceipts => Set<BookingReceipt>();
    internal DbSet<PaymentRefund> Refunds => Set<PaymentRefund>();
    internal DbSet<SimulatedRefundOperation> SimulatedRefundOperations => Set<SimulatedRefundOperation>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasDefaultSchema(Schema);
        var intent = model.Entity<PaymentIntent>();
        intent.ToTable("intents", table =>
            table.HasCheckConstraint("ck_payment_intent", "amount_minor > 0 AND status BETWEEN 0 AND 4 AND gateway_index BETWEEN 0 AND 2"));
        intent.HasKey(x => x.Id);
        intent.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever()
            .HasConversion(id => id.Value, value => new PaymentId(value));
        intent.Property(x => x.ReservationId).HasColumnName("reservation_id");
        intent.Property(x => x.ActorId).HasColumnName("actor_id").HasMaxLength(128);
        intent.Property(x => x.AmountMinor).HasColumnName("amount_minor");
        intent.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3);
        intent.Property(x => x.ExpiresAtUtc).HasColumnName("expires_at_utc");
        intent.Property(x => x.Status).HasColumnName("status");
        intent.Property(x => x.GatewayIndex).HasColumnName("gateway_index");
        intent.HasIndex(x => x.ReservationId).IsUnique();

        var job = model.Entity<PaymentJob>();
        job.ToTable("jobs", table => table.HasCheckConstraint("ck_payment_job",
            "fence >= 0 AND failures >= 0 AND booking_disposition BETWEEN 0 AND 4 AND (lease_owner IS NULL) = (lease_until IS NULL)"));
        job.HasKey(x => x.PaymentId);
        job.Property(x => x.PaymentId).HasColumnName("payment_id").ValueGeneratedNever()
            .HasConversion(id => id.Value, value => new PaymentId(value));
        job.HasOne<PaymentIntent>().WithOne().HasForeignKey<PaymentJob>(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
        job.Property(x => x.NextRunAt).HasColumnName("next_run_at");
        job.Property(x => x.LeaseOwner).HasColumnName("lease_owner");
        job.Property(x => x.LeaseUntil).HasColumnName("lease_until");
        job.Property(x => x.Fence).HasColumnName("fence");
        job.Property(x => x.Failures).HasColumnName("failures");
        job.Property(x => x.CaptureMessageId).HasColumnName("capture_message_id");
        job.Property(x => x.BookingDisposition).HasColumnName("booking_disposition");
        job.HasIndex(x => new { x.NextRunAt, x.PaymentId }).HasFilter("next_run_at IS NOT NULL");

        var attempt = model.Entity<PaymentAttempt>();
        attempt.ToTable("attempts", table => table.HasCheckConstraint("ck_payment_attempt",
            "gateway_index BETWEEN 0 AND 2 AND decision BETWEEN 0 AND 3"));
        attempt.HasKey(x => x.Id);
        attempt.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever()
            .HasConversion(id => id.Value, value => new PaymentAttemptId(value));
        attempt.Property(x => x.PaymentId).HasColumnName("payment_id")
            .HasConversion(id => id.Value, value => new PaymentId(value));
        attempt.HasOne<PaymentIntent>().WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
        attempt.Property(x => x.GatewayIndex).HasColumnName("gateway_index");
        attempt.Property(x => x.OperationId).HasColumnName("operation_id")
            .HasConversion(id => id.Value, value => new ProviderOperationId(value));
        attempt.Property(x => x.Decision).HasColumnName("decision");
        attempt.HasIndex(x => new { x.PaymentId, x.GatewayIndex }).IsUnique();
        attempt.HasIndex(x => x.OperationId).IsUnique();

        var operation = model.Entity<GatewayOperation>();
        operation.ToTable("simulator_operations", table =>
            table.HasCheckConstraint("ck_simulator_operation", "gateway_index BETWEEN 0 AND 2 AND amount_minor > 0 AND decision BETWEEN 1 AND 3"));
        operation.HasKey(x => new { x.GatewayIndex, x.OperationId });
        operation.Property(x => x.GatewayIndex).HasColumnName("gateway_index");
        operation.Property(x => x.OperationId).HasColumnName("operation_id")
            .HasConversion(id => id.Value, value => new ProviderOperationId(value));
        operation.Property(x => x.AmountMinor).HasColumnName("amount_minor");
        operation.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3);
        operation.Property(x => x.Decision).HasColumnName("decision");

        var notification = model.Entity<GatewayNotification>();
        notification.ToTable("simulator_webhook_inbox");
        notification.HasKey(x => new { x.GatewayIndex, x.NotificationId });
        notification.Property(x => x.GatewayIndex).HasColumnName("gateway_index");
        notification.Property(x => x.NotificationId).HasColumnName("notification_id");
        notification.Property(x => x.AttemptId).HasColumnName("attempt_id")
            .HasConversion(id => id.Value, value => new PaymentAttemptId(value));

        var receipt = model.Entity<BookingReceipt>();
        receipt.ToTable("booking_confirmation_inbox");
        receipt.HasKey(x => x.MessageId);
        receipt.Property(x => x.MessageId).HasColumnName("message_id").ValueGeneratedNever();
        receipt.Property(x => x.PaymentId).HasColumnName("payment_id")
            .HasConversion(id => id.Value, value => new PaymentId(value));
        receipt.HasOne<PaymentIntent>().WithOne().HasForeignKey<BookingReceipt>(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
        receipt.Property(x => x.ProcessedAt).HasColumnName("processed_at");

        var refund = model.Entity<PaymentRefund>();
        refund.ToTable("refunds", table => table.HasCheckConstraint("ck_payment_refund", "amount_minor > 0 AND status BETWEEN 0 AND 1 AND gateway_index BETWEEN 0 AND 2"));
        refund.HasKey(x => x.PaymentId);
        refund.Property(x => x.PaymentId).HasColumnName("payment_id").ValueGeneratedNever()
            .HasConversion(id => id.Value, value => new PaymentId(value));
        refund.HasOne<PaymentIntent>().WithOne().HasForeignKey<PaymentRefund>(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
        refund.Property(x => x.OperationId).HasColumnName("operation_id");
        refund.Property(x => x.RefundId).HasColumnName("refund_id");
        refund.Property(x => x.ReservationId).HasColumnName("reservation_id");
        refund.Property(x => x.GatewayIndex).HasColumnName("gateway_index");
        refund.Property(x => x.ProviderOperationId).HasColumnName("provider_operation_id")
            .HasConversion(id => id.Value, value => new ProviderOperationId(value));
        refund.Property(x => x.AmountMinor).HasColumnName("amount_minor");
        refund.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3);
        refund.Property(x => x.Status).HasColumnName("status");
        refund.HasIndex(x => x.OperationId).IsUnique();
        refund.HasIndex(x => x.RefundId).IsUnique();
        refund.HasIndex(x => new { x.GatewayIndex, x.ProviderOperationId }).IsUnique();
        refund.HasOne<GatewayOperation>().WithMany()
            .HasForeignKey(x => new { x.GatewayIndex, x.ProviderOperationId }).OnDelete(DeleteBehavior.Restrict);

        var simulatedRefund = model.Entity<SimulatedRefundOperation>();
        simulatedRefund.ToTable("simulator_refund_operations", table =>
            table.HasCheckConstraint("ck_simulator_refund_operation", "gateway_index BETWEEN 0 AND 2 AND amount_minor > 0"));
        simulatedRefund.HasKey(x => x.RefundId);
        simulatedRefund.Property(x => x.RefundId).HasColumnName("refund_id").ValueGeneratedNever();
        simulatedRefund.Property(x => x.GatewayIndex).HasColumnName("gateway_index");
        simulatedRefund.Property(x => x.ProviderOperationId).HasColumnName("provider_operation_id")
            .HasConversion(id => id.Value, value => new ProviderOperationId(value));
        simulatedRefund.Property(x => x.AmountMinor).HasColumnName("amount_minor");
        simulatedRefund.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3);
        simulatedRefund.HasIndex(x => new { x.GatewayIndex, x.ProviderOperationId }).IsUnique();
        simulatedRefund.HasOne<GatewayOperation>().WithMany()
            .HasForeignKey(x => new { x.GatewayIndex, x.ProviderOperationId }).OnDelete(DeleteBehavior.Restrict);

        OutboxMessage.Configure(model, Schema);
    }
}

internal sealed class PaymentJob
{
    public PaymentId PaymentId { get; init; }
    public DateTimeOffset? NextRunAt { get; set; }
    public Guid? LeaseOwner { get; set; }
    public DateTimeOffset? LeaseUntil { get; set; }
    public long Fence { get; set; }
    public int Failures { get; set; }
    public Guid? CaptureMessageId { get; set; }
    public PaymentBookingDisposition BookingDisposition { get; set; }
}

internal sealed class PaymentAttempt
{
    public PaymentAttemptId Id { get; init; }
    public PaymentId PaymentId { get; init; }
    public int GatewayIndex { get; init; }
    public ProviderOperationId OperationId { get; init; }
    public GatewayDecision Decision { get; set; }
}

internal sealed class GatewayOperation
{
    public int GatewayIndex { get; init; }
    public ProviderOperationId OperationId { get; init; }
    public long AmountMinor { get; init; }
    public string Currency { get; init; } = null!;
    public GatewayDecision Decision { get; init; }
}

internal sealed class GatewayNotification
{
    public int GatewayIndex { get; init; }
    public Guid NotificationId { get; init; }
    public PaymentAttemptId AttemptId { get; init; }
}

internal sealed class BookingReceipt
{
    public Guid MessageId { get; init; }
    public PaymentId PaymentId { get; init; }
    public DateTimeOffset ProcessedAt { get; init; }
}

internal sealed class PaymentRefund
{
    public PaymentId PaymentId { get; init; }
    public Guid OperationId { get; init; }
    public Guid RefundId { get; init; }
    public Guid ReservationId { get; init; }
    public int GatewayIndex { get; init; }
    public ProviderOperationId ProviderOperationId { get; init; }
    public long AmountMinor { get; init; }
    public string Currency { get; init; } = null!;
    public int Status { get; set; }
}

internal sealed class SimulatedRefundOperation
{
    public Guid RefundId { get; init; }
    public int GatewayIndex { get; init; }
    public ProviderOperationId ProviderOperationId { get; init; }
    public long AmountMinor { get; init; }
    public string Currency { get; init; } = null!;
}
