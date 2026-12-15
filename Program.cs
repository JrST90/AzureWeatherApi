using AzureWeatherApi.Endpoints;
using AzureWeatherApi.Services;

namespace AzureWeatherApi
{
    public class Program
    {
        public static void Main(string[] args)
        {
            // Create the app builder.
            var builder = WebApplication.CreateBuilder(args);

            // Register HTTPClient so our API can call external web services.
            builder.Services.AddHttpClient<IWeatherService, AzureWeatherService>(client =>
            {
                client.BaseAddress = new Uri("https://atlas.microsoft.com/");
                client.Timeout = TimeSpan.FromSeconds(10);
            });

            // Register Caching service to prevent Azure Maps API call exhuastion.
            builder.Services.AddOutputCache();

            // Register CORS policy so allow external web application to request data from this API.
            builder.Services.AddCors(options =>
            {
                options.AddPolicy("AllowFrontEnd", policy =>
                {
                    policy.AllowAnyOrigin()
                          .AllowAnyHeader()
                          .AllowAnyMethod();
                });
            });

            // Build the actual web application.
            var app = builder.Build();

            // Turn on CORS policy.
            app.UseCors("AllowFrontEnd");

            // Turn on Caching service.
            app.UseOutputCache();

            // Map endpoints.
            app.MapWeatherEndpoints();

            // Start the server and listen for requests.
            app.Run();
        }
    }
}
