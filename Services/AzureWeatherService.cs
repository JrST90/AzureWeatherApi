using System.Diagnostics;
using System.Text.Json;
using System.Transactions;
using System.Web;
using AzureWeatherApi.Models;

namespace AzureWeatherApi.Services
{
    public class AzureWeatherService : IWeatherService
    {
        private readonly HttpClient _client;
        private readonly IConfiguration _config;

        public AzureWeatherService (HttpClient client, IConfiguration config)
        {
            _client = client;
            _config = config;
        }

        public async Task<WeatherResponse?> GetCurrentWeatherAsync (double lat, double lon)
        {
            using var doc = await FetchWeatherJsonAsync("weather/currentConditions/json", lat, lon);

            if (!doc.RootElement.TryGetProperty("results", out var results) || results.GetArrayLength() == 0)
                return null;

            var current = results[0];

            return new WeatherResponse(
                Condition: current.GetProperty("phrase").GetString() ?? "Unknown",
                IconCode: current.GetProperty("iconCode").GetInt32(),
                Temperature: current.GetProperty("temperature").GetProperty("value").GetDouble(),
                FeelsLike: current.GetProperty("realFeelTemperature").GetProperty("value").GetDouble(),
                Humidity: current.GetProperty("relativeHumidity").GetInt32(),
                WindSpeed: current.GetProperty("wind").GetProperty("speed").GetProperty("value").GetDouble()
            );
        }

        public async Task<List<DailyForecast>> GetFiveDayForecastAsync(double lat, double lon)
        {
            var extraParams = new Dictionary<string, string>
            {
                ["duration"] = "5"
            };

            using var doc = await FetchWeatherJsonAsync("weather/forecast/daily/json", lat, lon, extraParams);

            if (!doc.RootElement.TryGetProperty("forecasts", out var forecasts) || forecasts.GetArrayLength() == 0)
                return [];

            var results = new List<DailyForecast>();

            foreach (var day in forecasts.EnumerateArray())
            {
                var dateString = day.GetProperty("date").GetString();
                var date = DateOnly.FromDateTime(DateTimeOffset.Parse(dateString!).DateTime);

                var dayDetails = day.GetProperty("day");
                var tempDetails = day.GetProperty("temperature");

                results.Add(new DailyForecast(
                    Date: date,
                    Condition: dayDetails.GetProperty("iconPhrase").GetString() ?? "Unknown",
                    IconCode: dayDetails.GetProperty("iconCode").GetInt32(),
                    HighTemp: tempDetails.GetProperty("maximum").GetProperty("value").GetDouble(),
                    LowTemp: tempDetails.GetProperty("minimum").GetProperty("value").GetDouble(),
                    PrecipitationProbability: dayDetails.GetProperty("precipitationProbability").GetInt32()
                ));
            }
            return results;
        }

        private async Task<JsonDocument> FetchWeatherJsonAsync (
            string relativePath,
            double lat,
            double lon,
            Dictionary<string, string>? additionalParams = null)

        {
            var apiKey = _config["AzureMaps:SubscriptionKey"]?.Trim();

            if (string.IsNullOrWhiteSpace(apiKey))
                throw new InvalidOperationException("Server configuration error.");

            // Build the query string.
            var query = HttpUtility.ParseQueryString(string.Empty);

            query["api-version"] = "1.1";

            query["query"] = $"{lat},{lon}";

            query["unit"] = "imperial";

            query["subscription-key"] = apiKey;

            if (additionalParams is not null)
            {
                foreach (var param in additionalParams)
                {
                    query[param.Key] = param.Value;
                }
            }

            var requestUri = $"{relativePath}?{query}";

            // Send the request to Microsoft and wait for a reply.
            using var response = await _client.GetAsync(requestUri);

            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException($"Unable to retrieve weather data from upstream provider. Returned status code: {response.StatusCode}");

            // Read the JSON text from Azure and pass it straight back to the browser.
            var weatherJson = await response.Content.ReadAsStringAsync();

            return JsonDocument.Parse(weatherJson);
        }
    }
}
