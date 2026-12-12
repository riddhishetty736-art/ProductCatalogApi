using System.ComponentModel.DataAnnotations;

namespace ProductCatalogApi.Models;

/// <summary>Body used for both creating and updating a product.</summary>
public class ProductRequest
{
    [Required, StringLength(100, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(50, MinimumLength = 2)]
    public string Category { get; set; } = string.Empty;

    [Range(typeof(decimal), "0", "1000000", ErrorMessage = "Price must be between 0 and 1,000,000.")]
    public decimal Price { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Stock cannot be negative.")]
    public int Stock { get; set; }
}
