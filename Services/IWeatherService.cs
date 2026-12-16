using AzureWeatherApi.Models;

namespace AzureWeatherApi.Services
{
    public interface IWeatherService
    {
        Task<WeatherResponse?> GetCurrentWeatherAsync (double lat, double lon);

        Task<List<DailyForecast>> GetFiveDayForecastAsync (double lat, double lon);

        Task<CitySearchResult?> SearchCityAsync (string query);
    }
}
