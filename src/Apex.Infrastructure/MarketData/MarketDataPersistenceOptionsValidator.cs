using Microsoft.Extensions.Options;

namespace Apex.Infrastructure.MarketData;

public sealed class MarketDataPersistenceOptionsValidator : IValidateOptions<MarketDataPersistenceOptions>
{
    public ValidateOptionsResult Validate(string? name, MarketDataPersistenceOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.Mode))
        {
            return ValidateOptionsResult.Fail("MarketData:Persistence:Mode is required.");
        }

        if (string.Equals(options.Mode, MarketDataPersistenceModes.Postgres, StringComparison.OrdinalIgnoreCase) &&
            string.IsNullOrWhiteSpace(options.ConnectionString))
        {
            return ValidateOptionsResult.Fail("MarketData:Persistence:ConnectionString is required when Mode=Postgres.");
        }

        if (string.Equals(options.Mode, MarketDataPersistenceModes.File, StringComparison.OrdinalIgnoreCase) &&
            string.IsNullOrWhiteSpace(options.DataDirectory))
        {
            return ValidateOptionsResult.Fail("MarketData:Persistence:DataDirectory is required when Mode=File.");
        }

        return ValidateOptionsResult.Success;
    }
}
