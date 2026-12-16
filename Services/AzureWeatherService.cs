using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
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

        // Function to deserialize returned JSON results from Azure Weather Maps API into a record for current weather per city results.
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

        // Function to deserialize returned JSON results from Azure Weather Maps API into a record for 5 day forecast results.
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

        // Function to deserialize returned JSON results from Azure Weather Maps API into a record when searching by city.
        public async Task<CitySearchResult?> SearchCityAsync (string query)
        {
            var extraParams = new Dictionary<string, string>
            {
                ["limit"] = "1"
            };

            using var doc = await FetchAzureMapsJsonAsync("search/address/json", query, apiVersion: "1.0", extraParams);

            if (!doc.RootElement.TryGetProperty("results", out var results) || results.GetArrayLength() == 0)
                return null;

            var first = results[0];

            var position = first.GetProperty("position");

            var address = first.GetProperty("address");

            string city;

            string? region = null;

            string displayName;

            // Extract city and region from FetchAzureMapsJsonAsync to pass as CitySearchResult record.
            if (address.TryGetProperty("municipality", out var m) && !string.IsNullOrWhiteSpace(m.GetString()))
            {
                city = m.GetString()!;
            }
            else
            {
                city = query;
            }

            if (address.TryGetProperty("countrySubdivision", out var s) && !string.IsNullOrWhiteSpace(s.GetString()))
            {
                region = s.GetString();
            }

            else if (address.TryGetProperty("county", out var c) && !string.IsNullOrWhiteSpace(c.GetString()))
            {
                region = c.GetString();
            }

            if (!string.IsNullOrWhiteSpace(region))
            {
                displayName = $"{city}, {region}";
            }
            else
            {
                displayName = city;
            }

            return new CitySearchResult(
                Name: displayName,
                Lat: position.GetProperty("lat").GetDouble(),
                Lon: position.GetProperty("lon").GetDouble()
            );
        }

        // Generalized helper function to fetch JSON weather results from Azure Weather Maps API. Returns a JsonDocument with readable attributes.
        private Task<JsonDocument> FetchWeatherJsonAsync (
            string relativePath,
            double lat,
            double lon,
            Dictionary<string, string>? additionalParams = null)
        {
            var weatherParams = new Dictionary<string, string>(additionalParams ?? [])
            {
                ["unit"] = "imperial"
            };

            return FetchAzureMapsJsonAsync(relativePath, $"{lat}, {lon}", apiVersion: "1.1", weatherParams);
        }

        // Function to build HTTP Request with required attributes for Azure Weather Maps API. Returns a JsonDocument with readable attributes.
        private async Task<JsonDocument> FetchAzureMapsJsonAsync(
            string relativePath,
            string queryValue,
            string apiVersion,
            Dictionary<string, string>? additionalParams = null)
        {
            var apiKey = _config["AzureMaps:SubscriptionKey"]?.Trim();

            if (string.IsNullOrWhiteSpace(apiKey))
                throw new InvalidOperationException("Server configuration error.");

            // Build the query string.
            var query = HttpUtility.ParseQueryString(string.Empty);

            query["api-version"] = apiVersion;

            query["query"] = queryValue;

            query["subscription-key"] = apiKey;

            if (additionalParams is not null)
            {
                foreach (var param in additionalParams)
                {
                    query[param.Key] = param.Value;
                }
            }

            // Finalized request Uri.
            var requestUri = $"{relativePath}?{query}";

            // Send the request to Microsoft and wait for a reply.
            using var response = await _client.GetAsync(requestUri);

            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException($"Unable to retrieve weather data from upstream provider. Returned status code: {response.StatusCode}");

            // Read the JSON text from Azure and pass it straight back to the browser.
            var weatherJson = await response.Content.ReadAsStringAsync();

            // Return the JSON query results from Azure Weather Maps API.
            return JsonDocument.Parse(weatherJson);
        }
    }
}
