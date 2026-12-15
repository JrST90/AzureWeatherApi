using System.Text.Json;
using AzureWeatherApi.Services;

namespace AzureWeatherApi.Endpoints
{
    public static class WeatherEndpoints
    {
        public static void MapWeatherEndpoints (this WebApplication app)
        {
            var group = app.MapGroup("/api/weather");

            // Call Azure Maps and return real weather JSON.
            group.MapGet("", async (double lat, double lon, IWeatherService weatherService) =>
            {
                // Validate latitude and longitude before spending an API call.
                if (lat < -90 || lat > 90 || lon < -180 || lon > 180)
                    return Results.BadRequest("Latitude must be between -90 and 90, Longitude must be between -180 and 180.");

                // Catch network timeout, DNS failures, and empty or malformed JSON.
                try
                {
                    var cleanWeather = await weatherService.GetCurrentWeatherAsync(lat, lon);

                    return cleanWeather is not null ? Results.Ok(cleanWeather) : Results.NotFound("No weather data available for the specified coordinates.");
                }
                catch (InvalidOperationException)
                {
                    return Results.Problem("Server configuration error.");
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

            group.MapGet("/forecast", async (double lat, double lon, IWeatherService weatherService) =>
            {
                // Validate latitude and longitude before spending an API call.
                if (lat < -90 || lat > 90 || lon < -180 || lon > 180)
                    return Results.BadRequest("Latitude must be between -90 and 90, Longitude must be between -180 and 180.");

                // Catch network timeout, DNS failures, and empty or malformed JSON.
                try
                {
                    var forecast = await weatherService.GetFiveDayForecastAsync(lat, lon);

                    return forecast.Count > 0 ? Results.Ok(forecast) : Results.NotFound("No weather data available for the specified coordinates.");
                }
                catch (InvalidOperationException)
                {
                    return Results.Problem("Server configuration error.");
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
            // Add 30 minute Caching rule to endpoint.
            .CacheOutput(policy => policy
                .Expire(TimeSpan.FromMinutes(30))
                .SetVaryByQuery("lat", "lon"));
        }
    }
}
