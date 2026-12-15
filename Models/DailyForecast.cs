namespace AzureWeatherApi.Models
{
    public record DailyForecast(
        DateOnly Date,
        string Condition,
        int IconCode,
        double HighTemp,
        double LowTemp,
        int PrecipitationProbability
    );
}
