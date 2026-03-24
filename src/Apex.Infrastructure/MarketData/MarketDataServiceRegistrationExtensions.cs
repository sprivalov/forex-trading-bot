using Apex.Application.MarketData;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;

namespace Apex.Infrastructure.MarketData;

public static class MarketDataServiceRegistrationExtensions
{
    public static IServiceCollection AddMarketDataIngestion(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment? hostEnvironment = null)
    {
        services.AddOptions<DukascopyHistoricalClientOptions>()
            .Bind(configuration.GetSection("MarketData:Dukascopy"))
            .ValidateOnStart();
        services.AddOptions<TiingoDataAdapterOptions>()
            .Bind(configuration.GetSection("MarketData:Tiingo"))
            .ValidateOnStart();
        services.AddOptions<MarketDataPersistenceOptions>()
            .Bind(configuration.GetSection("MarketData:Persistence"))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<MarketDataPersistenceOptions>, MarketDataPersistenceOptionsValidator>();
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<DukascopyHistoricalClientOptions>>().Value);
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<TiingoDataAdapterOptions>>().Value);
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<MarketDataPersistenceOptions>>().Value);
        var persistenceOptions = configuration.GetSection("MarketData:Persistence").Get<MarketDataPersistenceOptions>() ?? new MarketDataPersistenceOptions();
        if (IsPostgresMode(persistenceOptions))
        {
            services.AddDbContextFactory<MarketDataDbContext>(options =>
                options.UseNpgsql(persistenceOptions.ConnectionString));
        }

        services.AddSingleton<DukascopyPayloadDecoder>();

        var useMock = configuration.GetValue<bool>("MarketData:Dukascopy:UseMock", false);
        if (useMock)
        {
            ValidateUseMockEnvironment("Dukascopy", "MarketData:Dukascopy", configuration, hostEnvironment);

            services.AddSingleton<IDukascopyHistoricalClient>(sp =>
            {
                var options = sp.GetRequiredService<IOptions<DukascopyHistoricalClientOptions>>().Value;
                return new FixtureDukascopyHistoricalClient(
                    options.FixtureDirectory,
                    sp.GetRequiredService<ILogger<FixtureDukascopyHistoricalClient>>());
            });
        }
        else
        {
            services.AddHttpClient<IDukascopyHistoricalClient, DukascopyHistoricalHttpClient>((sp, client) =>
            {
                var options = sp.GetRequiredService<IOptions<DukascopyHistoricalClientOptions>>().Value;
                client.BaseAddress = new Uri(options.BaseUrl, UriKind.Absolute);
            });
        }
        var tiingoUseMock = configuration.GetValue<bool>("MarketData:Tiingo:UseMock", false);
        if (tiingoUseMock)
        {
            ValidateUseMockEnvironment("Tiingo", "MarketData:Tiingo", configuration, hostEnvironment);

            services.AddSingleton<IMarketDataProvider>(sp =>
            {
                var options = sp.GetRequiredService<IOptions<TiingoDataAdapterOptions>>().Value;
                return new FixtureTiingoDataAdapter(
                    options.FixtureDirectory,
                    sp.GetRequiredService<ILogger<FixtureTiingoDataAdapter>>());
            });
        }
        else
        {
            services.AddHttpClient<TiingoDataAdapter>((sp, client) =>
            {
                var options = sp.GetRequiredService<IOptions<TiingoDataAdapterOptions>>().Value;
                client.BaseAddress = new Uri("https://api.tiingo.com", UriKind.Absolute);
                if (options.MaxRetries < 0 || options.MaxRequestsPerSecond <= 0)
                {
                    throw new OptionsValidationException(
                        nameof(TiingoDataAdapterOptions),
                        typeof(TiingoDataAdapterOptions),
                        ["Tiingo options must provide non-negative retries and positive rate limits."]);
                }
            });
            services.AddSingleton<IMarketDataProvider>(sp =>
                sp.GetRequiredService<TiingoDataAdapter>());
        }

        services.AddSingleton<IMarketDataProvider, DukascopyDataAdapter>();
        services.AddSingleton<HistoricalIngestionOrchestrator>(sp =>
        {
            var providers = sp.GetServices<IMarketDataProvider>().ToArray();
            var primary = providers.Single(x => x.Source == MarketDataSource.Primary);
            var secondary = providers.Single(x => x.Source == MarketDataSource.Secondary);
            return new HistoricalIngestionOrchestrator(
                primary,
                secondary,
                sp.GetRequiredService<IIngestionPersistenceCoordinator>(),
                sp.GetRequiredService<IIngestionCheckpointRepository>(),
                sp.GetRequiredService<IIngestionObservabilitySink>());
        });
        services.AddSingleton<ITimeSeriesRepository>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<MarketDataPersistenceOptions>>().Value;
            return CreateTimeSeriesRepository(sp, options);
        });
        services.AddSingleton<IIngestionCheckpointRepository>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<MarketDataPersistenceOptions>>().Value;
            return CreateCheckpointRepository(sp, options);
        });
        services.AddSingleton<IIngestionPersistenceCoordinator>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<MarketDataPersistenceOptions>>().Value;
            if (IsPostgresMode(options))
            {
                return new EfIngestionPersistenceCoordinator(() => sp.GetRequiredService<IDbContextFactory<MarketDataDbContext>>().CreateDbContext());
            }

            return new IngestionPersistenceCoordinator(
                sp.GetRequiredService<ITimeSeriesRepository>(),
                sp.GetRequiredService<IIngestionCheckpointRepository>());
        });
        services.AddSingleton<IMarketDataValidator, MarketDataValidator>();
        services.AddSingleton<DatasetAssemblyService>();
        services.AddSingleton<IIngestionObservabilitySink, InMemoryIngestionObservabilitySink>();
        return services;
    }

    private static bool IsFileMode(MarketDataPersistenceOptions options)
        => string.Equals(options.Mode, MarketDataPersistenceModes.File, StringComparison.OrdinalIgnoreCase);

    private static bool IsPostgresMode(MarketDataPersistenceOptions options)
        => string.Equals(options.Mode, MarketDataPersistenceModes.Postgres, StringComparison.OrdinalIgnoreCase);

    private static ITimeSeriesRepository CreateTimeSeriesRepository(IServiceProvider serviceProvider, MarketDataPersistenceOptions options)
    {
        if (IsPostgresMode(options))
        {
            return new EfTimeSeriesRepository(
                () => serviceProvider.GetRequiredService<IDbContextFactory<MarketDataDbContext>>().CreateDbContext());
        }

        return IsFileMode(options)
            ? new FileTimeSeriesRepository(options.DataDirectory)
            : new InMemoryTimeSeriesRepository();
    }

    private static IIngestionCheckpointRepository CreateCheckpointRepository(IServiceProvider serviceProvider, MarketDataPersistenceOptions options)
    {
        if (IsPostgresMode(options))
        {
            return new EfIngestionCheckpointRepository(
                () => serviceProvider.GetRequiredService<IDbContextFactory<MarketDataDbContext>>().CreateDbContext());
        }

        return IsFileMode(options)
            ? new FileIngestionCheckpointRepository(options.DataDirectory)
            : new InMemoryIngestionCheckpointRepository();
    }

    private static void ValidateUseMockEnvironment(
        string sourceName,
        string configPrefix,
        IConfiguration configuration,
        IHostEnvironment? hostEnvironment)
    {
        string envName;
        if (hostEnvironment is not null)
        {
            envName = hostEnvironment.EnvironmentName;
        }
        else
        {
            var allowWithoutHostEnv = configuration.GetValue<bool>($"{configPrefix}:AllowUseMockWithoutHostEnv", false);
            if (!allowWithoutHostEnv)
            {
                throw new InvalidOperationException(
                    $"MarketData:{sourceName}:UseMock requires IHostEnvironment to be passed to AddMarketDataIngestion. " +
                    "Pass builder.Environment from the host builder. " +
                    $"Set {configPrefix}:AllowUseMockWithoutHostEnv=true only in test scenarios where IHostEnvironment is unavailable.");
            }
            envName = configuration.GetValue<string>("Environment", "Production") ?? "Production";
        }

        if (!string.Equals(envName, "Development", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"MarketData:{sourceName}:UseMock is only allowed when Environment is Development. " +
                "Do not enable UseMock in production or staging.");
        }
    }
}
