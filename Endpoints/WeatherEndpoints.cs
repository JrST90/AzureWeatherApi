using AzureWeatherApi.Models;
using System.Text.Json;
using System.Web;

namespace AzureWeatherApi.Endpoints
{
    public static class WeatherEndpoints
    {
        public static void MapWeatherEndpoints (this WebApplication app)
        {
            // Call Azure Maps and return real weather JSON.
            app.MapGet("/api/weather", async (double lat, double lon, IHttpClientFactory factory, IConfiguration config) =>
            {
                // Validate latitude and longitude before spending an API call.
                if (lat < -90 || lat > 90 || lon < -180 || lon > 180)
                    return Results.BadRequest("Latitude must be between -90 and 90, Longitude must be between -180 and 180.");

                var apiKey = config["AzureMaps:SubscriptionKey"]?.Trim();

                if (string.IsNullOrWhiteSpace(apiKey))
                    return Results.Problem("Server configuration error.");

                // Build the URL, define scheme, host, and path.
                var uriBuilder = new UriBuilder
                {
                    Scheme = "https",
                    Host = "atlas.microsoft.com",
                    Path = "weather/currentConditions/json"
                };

                // Build the query string.
                var query = HttpUtility.ParseQueryString(string.Empty);

                query["api-version"] = "1.1";

                query["query"] = $"{lat},{lon}";

                query["unit"] = "imperial";

                query["subscription-key"] = apiKey.Trim();

                uriBuilder.Query = query.ToString();

                // Create an HTTP client and build the offical Azure Maps URL.
                var client = factory.CreateClient();

                // Extract the finished Uri object.
                Uri finalUri = uriBuilder.Uri;

                using var request = new HttpRequestMessage(HttpMethod.Get, finalUri);

                // Catch network timeout, DNS failures, and empty or malformed JSON.
                try
                {
                    // Send the request to Microsoft and wait for a reply.
                    using var response = await client.SendAsync(request);

                    if (!response.IsSuccessStatusCode)
                        return Results.Problem("Unable to retrieve weather data from upstream provider.");

                    // Read the JSON text from Azure and pass it straight back to the browser.
                    var weatherJson = await response.Content.ReadAsStringAsync();

                    using var doc = JsonDocument.Parse(weatherJson);

                    if (!doc.RootElement.TryGetProperty("results", out var results) || results.GetArrayLength() == 0)
                        return Results.NotFound("No weather data available for the specified coordinates.");

                    var current = results[0];

                    var cleanWeather = new WeatherResponse(
                        Condition: current.GetProperty("phrase").GetString() ?? "Unknown",
                        IconCode: current.GetProperty("iconCode").GetInt32(),
                        Temperature: current.GetProperty("temperature").GetProperty("value").GetDouble(),
                        FeelsLike: current.GetProperty("realFeelTemperature").GetProperty("value").GetDouble(),
                        Humidity: current.GetProperty("relativeHumidity").GetInt32(),
                        WindSpeed: current.GetProperty("wind").GetProperty("speed").GetProperty("value").GetDouble()
                    );

                    return Results.Ok(cleanWeather);
                }
                catch (HttpRequestException)
                {
                    return Results.Problem("Network error while contacting weather service.");
                }
                catch (JsonException)
                {
                    return Results.Problem("Received invalid data format from weather service.");
                }
            })

            // Add 15 minute Caching rule to endpoint.
            .CacheOutput(policy => policy
                .Expire(TimeSpan.FromMinutes(15))
                .SetVaryByQuery("lat", "lon"));
        }
    }
}
