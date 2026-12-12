namespace ProductCatalogApi.Models;

/// <summary>Read-only report built from a DataSet (disconnected model).</summary>
public class InventoryReport
{
    public DateTime GeneratedAtUtc { get; set; }
    public int LowStockThreshold { get; set; }
    public int TotalProducts { get; set; }
    public int TotalUnitsInStock { get; set; }
    public decimal TotalInventoryValue { get; set; }
    public List<CategorySummary> Categories { get; set; } = new();
    public List<LowStockItem> LowStockItems { get; set; } = new();
}

public class CategorySummary
{
    public string Category { get; set; } = string.Empty;
    public int ProductCount { get; set; }
    public int TotalUnits { get; set; }
    public decimal InventoryValue { get; set; }
    public decimal AveragePrice { get; set; }
}

public class LowStockItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public int Stock { get; set; }
}
