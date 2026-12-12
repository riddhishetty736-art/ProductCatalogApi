namespace ProductCatalogApi.Options;

/// <summary>
/// Cache lifetimes, bound from the "Cache" section of appsettings.json
/// so they can be changed without touching the code.
/// </summary>
public class CacheSettings
{
    public const string SectionName = "Cache";

    public int ProductCacheMinutes { get; set; } = 5;
    public int ReportCacheMinutes { get; set; } = 10;
}
