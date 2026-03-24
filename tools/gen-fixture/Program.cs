// DS-6: Deterministic fixture generator for Dukascopy and Tiingo.
// Usage: dotnet run -- --seed 42 [--output data/fixtures]
// Output: data/fixtures/dukascopy/EURUSD/20260101-20260107.csv
//         data/fixtures/tiingo/EURUSD/tiingo-daily.json

const int SeedDefault = 42;
const int DukascopyRowCount = 1000;
const decimal BidMin = 1.08m;
const decimal BidMax = 1.12m;
const decimal AskSpread = 0.00010m;
const int TickIntervalMs = 605_000; // ~10 min
const int TiingoBarCount = 30;
const int TiingoVolume = 50000;

var seed = SeedDefault;
var outputRoot = "data/fixtures";

for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--seed" && i + 1 < args.Length)
    {
        if (!int.TryParse(args[++i], out seed))
        {
            Console.Error.WriteLine("Usage: dotnet run -- [--seed <int>] [--output <dir>]");
            Environment.Exit(1);
        }
    }
    else if (args[i] == "--output" && i + 1 < args.Length)
    {
        outputRoot = args[++i];
    }
}

var baseDir = Path.GetFullPath(Directory.GetCurrentDirectory());
var resolvedOutput = Path.GetFullPath(Path.Combine(baseDir, outputRoot));
if (!resolvedOutput.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase))
{
    Console.Error.WriteLine("Output path must be within the current directory.");
    Environment.Exit(1);
}
outputRoot = resolvedOutput;

var rng = new Random(seed);

// 1. Generate Dukascopy CSV (2026-01-01 00:00 UTC through 2026-01-07, ~10 min spacing)
var epoch = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
var dukascopyLines = new List<string>();
var currentMs = epoch.ToUnixTimeMilliseconds();
var lastTickBidByDate = new Dictionary<DateOnly, decimal>();

for (var row = 0; row < DukascopyRowCount; row++)
{
    var t = (double)(row + 1) / DukascopyRowCount;
    var bid = BidMin + (BidMax - BidMin) * (decimal)(rng.NextDouble() * 0.5 + 0.5 * t);
    bid = Math.Round(bid, 5);
    var ask = bid + AskSpread;

    var date = DateTimeOffset.FromUnixTimeMilliseconds(currentMs).UtcDateTime;
    var dateOnly = DateOnly.FromDateTime(date);
    lastTickBidByDate[dateOnly] = bid;

    dukascopyLines.Add(FormattableString.Invariant($"{currentMs},{bid},{ask}"));
    currentMs += TickIntervalMs;
}

var dukascopyDir = Path.Combine(outputRoot, "dukascopy", "EURUSD");
Directory.CreateDirectory(dukascopyDir);
var dukascopyPath = Path.Combine(dukascopyDir, "20260101-20260107.csv");
await File.WriteAllLinesAsync(dukascopyPath, dukascopyLines);
Console.WriteLine($"Wrote {dukascopyPath} ({dukascopyLines.Count} rows)");

// 2. Generate Tiingo JSON (30 bars Jan 1–30, closes aligned with Dukascopy for Jan 1–7)
var tiingoBars = new List<object>();

for (var d = 1; d <= TiingoBarCount; d++)
{
    var date = new DateOnly(2026, 1, d);
    decimal open, high, low, close;

    if (lastTickBidByDate.TryGetValue(date, out var dukascopyClose))
    {
        close = dukascopyClose;
        open = close - (decimal)((rng.NextDouble() - 0.5) * 0.004);
        high = decimal.Max(open, close) + (decimal)(rng.NextDouble() * 0.002);
        low = decimal.Min(open, close) - (decimal)(rng.NextDouble() * 0.002);
    }
    else
    {
        var basePrice = 1.095m + (d - 1) * 0.0008m + (decimal)(rng.NextDouble() * 0.002);
        open = Math.Round(basePrice, 3);
        high = Math.Round(open + 0.005m, 3);
        low = Math.Round(open - 0.003m, 3);
        close = Math.Round(open + 0.002m, 3);
    }

    open = Math.Round(open, 3);
    high = Math.Round(high, 3);
    low = Math.Round(low, 3);
    close = Math.Round(close, 3);

    tiingoBars.Add(new
    {
        date = date.ToString("yyyy-MM-dd"),
        open,
        high,
        low,
        close,
        volume = TiingoVolume
    });
}

var tiingoDir = Path.Combine(outputRoot, "tiingo", "EURUSD");
Directory.CreateDirectory(tiingoDir);
var tiingoPath = Path.Combine(tiingoDir, "tiingo-daily.json");
var tiingoJson = System.Text.Json.JsonSerializer.Serialize(tiingoBars, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
await File.WriteAllTextAsync(tiingoPath, tiingoJson);
Console.WriteLine($"Wrote {tiingoPath} ({tiingoBars.Count} bars)");
