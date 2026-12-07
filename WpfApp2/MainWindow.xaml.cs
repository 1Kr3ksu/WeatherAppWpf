using System;
using System.Windows;
using System.Windows.Threading;
using Wpf.Ui.Controls;
using WpfApp2.Models;
using WpfApp2.Services;
using WpfApp2.ViewModels;

namespace WpfApp2;

public partial class MainWindow : FluentWindow
{
    private readonly DispatcherTimer _weatherRefreshTimer;

    public MainWindow(
        WeatherApiService weatherApiService,
        GeocodingService geocodingService)
    {
        InitializeComponent();

        DataContext = new MainViewModel(
            weatherApiService,
            geocodingService);

        // Timer odświeżania pogody
        _weatherRefreshTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(30)
        };

        _weatherRefreshTimer.Tick += WeatherRefreshTimer_Tick;
        _weatherRefreshTimer.Start();

    }

    private async void WeatherRefreshTimer_Tick(
        object? sender,
        EventArgs e)
    {
        if (DataContext is MainViewModel viewModel &&
            viewModel.HasLoadedWeather &&
            !viewModel.IsLoading &&
            string.Equals(viewModel.City, viewModel.LoadedCity, StringComparison.Ordinal))
        {
            await viewModel.LoadWeatherAsync();
        }
    }

    private async void CitySuggestionsListBox_SelectionChanged(
        object sender,
        System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (sender is not System.Windows.Controls.ListBox listBox ||
            listBox.SelectedItem is not CitySuggestion suggestion ||
            DataContext is not MainViewModel viewModel)
        {
            return;
        }

        viewModel.SelectCitySuggestion(suggestion);
        await viewModel.LoadWeatherAsync();
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel viewModel)
        {
            return;
        }

        RefreshButton.IsEnabled = false;

        try
        {
            await viewModel.LoadWeatherAsync();
        }
        finally
        {
            RefreshButton.IsEnabled = true;
        }
    }
}