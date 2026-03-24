using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Apex.Domain.Risk;

namespace Apex.Application.Risk;

public static class RiskTransitionHashBuilder
{
    public static string Compute(RiskStateSnapshot snapshot, RiskReasonCode reasonCode)
    {
        var canonical = string.Create(
            CultureInfo.InvariantCulture,
            $"{snapshot.ScopeKey}|{(int)snapshot.SystemState}|{snapshot.DailyLoss}|{snapshot.StartingDailyBalance}|{snapshot.MonthlyProfit}|{snapshot.StartingMonthlyBalance}|{snapshot.EffectiveMaxRiskPct}|{snapshot.Version}|{snapshot.UpdatedAtUtc:O}|{(int?)snapshot.LockReason}|{(int)reasonCode}");
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
