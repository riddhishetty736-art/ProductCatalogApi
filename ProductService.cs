using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using ProductCatalogApi.Data;
using ProductCatalogApi.Models;
using ProductCatalogApi.Options;

namespace ProductCatalogApi.Services;

/// <summary>
/// Sits between the controllers and the repository and adds in-memory caching.
/// Reads are cached with a configurable expiration; any write clears the cache
/// so clients never see stale data after a change.
/// </summary>
public class ProductService
{
    private const string AllProductsKey = "products:all";

    private readonly IProductRepository _repository;
    private readonly IMemoryCache _cache;
    private readonly CacheSettings _settings;

    // Every cache entry is linked to this token. Cancelling it evicts all entries at once.
    private CancellationTokenSource _resetToken = new();

    public ProductService(IProductRepository repository, IMemoryCache cache, IOptions<CacheSettings> settings)
    {
        _repository = repository;
        _cache = cache;
        _settings = settings.Value;
    }

    public async Task<CacheResult<List<Product>>> GetAllAsync()
    {
        if (_cache.TryGetValue(AllProductsKey, out List<Product>? cached) && cached is not null)
        {
            return new CacheResult<List<Product>>(cached, true);
        }

        var products = await _repository.GetAllAsync();
        _cache.Set(AllProductsKey, products, BuildOptions(_settings.ProductCacheMinutes));
        return new CacheResult<List<Product>>(products, false);
    }

    public async Task<CacheResult<Product?>> GetByIdAsync(int id)
    {
        var key = $"products:{id}";

        if (_cache.TryGetValue(key, out Product? cached) && cached is not null)
        {
            return new CacheResult<Product?>(cached, true);
        }

        var product = await _repository.GetByIdAsync(id);
        if (product is not null)
        {
            _cache.Set(key, product, BuildOptions(_settings.ProductCacheMinutes));
        }

        return new CacheResult<Product?>(product, false);
    }

    public CacheResult<InventoryReport> GetInventoryReport(int lowStockThreshold)
    {
        var key = $"report:inventory:{lowStockThreshold}";

        if (_cache.TryGetValue(key, out InventoryReport? cached) && cached is not null)
        {
            return new CacheResult<InventoryReport>(cached, true);
        }

        var report = _repository.GetInventoryReport(lowStockThreshold);
        _cache.Set(key, report, BuildOptions(_settings.ReportCacheMinutes));
        return new CacheResult<InventoryReport>(report, false);
    }

    public async Task<Product> CreateAsync(ProductRequest request)
    {
        var product = await _repository.CreateAsync(request);
        InvalidateCache();
        return product;
    }

    public async Task<bool> UpdateAsync(int id, ProductRequest request)
    {
        var updated = await _repository.UpdateAsync(id, request);
        if (updated) InvalidateCache();
        return updated;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var deleted = await _repository.DeleteAsync(id);
        if (deleted) InvalidateCache();
        return deleted;
    }

    /// <summary>Clears every cached product and report. Also called after an order changes stock.</summary>
    public void InvalidateCache()
    {
        var oldToken = Interlocked.Exchange(ref _resetToken, new CancellationTokenSource());
        oldToken.Cancel();
    }

    private MemoryCacheEntryOptions BuildOptions(int minutes)
    {
        return new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(TimeSpan.FromMinutes(minutes))
            .AddExpirationToken(new CancellationChangeToken(_resetToken.Token));
    }
}
