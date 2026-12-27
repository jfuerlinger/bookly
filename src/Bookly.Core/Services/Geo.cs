namespace Bookly.Core.Services;

public readonly record struct GeoPoint(double Latitude, double Longitude);

public static class Geo
{
    public const double KmPerDegree = 111.2;

    /// <summary>
    /// About one kilometre. What is not stored cannot leak, and distances to several made-up
    /// locations cannot be combined into an address.
    /// </summary>
    public static double Round(double degrees) => Math.Round(degrees, 2);

    /// <summary>Whole kilometres, never less than one.</summary>
    public static int DistanceKm(GeoPoint from, GeoPoint to)
    {
        var (lat1, lat2) = (double.DegreesToRadians(from.Latitude), double.DegreesToRadians(to.Latitude));
        var dLat = Math.Sin((lat2 - lat1) / 2);
        var dLon = Math.Sin(double.DegreesToRadians(to.Longitude - from.Longitude) / 2);
        var a = dLat * dLat + Math.Cos(lat1) * Math.Cos(lat2) * dLon * dLon;
        return Math.Max(1, (int)Math.Round(2 * 6371 * Math.Asin(Math.Min(1, Math.Sqrt(a)))));
    }
}
