namespace ProductCatalogApi.Services;

/// <summary>Wraps a value together with whether it came from the cache (used for the X-Cache header).</summary>
public record CacheResult<T>(T Value, bool FromCache);
