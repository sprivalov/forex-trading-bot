using Apex.Infrastructure.MarketData.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

#nullable disable

namespace Apex.Infrastructure.MarketData.Migrations;

[DbContext(typeof(MarketDataDbContext))]
partial class MarketDataDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
#pragma warning disable 612, 618
        modelBuilder
            .HasAnnotation("ProductVersion", "10.0.0");

        modelBuilder.Entity("Apex.Infrastructure.MarketData.Entities.IngestionCheckpointEntity", b =>
            {
                b.Property<int>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("integer");

                b.Property<string>("Source")
                    .IsRequired()
                    .HasMaxLength(32)
                    .HasColumnType("character varying(32)");

                b.Property<string>("Symbol")
                    .IsRequired()
                    .HasMaxLength(16)
                    .HasColumnType("character varying(16)");

                b.Property<string>("Timeframe")
                    .IsRequired()
                    .HasMaxLength(16)
                    .HasColumnType("character varying(16)");

                b.Property<DateTime>("WatermarkUtc")
                    .HasColumnType("timestamp with time zone");

                b.HasKey("Id");

                b.HasIndex("Symbol", "Source", "Timeframe")
                    .IsUnique()
                    .HasDatabaseName("IX_checkpoints_symbol_source_timeframe");

                b.ToTable("ingestion_checkpoints");
            });

        modelBuilder.Entity("Apex.Infrastructure.MarketData.Entities.MarketDataDailyBarEntity", b =>
            {
                b.Property<long>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("bigint");

                b.Property<decimal>("Close")
                    .HasPrecision(18, 8)
                    .HasColumnType("numeric(18,8)");

                b.Property<decimal>("High")
                    .HasPrecision(18, 8)
                    .HasColumnType("numeric(18,8)");

                b.Property<decimal>("Low")
                    .HasPrecision(18, 8)
                    .HasColumnType("numeric(18,8)");

                b.Property<decimal>("Open")
                    .HasPrecision(18, 8)
                    .HasColumnType("numeric(18,8)");

                b.Property<string>("Source")
                    .IsRequired()
                    .HasMaxLength(32)
                    .HasColumnType("character varying(32)");

                b.Property<string>("Symbol")
                    .IsRequired()
                    .HasMaxLength(16)
                    .HasColumnType("character varying(16)");

                b.Property<DateTime>("TimestampUtc")
                    .HasColumnType("timestamp with time zone");

                b.Property<decimal>("Volume")
                    .HasPrecision(18, 2)
                    .HasColumnType("numeric(18,2)");

                b.HasKey("Id");

                b.HasIndex("Symbol", "Source", "TimestampUtc")
                    .IsUnique()
                    .HasDatabaseName("IX_bars_symbol_source_timestamp");

                b.ToTable("market_data_daily_bars");
            });

        modelBuilder.Entity("Apex.Infrastructure.MarketData.Entities.MarketDataTickEntity", b =>
            {
                b.Property<long>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("bigint");

                b.Property<decimal>("Ask")
                    .HasPrecision(18, 8)
                    .HasColumnType("numeric(18,8)");

                b.Property<decimal>("Bid")
                    .HasPrecision(18, 8)
                    .HasColumnType("numeric(18,8)");

                b.Property<string>("Source")
                    .IsRequired()
                    .HasMaxLength(32)
                    .HasColumnType("character varying(32)");

                b.Property<string>("Symbol")
                    .IsRequired()
                    .HasMaxLength(16)
                    .HasColumnType("character varying(16)");

                b.Property<DateTime>("TimestampUtc")
                    .HasColumnType("timestamp with time zone");

                b.HasKey("Id");

                b.HasIndex("Symbol", "Source", "TimestampUtc")
                    .IsUnique()
                    .HasDatabaseName("IX_ticks_symbol_source_timestamp");

                b.ToTable("market_data_ticks");
            });
#pragma warning restore 612, 618
    }
}
