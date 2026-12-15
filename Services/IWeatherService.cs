using AzureWeatherApi.Models;

namespace AzureWeatherApi.Services
{
    public interface IWeatherService
    {
        Task<WeatherResponse?> GetCurrentWeatherAsync (double lat, double lon);
    }
}
