using ProductCatalogApi.Models;

namespace ProductCatalogApi.Data;

public interface IOrderRepository
{
    Task<Order> PlaceOrderAsync(PlaceOrderRequest request);
    Task<Order?> GetByIdAsync(int id);
}
