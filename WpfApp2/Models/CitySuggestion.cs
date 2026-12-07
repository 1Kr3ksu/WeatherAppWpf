using System.Globalization;

namespace WpfApp2.Models;

public sealed class CitySuggestion
{
    public string Name { get; set; } = string.Empty;
    public string? Admin1 { get; set; }
    public string? Country { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double? Elevation { get; set; }
    public long? Population { get; set; }

    public string DisplayName
    {
        get
        {
            var location = string.Join(", ",
                new[] { Name, Admin1, Country }
                    .Where(part => !string.IsNullOrWhiteSpace(part)));

            return Population is long population
                ? $"{location} — {population.ToString("N0", CultureInfo.GetCultureInfo("pl-PL"))} mieszkańców"
                : location;
        }
    }

    public string ElevationText => Elevation is double elevation
        ? $"{elevation:0} m n.p.m."
        : "";
}
