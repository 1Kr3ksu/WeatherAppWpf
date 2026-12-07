using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Threading;
using WpfApp2.Models;
using WpfApp2.Services;
using System.Text.Json;
using System.Threading;

namespace WpfApp2.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly WeatherApiService _weatherApiService;
    private readonly GeocodingService _geocodingService;
    private readonly DispatcherTimer _clockTimer;
    private readonly DispatcherTimer _suggestionTimer;
    private CancellationTokenSource? _suggestionSearchCts;
    private bool _isApplyingCitySuggestion;

    private string _city = string.Empty;
    private CitySuggestion? _selectedCitySuggestion;
    private string _suggestionError = string.Empty;
    private string _loadedCity = string.Empty;
    private double? _loadedElevation;
    private WeatherResponse? _weather;
    private bool _isLoading;
    private string _errorMessage = string.Empty;
    private DateTime? _lastLoadedAt;

    public MainViewModel(
        WeatherApiService weatherApiService,
        GeocodingService geocodingService)
    {
        _weatherApiService = weatherApiService;
        _geocodingService = geocodingService;

        _suggestionTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };
        _suggestionTimer.Tick += async (sender, e) =>
        {
            _suggestionTimer.Stop();
            await SearchCitySuggestionsAsync();
        };

        // Zegar aktualizuje się co 30 sekund
        _clockTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(30)
        };

        _clockTimer.Tick += (sender, e) =>
        {
            if (HasLoadedWeather)
            {
                OnPropertyChanged(nameof(ApiTime));
                OnPropertyChanged(nameof(ApiDate));
            }
        };

        _clockTimer.Start();
    }

    public string City
    {
        get => _city;
        set
        {
            if (!SetProperty(ref _city, value))
                return;

            if (_isApplyingCitySuggestion)
                return;

            if (SelectedCitySuggestion is not null)
                SelectedCitySuggestion = null;

            _suggestionTimer.Stop();
            _suggestionSearchCts?.Cancel();
            CitySuggestions.Clear();
            OnPropertyChanged(nameof(HasCitySuggestions));
            SuggestionError = string.Empty;

            if (value.Trim().Length >= 3)
                _suggestionTimer.Start();
        }
    }

    public CitySuggestion? SelectedCitySuggestion
    {
        get => _selectedCitySuggestion;
        private set => SetProperty(ref _selectedCitySuggestion, value);
    }

    public string SuggestionError
    {
        get => _suggestionError;
        private set => SetProperty(ref _suggestionError, value);
    }

    public ObservableCollection<CitySuggestion> CitySuggestions { get; } = new();

    public bool HasCitySuggestions => CitySuggestions.Count > 0;

    public string LoadedCity
    {
        get => _loadedCity;
        private set => SetProperty(ref _loadedCity, value);
    }

    public string LoadedElevationText => _loadedElevation is double elevation
        ? $"{elevation:0} m n.p.m."
        : string.Empty;

    public WeatherResponse? Weather
    {
        get => _weather;
        set
        {
            if (!SetProperty(ref _weather, value))
                return;

            OnPropertyChanged(nameof(ApiDate));
            OnPropertyChanged(nameof(ApiTime));
            OnPropertyChanged(nameof(HasLoadedWeather));
        }
    }

    // Informacja, czy pogoda została już pobrana
    public bool HasLoadedWeather => Weather != null;

    // Data widoczna dopiero po pobraniu pogody
    public string ApiDate =>
        HasLoadedWeather
            ? DateTime.Now.ToString(
                "dddd, d MMMM yyyy",
                CultureInfo.CurrentCulture)
            : string.Empty;

    // Godzina widoczna dopiero po pobraniu pogody
    public string ApiTime
    {
        get
        {
            if (Weather is null || LastLoadedAt is not DateTime loadedAt ||
                !DateTime.TryParseExact(
                    Weather.Location.Localtime,
                    "yyyy-MM-dd HH:mm",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var cityTime))
            {
                return string.Empty;
            }

            try
            {
                var timeZone = TimeZoneInfo.FindSystemTimeZoneById(
                    Weather.Location.TzId);
                return TimeZoneInfo.ConvertTime(
                        DateTimeOffset.UtcNow,
                        timeZone)
                    .ToString("HH:mm:ss", CultureInfo.CurrentCulture);
            }
            catch (TimeZoneNotFoundException)
            {
                return GetEstimatedCityTime(cityTime, loadedAt);
            }
            catch (InvalidTimeZoneException)
            {
                return GetEstimatedCityTime(cityTime, loadedAt);
            }
        }
    }

    private static string GetEstimatedCityTime(
        DateTime cityTime,
        DateTime loadedAt) =>
        cityTime.Add(DateTime.Now - loadedAt)
            .ToString("HH:mm:ss", CultureInfo.CurrentCulture);

    public bool IsLoading
    {
        get => _isLoading;
        set
        {
            if (!SetProperty(ref _isLoading, value))
                return;

            OnPropertyChanged(nameof(LoadStatus));
        }
    }

    public DateTime? LastLoadedAt
    {
        get => _lastLoadedAt;
        private set
        {
            if (!SetProperty(ref _lastLoadedAt, value))
                return;

            OnPropertyChanged(nameof(LoadStatus));
            OnPropertyChanged(nameof(ApiTime));
        }
    }

    // Godzina ostatniego udanego pobrania
    public string LoadStatus => IsLoading
        ? "Ładowanie"
        : LastLoadedAt is DateTime loadedAt
            ? $"Pobrano o {loadedAt:HH:mm:ss}"
            : string.Empty;

    public string ErrorMessage
    {
        get => _errorMessage;
        set => SetProperty(ref _errorMessage, value);
    }

    public ObservableCollection<ForecastDay> Forecast { get; } = new();

    public void SelectCitySuggestion(CitySuggestion suggestion)
    {
        SelectedCitySuggestion = suggestion;
        _isApplyingCitySuggestion = true;
        City = suggestion.Name;
        _isApplyingCitySuggestion = false;

        _suggestionTimer.Stop();
        _suggestionSearchCts?.Cancel();
        CitySuggestions.Clear();
        OnPropertyChanged(nameof(HasCitySuggestions));
        SuggestionError = string.Empty;
    }

    private async Task SearchCitySuggestionsAsync()
    {
        var query = City.Trim();
        if (query.Length < 3)
            return;

        _suggestionSearchCts?.Cancel();
        _suggestionSearchCts?.Dispose();
        _suggestionSearchCts = new CancellationTokenSource();
        var cancellationToken = _suggestionSearchCts.Token;

        try
        {
            var suggestions = await _geocodingService.SearchCitiesAsync(
                query,
                cancellationToken);

            if (cancellationToken.IsCancellationRequested ||
                !string.Equals(query, City.Trim(), StringComparison.Ordinal))
            {
                return;
            }

            CitySuggestions.Clear();
            foreach (var suggestion in suggestions)
                CitySuggestions.Add(suggestion);

            OnPropertyChanged(nameof(HasCitySuggestions));
            SuggestionError = string.Empty;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (HttpRequestException)
        {
            if (!cancellationToken.IsCancellationRequested)
                SuggestionError = "Nie udało się pobrać podpowiedzi miast.";
        }
        catch (JsonException)
        {
            if (!cancellationToken.IsCancellationRequested)
                SuggestionError = "Otrzymano nieprawidłowe podpowiedzi miast.";
        }
        catch (InvalidOperationException)
        {
            if (!cancellationToken.IsCancellationRequested)
                SuggestionError = "Otrzymano nieprawidłowe podpowiedzi miast.";
        }
    }

    public async Task LoadWeatherAsync()
    {
        ErrorMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(City))
        {
            ErrorMessage = "Wpisz nazwę miasta.";
            return;
        }

        var requestedCity = City.Trim();
        var selectedSuggestion = SelectedCitySuggestion;
        var weatherQuery = selectedSuggestion is not null &&
                           string.Equals(
                               selectedSuggestion.Name,
                               requestedCity,
                               StringComparison.Ordinal)
            ? selectedSuggestion.Latitude.ToString(CultureInfo.InvariantCulture) + "," +
              selectedSuggestion.Longitude.ToString(CultureInfo.InvariantCulture)
            : requestedCity;

        IsLoading = true;

        try
        {
            // Opóźnienie ładowania 2 sekundy
            await Task.Delay(TimeSpan.FromSeconds(2));

            // Pobieranie aktualnej pogody
            var weather = await _weatherApiService
                .GetCurrentWeatherAsync(weatherQuery);

            LoadedCity = requestedCity;
            Weather = weather;
            _loadedElevation = selectedSuggestion?.Elevation;
            OnPropertyChanged(nameof(LoadedElevationText));

            LastLoadedAt = DateTime.Now;

            try
            {
                await LoadForecastAsync(weatherQuery);
            }
            catch (HttpRequestException)
            {
                ErrorMessage =
                    "Pobrano aktualną pogodę, ale nie udało się pobrać prognozy.";
            }
            catch (InvalidOperationException)
            {
                ErrorMessage =
                    "Pobrano aktualną pogodę, ale dane prognozy są nieprawidłowe.";
            }
        }
        catch (HttpRequestException)
        {
            ErrorMessage = "Nie udało się pobrać pogody";
        }
        catch (InvalidOperationException)
        {
            ErrorMessage = "Nie udało się pobrać pogody";
        }
        catch (JsonException)
        {
            ErrorMessage = "Nie udało się pobrać pogody";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task LoadForecastAsync(string city)
    {
        var days = await _weatherApiService.GetForecastAsync(city);

        Forecast.Clear();

        foreach (var day in days)
        {
            Forecast.Add(day);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool SetProperty<T>(
        ref T field,
        T value,
        [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        OnPropertyChanged(propertyName);

        return true;
    }

    private void OnPropertyChanged(
        [CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(
            this,
            new PropertyChangedEventArgs(propertyName));
    }
}
