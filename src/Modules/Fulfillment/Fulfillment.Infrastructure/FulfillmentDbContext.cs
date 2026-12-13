using Fulfillment.Domain;
using Microsoft.EntityFrameworkCore;

namespace Fulfillment.Infrastructure;

public sealed class FulfillmentDbContext(DbContextOptions<FulfillmentDbContext> options) : DbContext(options)
{
    public const string Schema = "fulfillment";
    internal DbSet<FulfillmentProcess> Processes => Set<FulfillmentProcess>();
    internal DbSet<FulfillmentJob> Jobs => Set<FulfillmentJob>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasDefaultSchema(Schema);
        var process = model.Entity<FulfillmentProcess>();
        process.ToTable("processes", table => table.HasCheckConstraint("ck_fulfillment_state", """
            (state IN (0, 6) AND payment_id IS NULL AND operation_id IS NULL AND effect IS NULL)
            OR (state = 1 AND payment_id IS NOT NULL AND operation_id IS NULL AND effect IS NULL)
            OR (state IN (2, 4) AND payment_id IS NOT NULL AND operation_id IS NOT NULL AND effect IS NOT DISTINCT FROM 1)
            OR (state IN (3, 5) AND payment_id IS NOT NULL AND operation_id IS NOT NULL AND effect IS NOT DISTINCT FROM 2)
            OR (state = 7 AND payment_id IS NOT NULL AND operation_id IS NOT NULL AND effect IS NOT NULL AND effect IN (1, 2))
            """));
        process.HasKey(x => x.Id);
        process.Property(x => x.Id).HasColumnName("reservation_id").ValueGeneratedNever()
            .HasConversion(id => id.Value, value => new FulfillmentId(value));
        process.Property(x => x.PaymentId).HasColumnName("payment_id");
        process.Property(x => x.OperationId).HasColumnName("operation_id");
        process.Property(x => x.Effect).HasColumnName("effect");
        process.Property(x => x.State).HasColumnName("state");
        process.HasIndex(x => x.PaymentId).IsUnique().HasDatabaseName("ux_fulfillment_payment");
        process.HasIndex(x => x.OperationId).IsUnique();

        var job = model.Entity<FulfillmentJob>();
        job.ToTable("jobs", table => table.HasCheckConstraint("ck_fulfillment_job",
            "fence >= 0 AND retries >= 0 AND (lease_owner IS NULL) = (lease_until IS NULL) AND (due_at IS NOT NULL OR lease_owner IS NULL)"));
        job.HasKey(x => x.Id);
        job.Property(x => x.Id).HasColumnName("reservation_id").ValueGeneratedNever()
            .HasConversion(id => id.Value, value => new FulfillmentId(value));
        job.HasOne<FulfillmentProcess>().WithOne().HasForeignKey<FulfillmentJob>(x => x.Id).OnDelete(DeleteBehavior.Restrict);
        job.Property(x => x.DueAt).HasColumnName("due_at");
        job.Property(x => x.LeaseOwner).HasColumnName("lease_owner");
        job.Property(x => x.LeaseUntil).HasColumnName("lease_until");
        job.Property(x => x.Fence).HasColumnName("fence");
        job.Property(x => x.Retries).HasColumnName("retries");
        job.HasIndex(x => new { x.DueAt, x.Id }).HasFilter("due_at IS NOT NULL");

        var receipt = model.Entity<FulfillmentReceipt>();
        receipt.ToTable("inbox", table => table.HasCheckConstraint("ck_fulfillment_fingerprint", "octet_length(fingerprint) = 32"));
        receipt.HasKey(x => x.MessageId);
        receipt.Property(x => x.MessageId).HasColumnName("message_id").ValueGeneratedNever();
        receipt.Property(x => x.Fingerprint).HasColumnName("fingerprint");
        receipt.Property(x => x.ProcessedAt).HasColumnName("processed_at");
    }
}

internal sealed class FulfillmentJob
{
    public FulfillmentId Id { get; init; }
    public DateTimeOffset? DueAt { get; set; }
    public Guid? LeaseOwner { get; set; }
    public DateTimeOffset? LeaseUntil { get; set; }
    public long Fence { get; set; }
    public int Retries { get; set; }
}

internal sealed class FulfillmentReceipt
{
    public Guid MessageId { get; init; }
    public byte[] Fingerprint { get; init; } = null!;
    public DateTimeOffset ProcessedAt { get; init; }
}
