using System.Text.RegularExpressions;

namespace Apex.Infrastructure.Fix;

internal static class FixSensitiveTagMasker
{
    private static readonly Regex SensitiveTagRegex = new(@"(?<=^|[\u0001\|])(554|96)=([^\u0001\|]*)", RegexOptions.Compiled);

    public static string Mask(string payload)
    {
        return SensitiveTagRegex.Replace(payload, static match => $"{match.Groups[1].Value}=***");
    }
}
