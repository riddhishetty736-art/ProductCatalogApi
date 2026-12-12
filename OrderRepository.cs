using System.Data;
using Microsoft.Data.SqlClient;
using ProductCatalogApi.Models;

namespace ProductCatalogApi.Data;

public class OrderRepository : IOrderRepository
{
    private readonly string _connectionString;

    public OrderRepository(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing.");
    }

    /// <summary>
    /// Places an order. Three tables are touched (Products, Orders, OrderItems), so everything
    /// runs inside one transaction: either the whole order is saved or nothing is.
    /// </summary>
    public async Task<Order> PlaceOrderAsync(PlaceOrderRequest request)
    {
        // If the same product appears twice in the request, merge the quantities.
        var requested = request.Items
            .GroupBy(i => i.ProductId)
            .Select(g => (ProductId: g.Key, Quantity: g.Sum(i => i.Quantity)))
            .ToList();

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();

        try
        {
            // Step 1: take the stock for each product (fails if not enough is available)
            var lines = new List<OrderLine>();
            foreach (var (productId, quantity) in requested)
            {
                lines.Add(await ReserveStockAsync(connection, transaction, productId, quantity));
            }

            var total = lines.Sum(l => l.LineTotal);
            var orderDate = DateTime.UtcNow;

            // Step 2: insert the order header
            const string insertOrderSql = @"
                INSERT INTO dbo.Orders (CustomerName, TotalAmount, OrderDate)
                OUTPUT INSERTED.Id
                VALUES (@CustomerName, @TotalAmount, @OrderDate)";

            int orderId;
            await using (var orderCommand = new SqlCommand(insertOrderSql, connection, transaction))
            {
                orderCommand.Parameters.Add("@CustomerName", SqlDbType.NVarChar, 100).Value = request.CustomerName.Trim();
                var totalParam = orderCommand.Parameters.Add("@TotalAmount", SqlDbType.Decimal);
                totalParam.Precision = 12;
                totalParam.Scale = 2;
                totalParam.Value = total;
                orderCommand.Parameters.Add("@OrderDate", SqlDbType.DateTime2).Value = orderDate;

                orderId = (int)(await orderCommand.ExecuteScalarAsync())!;
            }

            // Step 3: insert one row per order line
            const string insertItemSql = @"
                INSERT INTO dbo.OrderItems (OrderId, ProductId, Quantity, UnitPrice)
                VALUES (@OrderId, @ProductId, @Quantity, @UnitPrice)";

            foreach (var line in lines)
            {
                await using var itemCommand = new SqlCommand(insertItemSql, connection, transaction);
                itemCommand.Parameters.Add("@OrderId", SqlDbType.Int).Value = orderId;
                itemCommand.Parameters.Add("@ProductId", SqlDbType.Int).Value = line.ProductId;
                itemCommand.Parameters.Add("@Quantity", SqlDbType.Int).Value = line.Quantity;
                var priceParam = itemCommand.Parameters.Add("@UnitPrice", SqlDbType.Decimal);
                priceParam.Precision = 10;
                priceParam.Scale = 2;
                priceParam.Value = line.UnitPrice;

                await itemCommand.ExecuteNonQueryAsync();
            }

            await transaction.CommitAsync();

            return new Order
            {
                Id = orderId,
                CustomerName = request.CustomerName.Trim(),
                TotalAmount = total,
                OrderDate = orderDate,
                Items = lines
            };
        }
        catch
        {
            // Any failure undoes the stock changes and the partial order.
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<Order?> GetByIdAsync(int id)
    {
        const string orderSql = "SELECT Id, CustomerName, TotalAmount, OrderDate FROM dbo.Orders WHERE Id = @Id";
        const string itemsSql = @"
            SELECT oi.ProductId, p.Name, oi.Quantity, oi.UnitPrice
            FROM dbo.OrderItems oi
            INNER JOIN dbo.Products p ON p.Id = oi.ProductId
            WHERE oi.OrderId = @Id
            ORDER BY oi.Id";

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        Order? order;
        await using (var orderCommand = new SqlCommand(orderSql, connection))
        {
            orderCommand.Parameters.Add("@Id", SqlDbType.Int).Value = id;

            await using var reader = await orderCommand.ExecuteReaderAsync();
            if (!await reader.ReadAsync()) return null;

            order = new Order
            {
                Id = reader.GetInt32(0),
                CustomerName = reader.GetString(1),
                TotalAmount = reader.GetDecimal(2),
                OrderDate = reader.GetDateTime(3)
            };
        }

        await using (var itemsCommand = new SqlCommand(itemsSql, connection))
        {
            itemsCommand.Parameters.Add("@Id", SqlDbType.Int).Value = id;

            await using var reader = await itemsCommand.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                order.Items.Add(new OrderLine
                {
                    ProductId = reader.GetInt32(0),
                    ProductName = reader.GetString(1),
                    Quantity = reader.GetInt32(2),
                    UnitPrice = reader.GetDecimal(3)
                });
            }
        }

        return order;
    }

    /// <summary>
    /// Reduces stock only if enough is available. Doing the check and the update in a single
    /// statement avoids a race where two customers buy the last item at the same moment.
    /// </summary>
    private static async Task<OrderLine> ReserveStockAsync(
        SqlConnection connection, SqlTransaction transaction, int productId, int quantity)
    {
        const string updateSql = @"
            UPDATE dbo.Products
            SET Stock = Stock - @Quantity
            OUTPUT INSERTED.Name, INSERTED.Price
            WHERE Id = @ProductId AND Stock >= @Quantity";

        await using (var command = new SqlCommand(updateSql, connection, transaction))
        {
            command.Parameters.Add("@ProductId", SqlDbType.Int).Value = productId;
            command.Parameters.Add("@Quantity", SqlDbType.Int).Value = quantity;

            await using var reader = await command.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new OrderLine
                {
                    ProductId = productId,
                    ProductName = reader.GetString(0),
                    Quantity = quantity,
                    UnitPrice = reader.GetDecimal(1)
                };
            }
        }

        // No row was updated: find out why so the error message is useful.
        const string lookupSql = "SELECT Name, Stock FROM dbo.Products WHERE Id = @ProductId";
        await using var lookup = new SqlCommand(lookupSql, connection, transaction);
        lookup.Parameters.Add("@ProductId", SqlDbType.Int).Value = productId;

        await using var lookupReader = await lookup.ExecuteReaderAsync();
        if (!await lookupReader.ReadAsync())
        {
            throw new OrderException($"Product {productId} does not exist.");
        }

        throw new OrderException(
            $"Not enough stock for '{lookupReader.GetString(0)}'. " +
            $"Requested {quantity}, available {lookupReader.GetInt32(1)}.");
    }
}
