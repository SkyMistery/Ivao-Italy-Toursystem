using Microsoft.EntityFrameworkCore;
using TourSystem.Application.Authoring;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.Infrastructure.Authoring;

/// <summary>
/// L'implementazione della porta <see cref="IAirportLookup"/> sulla cache
/// aeroporti. Carica una volta sola: un'importazione confronta migliaia di
/// codici, e una query per ognuno sarebbe migliaia di query.
/// </summary>
internal sealed class AirportCacheLookup(TourSystemDbContext db) : IAirportLookup
{
    private Dictionary<string, GeoPoint>? _cache;

    public bool TryGetPosition(string icao, out GeoPoint position)
    {
        _cache ??= db.Airports
            .Select(a => new { a.Icao, a.Lat, a.Lon })
            .AsNoTracking()
            .ToDictionary(a => a.Icao, a => new GeoPoint(a.Lat, a.Lon), StringComparer.OrdinalIgnoreCase);

        return _cache.TryGetValue(icao, out position);
    }
}
