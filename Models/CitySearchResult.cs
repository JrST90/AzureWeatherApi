namespace AzureWeatherApi.Models
{
    public record CitySearchResult(
        string Name,
        double Lat,
        double Lon);
}
