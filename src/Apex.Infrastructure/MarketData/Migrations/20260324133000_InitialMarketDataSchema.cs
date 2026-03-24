using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Apex.Infrastructure.MarketData.Migrations;

public partial class InitialMarketDataSchema : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ingestion_checkpoints",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Symbol = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Source = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Timeframe = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                WatermarkUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ingestion_checkpoints", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "market_data_daily_bars",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Symbol = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Source = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                TimestampUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Open = table.Column<decimal>(type: "numeric(18,8)", precision: 18, scale: 8, nullable: false),
                High = table.Column<decimal>(type: "numeric(18,8)", precision: 18, scale: 8, nullable: false),
                Low = table.Column<decimal>(type: "numeric(18,8)", precision: 18, scale: 8, nullable: false),
                Close = table.Column<decimal>(type: "numeric(18,8)", precision: 18, scale: 8, nullable: false),
                Volume = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_market_data_daily_bars", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "market_data_ticks",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Symbol = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Source = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                TimestampUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Bid = table.Column<decimal>(type: "numeric(18,8)", precision: 18, scale: 8, nullable: false),
                Ask = table.Column<decimal>(type: "numeric(18,8)", precision: 18, scale: 8, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_market_data_ticks", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_bars_symbol_source_timestamp",
            table: "market_data_daily_bars",
            columns: new[] { "Symbol", "Source", "TimestampUtc" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_checkpoints_symbol_source_timeframe",
            table: "ingestion_checkpoints",
            columns: new[] { "Symbol", "Source", "Timeframe" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ticks_symbol_source_timestamp",
            table: "market_data_ticks",
            columns: new[] { "Symbol", "Source", "TimestampUtc" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "ingestion_checkpoints");
        migrationBuilder.DropTable(name: "market_data_daily_bars");
        migrationBuilder.DropTable(name: "market_data_ticks");
    }
}
