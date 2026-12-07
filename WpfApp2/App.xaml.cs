using System;
using System.Net.Http;
using System.Windows;
using WpfApp2.Services;

namespace WpfApp2
{
    public partial class App : Application
    {
        private readonly HttpClient _httpClient;
        private readonly WeatherApiService _weatherApiService;
        private readonly GeocodingService _geocodingService;

        public App()
        {
            _httpClient = new HttpClient();
            _weatherApiService = new WeatherApiService(
                _httpClient,
                "3ec7bebea7ca4ccfa0670749250512");
            _geocodingService = new GeocodingService(_httpClient);
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            var mainWindow = new MainWindow(
                _weatherApiService,
                _geocodingService);
            MainWindow = mainWindow;
            mainWindow.Show();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _httpClient.Dispose();
            base.OnExit(e);
        }
    }
}
