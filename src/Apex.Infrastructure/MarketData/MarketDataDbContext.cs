using Apex.Infrastructure.MarketData.Entities;
using Microsoft.EntityFrameworkCore;

namespace Apex.Infrastructure.MarketData;

public sealed class MarketDataDbContext : DbContext
{
    public MarketDataDbContext(DbContextOptions<MarketDataDbContext> options)
        : base(options)
    {
    }

    public DbSet<MarketDataTickEntity> Ticks => Set<MarketDataTickEntity>();
    public DbSet<MarketDataDailyBarEntity> DailyBars => Set<MarketDataDailyBarEntity>();
    public DbSet<IngestionCheckpointEntity> Checkpoints => Set<IngestionCheckpointEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var tick = modelBuilder.Entity<MarketDataTickEntity>();
        tick.ToTable("market_data_ticks");
        tick.HasKey(x => x.Id);
        tick.Property(x => x.Symbol).HasMaxLength(16).IsRequired();
        tick.Property(x => x.Source).HasMaxLength(32).IsRequired();
        tick.Property(x => x.TimestampUtc).IsRequired();
        tick.Property(x => x.Bid).HasPrecision(18, 8);
        tick.Property(x => x.Ask).HasPrecision(18, 8);
        tick.HasIndex(x => new { x.Symbol, x.Source, x.TimestampUtc })
            .IsUnique()
            .HasDatabaseName("IX_ticks_symbol_source_timestamp");

        var bar = modelBuilder.Entity<MarketDataDailyBarEntity>();
        bar.ToTable("market_data_daily_bars");
        bar.HasKey(x => x.Id);
        bar.Property(x => x.Symbol).HasMaxLength(16).IsRequired();
        bar.Property(x => x.Source).HasMaxLength(32).IsRequired();
        bar.Property(x => x.TimestampUtc).IsRequired();
        bar.Property(x => x.Open).HasPrecision(18, 8);
        bar.Property(x => x.High).HasPrecision(18, 8);
        bar.Property(x => x.Low).HasPrecision(18, 8);
        bar.Property(x => x.Close).HasPrecision(18, 8);
        bar.Property(x => x.Volume).HasPrecision(18, 2);
        bar.HasIndex(x => new { x.Symbol, x.Source, x.TimestampUtc })
            .IsUnique()
            .HasDatabaseName("IX_bars_symbol_source_timestamp");

        var checkpoint = modelBuilder.Entity<IngestionCheckpointEntity>();
        checkpoint.ToTable("ingestion_checkpoints");
        checkpoint.HasKey(x => x.Id);
        checkpoint.Property(x => x.Symbol).HasMaxLength(16).IsRequired();
        checkpoint.Property(x => x.Source).HasMaxLength(32).IsRequired();
        checkpoint.Property(x => x.Timeframe).HasMaxLength(16).IsRequired();
        checkpoint.Property(x => x.WatermarkUtc).IsRequired();
        checkpoint.HasIndex(x => new { x.Symbol, x.Source, x.Timeframe })
            .IsUnique()
            .HasDatabaseName("IX_checkpoints_symbol_source_timeframe");
    }
}
