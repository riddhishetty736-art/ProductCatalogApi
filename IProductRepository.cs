using ProductCatalogApi.Models;

namespace ProductCatalogApi.Data;

public interface IProductRepository
{
    // Connected model (SqlConnection + SqlCommand + SqlDataReader)
    Task<List<Product>> GetAllAsync();
    Task<Product?> GetByIdAsync(int id);
    Task<Product> CreateAsync(ProductRequest request);
    Task<bool> UpdateAsync(int id, ProductRequest request);
    Task<bool> DeleteAsync(int id);

    // Disconnected model (SqlDataAdapter + DataSet)
    InventoryReport GetInventoryReport(int lowStockThreshold);
}
