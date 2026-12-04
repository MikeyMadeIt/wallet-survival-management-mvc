using System.Globalization;

namespace WalletSurvivalManagement.Web.Models;

/// <summary>Converts and formats monetary values stored as whole cents.</summary>
public static class Money
{
    private static readonly CultureInfo PhilippineCulture = CultureInfo.GetCultureInfo("en-PH");

    /// <summary>Converts pesos to cents, rounding any fractional cent away from zero.</summary>
    public static long ToCents(decimal amountInPesos)
    {
        var roundedCents = decimal.Round(amountInPesos * 100m, 0, MidpointRounding.AwayFromZero);
        return checked((long)roundedCents);
    }

    public static decimal ToPesos(long amountInCents) => amountInCents / 100m;

    public static string Format(long amountInCents) =>
        ToPesos(amountInCents).ToString("C", PhilippineCulture);
}
