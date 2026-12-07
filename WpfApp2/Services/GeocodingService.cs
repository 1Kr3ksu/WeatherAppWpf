using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using WpfApp2.Models;

namespace WpfApp2.Services;

public sealed class GeocodingService
{
    private readonly HttpClient _httpClient;

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    public GeocodingService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<List<CitySuggestion>> SearchCitiesAsync(
        string query,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            throw new ArgumentException(
                "Nazwa miasta nie może być pusta.",
                nameof(query));
        }

        var url =
            "https://geocoding-api.open-meteo.com/v1/search" +
            $"?name={Uri.EscapeDataString(query)}" +
            "&count=8&language=pl&format=json";

        using var response = await _httpClient.GetAsync(
            url, cancellationToken);

        var json = await response.Content.ReadAsStringAsync(
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Open-Meteo Geocoding: błąd {(int)response.StatusCode}: {json}");
        }

        var data = JsonSerializer.Deserialize<GeocodingResponse>(
            json, JsonOptions)
            ?? throw new InvalidOperationException(
                "Open-Meteo zwróciło niepoprawną odpowiedź geokodowania.");

        return data.Results ?? new List<CitySuggestion>();
    }

    private sealed class GeocodingResponse
    {
        [JsonPropertyName("results")]
        public List<CitySuggestion>? Results { get; set; }
    }
}
