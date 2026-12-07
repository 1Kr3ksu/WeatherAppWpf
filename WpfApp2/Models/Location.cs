using System.Text.Json.Serialization;

namespace WpfApp2.Models;

public sealed class Location
{
    public string Name { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public string Localtime { get; set; } = string.Empty;

    [JsonPropertyName("tz_id")]
    public string TzId { get; set; } = string.Empty;
}
