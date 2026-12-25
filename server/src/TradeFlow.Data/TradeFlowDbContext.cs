using System.Text;
using Microsoft.EntityFrameworkCore;
using TradeFlow.Data.Entities;

namespace TradeFlow.Data;

/// <summary>
/// The TradeFlow database (PostgreSQL). Table, column, constraint and index names match the
/// original Python schema (db/migrations/versions/0001_initial_schema.py) one for one, so
/// the database looks exactly the same whichever backend created it.
/// </summary>
public class TradeFlowDbContext(DbContextOptions<TradeFlowDbContext> options) : DbContext(options)
{
    public DbSet<Trade> Trades => Set<Trade>();

    public DbSet<ImportRun> ImportRuns => Set<ImportRun>();

    public DbSet<RejectedRow> RejectedRows => Set<RejectedRow>();

    public DbSet<AuditLog> AuditLog => Set<AuditLog>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampUpdatedAt();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        StampUpdatedAt();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        ConfigureImportRuns(modelBuilder);
        ConfigureTrades(modelBuilder);
        ConfigureRejectedRows(modelBuilder);
        ConfigureAuditLog(modelBuilder);

        // Columns are snake_case, like the Python schema: TradeId -> trade_id.
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                property.SetColumnName(ToSnakeCase(property.Name));
            }
        }
    }

    private static void ConfigureImportRuns(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<ImportRun>(e =>
        {
            e.ToTable("import_runs", t =>
            {
                t.HasCheckConstraint("ck_import_runs_file_format_valid", "file_format IN ('CSV', 'JSON')");
                t.HasCheckConstraint(
                    "ck_import_runs_status_valid", "status IN ('RUNNING', 'COMPLETED', 'FAILED')");
                t.HasCheckConstraint(
                    "ck_import_runs_counts_non_negative",
                    "total_rows >= 0 AND accepted_count >= 0 AND rejected_count >= 0");
            });
            e.HasKey(r => r.Id).HasName("pk_import_runs");
            e.Property(r => r.FileName).HasMaxLength(255);
            e.Property(r => r.FileFormat).HasMaxLength(4);
            e.Property(r => r.ImportedBy).HasMaxLength(64);
            e.Property(r => r.Status).HasMaxLength(10).HasDefaultValue("RUNNING");
            e.Property(r => r.TotalRows).HasDefaultValue(0);
            e.Property(r => r.AcceptedCount).HasDefaultValue(0);
            e.Property(r => r.RejectedCount).HasDefaultValue(0);
            e.Property(r => r.StartedAt).HasDefaultValueSql("now()");
            e.Property(r => r.QualityReport).HasColumnType("jsonb");
            e.HasIndex(r => r.StartedAt).HasDatabaseName("ix_import_runs_started_at");
        });

    private static void ConfigureTrades(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<Trade>(e =>
        {
            e.ToTable("trades", t =>
            {
                t.HasCheckConstraint("ck_trades_side_valid", "side IN ('BUY', 'SELL')");
                t.HasCheckConstraint("ck_trades_status_valid", "status IN ('NEW', 'AMENDED', 'CANCELLED')");
                t.HasCheckConstraint("ck_trades_quantity_positive", "quantity > 0");
                t.HasCheckConstraint("ck_trades_price_positive", "price > 0");
                t.HasCheckConstraint("ck_trades_currency_iso", "currency ~ '^[A-Z]{3}$'");
                t.HasCheckConstraint(
                    "ck_trades_settlement_after_trade",
                    "settlement_date IS NULL OR settlement_date >= trade_date");
            });
            e.HasKey(x => x.Id).HasName("pk_trades");
            e.Property(x => x.TradeId).HasMaxLength(64);
            e.Property(x => x.Instrument).HasMaxLength(32);
            e.Property(x => x.Side).HasMaxLength(4);
            e.Property(x => x.Quantity).HasPrecision(20, 4);
            e.Property(x => x.Price).HasPrecision(20, 6);
            e.Property(x => x.Currency).HasColumnType("character(3)");
            e.Property(x => x.Counterparty).HasMaxLength(128);
            e.Property(x => x.Trader).HasMaxLength(64);
            e.Property(x => x.Status).HasMaxLength(10).HasDefaultValue(TradeStatus.New);
            e.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
            e.Property(x => x.UpdatedAt).HasDefaultValueSql("now()");

            e.HasIndex(x => x.TradeId).IsUnique().HasDatabaseName("uq_trades_trade_id");
            e.HasIndex(x => x.TradeDate).HasDatabaseName("ix_trades_trade_date");
            e.HasIndex(x => x.Instrument).HasDatabaseName("ix_trades_instrument");
            e.HasIndex(x => x.Side).HasDatabaseName("ix_trades_side");
            e.HasIndex(x => x.Status).HasDatabaseName("ix_trades_status");
            e.HasIndex(x => x.ImportRunId).HasDatabaseName("ix_trades_import_run_id");

            e.HasOne<ImportRun>()
                .WithMany()
                .HasForeignKey(x => x.ImportRunId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_trades_import_run_id_import_runs");
        });

    private static void ConfigureRejectedRows(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<RejectedRow>(e =>
        {
            e.ToTable("rejected_rows");
            e.HasKey(r => r.Id).HasName("pk_rejected_rows");
            e.Property(r => r.RawData).HasColumnType("jsonb");
            e.Property(r => r.ReasonCode).HasMaxLength(64);
            e.Property(r => r.ReasonDetail).HasColumnType("text");
            e.Property(r => r.CreatedAt).HasDefaultValueSql("now()");
            e.HasIndex(r => r.ImportRunId).HasDatabaseName("ix_rejected_rows_import_run_id");
            e.HasIndex(r => r.ReasonCode).HasDatabaseName("ix_rejected_rows_reason_code");

            e.HasOne<ImportRun>()
                .WithMany()
                .HasForeignKey(r => r.ImportRunId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_rejected_rows_import_run_id_import_runs");
        });

    private static void ConfigureAuditLog(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<AuditLog>(e =>
        {
            e.ToTable("audit_log", t => t.HasCheckConstraint(
                "ck_audit_log_action_valid", "action IN ('CREATE', 'AMEND', 'CANCEL', 'IMPORT')"));
            e.HasKey(a => a.Id).HasName("pk_audit_log");
            e.Property(a => a.Action).HasMaxLength(10);
            e.Property(a => a.ChangedBy).HasMaxLength(64);
            e.Property(a => a.ChangedAt).HasDefaultValueSql("now()");
            e.Property(a => a.OldValues).HasColumnType("jsonb");
            e.Property(a => a.NewValues).HasColumnType("jsonb");
            e.HasIndex(a => new { a.TradeId, a.ChangedAt }).HasDatabaseName("ix_audit_log_trade_changed");

            // Restrict: trades are never deleted, and the audit trail must never be lost.
            e.HasOne<Trade>()
                .WithMany()
                .HasForeignKey(a => a.TradeId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_audit_log_trade_id_trades");
        });

    /// <summary>Edits to a trade move its updated_at to now (the database only sets it on insert).</summary>
    private void StampUpdatedAt()
    {
        // Whole microseconds, the precision PostgreSQL keeps, so the value we return and the
        // value read back later are identical.
        var utcNow = DateTimeOffset.UtcNow;
        var now = new DateTimeOffset(utcNow.Ticks - (utcNow.Ticks % 10), TimeSpan.Zero);
        foreach (var entry in ChangeTracker.Entries<Trade>())
        {
            if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
            }
        }
    }

    internal static string ToSnakeCase(string name)
    {
        var builder = new StringBuilder(name.Length + 8);
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (char.IsUpper(c) && i > 0)
            {
                builder.Append('_');
            }

            builder.Append(char.ToLowerInvariant(c));
        }

        return builder.ToString();
    }
}
