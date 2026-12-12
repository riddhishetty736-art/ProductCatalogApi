namespace ProductCatalogApi.Models;

/// <summary>Thrown when an order breaks a business rule (unknown product, not enough stock...).</summary>
public class OrderException : Exception
{
    public OrderException(string message) : base(message) { }
}
