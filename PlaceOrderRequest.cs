using System.ComponentModel.DataAnnotations;

namespace ProductCatalogApi.Models;

public class PlaceOrderRequest
{
    [Required, StringLength(100, MinimumLength = 2)]
    public string CustomerName { get; set; } = string.Empty;

    [Required, MinLength(1, ErrorMessage = "An order needs at least one item.")]
    public List<OrderItemRequest> Items { get; set; } = new();
}

public class OrderItemRequest
{
    [Range(1, int.MaxValue)]
    public int ProductId { get; set; }

    [Range(1, 1000)]
    public int Quantity { get; set; }
}
