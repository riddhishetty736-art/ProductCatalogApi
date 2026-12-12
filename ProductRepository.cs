using System.Data;
using Microsoft.Data.SqlClient;
using ProductCatalogApi.Models;

namespace ProductCatalogApi.Data;

public class ProductRepository : IProductRepository
{
    private const int ForeignKeyViolation = 547;

    private readonly string _connectionString;

    public ProductRepository(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing.");
    }

    // ------------------------------------------------------------------
    //  CONNECTED MODEL - open connection, run command, read rows, close
    // ------------------------------------------------------------------

    public async Task<List<Product>> GetAllAsync()
    {
        const string sql = "SELECT Id, Name, Category, Price, Stock, CreatedAt FROM dbo.Products ORDER BY Name";

        var products = new List<Product>();

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            products.Add(MapProduct(reader));
        }

        return products;
    }

    public async Task<Product?> GetByIdAsync(int id)
    {
        const string sql = "SELECT Id, Name, Category, Price, Stock, CreatedAt FROM dbo.Products WHERE Id = @Id";

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Id", SqlDbType.Int).Value = id;

        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? MapProduct(reader) : null;
    }

    public async Task<Product> CreateAsync(ProductRequest request)
    {
        // OUTPUT INSERTED returns the generated identity and default values in the same round trip.
        const string sql = @"
            INSERT INTO dbo.Products (Name, Category, Price, Stock)
            OUTPUT INSERTED.Id, INSERTED.Name, INSERTED.Category, INSERTED.Price, INSERTED.Stock, INSERTED.CreatedAt
            VALUES (@Name, @Category, @Price, @Stock)";

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(sql, connection);
        AddProductParameters(command, request);

        await using var reader = await command.ExecuteReaderAsync();
        await reader.ReadAsync();
        return MapProduct(reader);
    }

    public async Task<bool> UpdateAsync(int id, ProductRequest request)
    {
        const string sql = @"
            UPDATE dbo.Products
            SET Name = @Name, Category = @Category, Price = @Price, Stock = @Stock
            WHERE Id = @Id";

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Id", SqlDbType.Int).Value = id;
        AddProductParameters(command, request);

        return await command.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        const string sql = "DELETE FROM dbo.Products WHERE Id = @Id";

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Id", SqlDbType.Int).Value = id;

        try
        {
            return await command.ExecuteNonQueryAsync() > 0;
        }
        catch (SqlException ex) when (ex.Number == ForeignKeyViolation)
        {
            // The product is referenced by existing order items.
            throw new InvalidOperationException(
                "This product appears in existing orders and cannot be deleted.", ex);
        }
    }

    // ------------------------------------------------------------------
    //  DISCONNECTED MODEL - fill a DataSet, close the connection,
    //  then work with the data in memory.
    // ------------------------------------------------------------------

    public InventoryReport GetInventoryReport(int lowStockThreshold)
    {
        const string summarySql = @"
            SELECT Category,
                   COUNT(*)           AS ProductCount,
                   SUM(Stock)         AS TotalUnits,
                   SUM(Stock * Price) AS InventoryValue,
                   AVG(Price)         AS AveragePrice
            FROM dbo.Products
            GROUP BY Category
            ORDER BY Category";

        const string lowStockSql = @"
            SELECT Id, Name, Category, Stock
            FROM dbo.Products
            WHERE Stock <= @Threshold
            ORDER BY Stock, Name";

        var dataSet = new DataSet("Inventory");

        using (var connection = new SqlConnection(_connectionString))
        using (var adapter = new SqlDataAdapter())
        {
            // Fill() opens the connection if needed and closes it again when finished.
            adapter.SelectCommand = new SqlCommand(summarySql, connection);
            adapter.Fill(dataSet, "CategorySummary");

            var lowStockCommand = new SqlCommand(lowStockSql, connection);
            lowStockCommand.Parameters.Add("@Threshold", SqlDbType.Int).Value = lowStockThreshold;
            adapter.SelectCommand = lowStockCommand;
            adapter.Fill(dataSet, "LowStock");
        }

        // From here on the database is no longer involved.
        var summaryTable = dataSet.Tables["CategorySummary"]!;
        var lowStockTable = dataSet.Tables["LowStock"]!;

        var report = new InventoryReport
        {
            GeneratedAtUtc = DateTime.UtcNow,
            LowStockThreshold = lowStockThreshold
        };

        foreach (DataRow row in summaryTable.Rows)
        {
            report.Categories.Add(new CategorySummary
            {
                Category = row.Field<string>("Category") ?? string.Empty,
                ProductCount = row.Field<int>("ProductCount"),
                TotalUnits = row.Field<int>("TotalUnits"),
                InventoryValue = row.Field<decimal>("InventoryValue"),
                AveragePrice = row.Field<decimal>("AveragePrice")
            });
        }

        foreach (DataRow row in lowStockTable.Rows)
        {
            report.LowStockItems.Add(new LowStockItem
            {
                Id = row.Field<int>("Id"),
                Name = row.Field<string>("Name") ?? string.Empty,
                Category = row.Field<string>("Category") ?? string.Empty,
                Stock = row.Field<int>("Stock")
            });
        }

        // Totals are calculated from the in-memory data, no extra query needed.
        report.TotalProducts = report.Categories.Sum(c => c.ProductCount);
        report.TotalUnitsInStock = report.Categories.Sum(c => c.TotalUnits);
        report.TotalInventoryValue = report.Categories.Sum(c => c.InventoryValue);

        return report;
    }

    // ------------------------------------------------------------------
    //  Helpers
    // ------------------------------------------------------------------

    private static void AddProductParameters(SqlCommand command, ProductRequest request)
    {
        // Explicit types and sizes help SQL Server reuse execution plans.
        command.Parameters.Add("@Name", SqlDbType.NVarChar, 100).Value = request.Name.Trim();
        command.Parameters.Add("@Category", SqlDbType.NVarChar, 50).Value = request.Category.Trim();

        var price = command.Parameters.Add("@Price", SqlDbType.Decimal);
        price.Precision = 10;
        price.Scale = 2;
        price.Value = request.Price;

        command.Parameters.Add("@Stock", SqlDbType.Int).Value = request.Stock;
    }

    private static Product MapProduct(SqlDataReader reader) => new()
    {
        Id = reader.GetInt32(reader.GetOrdinal("Id")),
        Name = reader.GetString(reader.GetOrdinal("Name")),
        Category = reader.GetString(reader.GetOrdinal("Category")),
        Price = reader.GetDecimal(reader.GetOrdinal("Price")),
        Stock = reader.GetInt32(reader.GetOrdinal("Stock")),
        CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt"))
    };
}
