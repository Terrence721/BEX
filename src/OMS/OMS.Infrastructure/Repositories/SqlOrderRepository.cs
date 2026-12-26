using BEX.OMS.Domain;
using Microsoft.Data.SqlClient;

namespace BEX.OMS.Infrastructure.Repositories;

/// <summary>
/// SQL Server implementation of the order repository.
/// </summary>
public sealed class SqlOrderRepository : IOrderRepository
{
    private readonly string _connectionString;

    public SqlOrderRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public Order? GetById(string orderId)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            SELECT OrderId, ClientId, InstrumentId, Side, Type, TimeInForce, Qty, LimitPrice, Status, CreatedAtUtc
            FROM dbo.Orders
            WHERE OrderId = @OrderId";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@OrderId", orderId);

        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        return ReadOrder(reader);
    }

    public IEnumerable<Order> GetByClientId(string clientId)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            SELECT OrderId, ClientId, InstrumentId, Side, Type, TimeInForce, Qty, LimitPrice, Status, CreatedAtUtc
            FROM dbo.Orders
            WHERE ClientId = @ClientId
            ORDER BY CreatedAtUtc DESC";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@ClientId", clientId);

        using var reader = command.ExecuteReader();
        var orders = new List<Order>();
        while (reader.Read())
        {
            orders.Add(ReadOrder(reader));
        }
        return orders;
    }

    public IEnumerable<Order> GetByInstrumentId(string instrumentId)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            SELECT OrderId, ClientId, InstrumentId, Side, Type, TimeInForce, Qty, LimitPrice, Status, CreatedAtUtc
            FROM dbo.Orders
            WHERE InstrumentId = @InstrumentId
            ORDER BY CreatedAtUtc DESC";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@InstrumentId", instrumentId);

        using var reader = command.ExecuteReader();
        var orders = new List<Order>();
        while (reader.Read())
        {
            orders.Add(ReadOrder(reader));
        }
        return orders;
    }

    public IEnumerable<Order> GetByStatus(OrderStatus status)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            SELECT OrderId, ClientId, InstrumentId, Side, Type, TimeInForce, Qty, LimitPrice, Status, CreatedAtUtc
            FROM dbo.Orders
            WHERE Status = @Status
            ORDER BY CreatedAtUtc DESC";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@Status", status.ToString());

        using var reader = command.ExecuteReader();
        var orders = new List<Order>();
        while (reader.Read())
        {
            orders.Add(ReadOrder(reader));
        }
        return orders;
    }

    public void Add(Order order)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            INSERT INTO dbo.Orders (OrderId, ClientId, InstrumentId, Side, Type, TimeInForce, Qty, LimitPrice, Status, CreatedAtUtc)
            VALUES (@OrderId, @ClientId, @InstrumentId, @Side, @Type, @TimeInForce, @Qty, @LimitPrice, @Status, @CreatedAtUtc)";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@OrderId", order.OrderId);
        command.Parameters.AddWithValue("@ClientId", order.ClientId);
        command.Parameters.AddWithValue("@InstrumentId", order.InstrumentId);
        command.Parameters.AddWithValue("@Side", order.Side.ToString());
        command.Parameters.AddWithValue("@Type", order.Type.ToString());
        command.Parameters.AddWithValue("@TimeInForce", order.TimeInForce.ToString());
        command.Parameters.AddWithValue("@Qty", order.Qty);
        command.Parameters.AddWithValue("@LimitPrice", (object?)order.LimitPrice ?? DBNull.Value);
        command.Parameters.AddWithValue("@Status", order.Status.ToString());
        command.Parameters.AddWithValue("@CreatedAtUtc", order.CreatedAt);

        try
        {
            command.ExecuteNonQuery();
        }
        catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
        {
            // Order ids are the primary key. OrderService dedupes by order id before
            // calling Add, so this path is defense-in-depth for callers that bypass
            // the service (e.g. direct store writes). It throws InvalidOperationException,
            // which the OMS error middleware surfaces as HTTP 400 — this mirrors the
            // InMemoryOrderRepository the tests pin against.
            throw new InvalidOperationException($"Order '{order.OrderId}' already exists.");
        }
    }

    public void Update(Order order)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            UPDATE dbo.Orders
            SET Qty = @Qty, LimitPrice = @LimitPrice, Status = @Status
            WHERE OrderId = @OrderId";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@OrderId", order.OrderId);
        command.Parameters.AddWithValue("@Qty", order.Qty);
        command.Parameters.AddWithValue("@LimitPrice", (object?)order.LimitPrice ?? DBNull.Value);
        command.Parameters.AddWithValue("@Status", order.Status.ToString());

        command.ExecuteNonQuery();
    }

    public bool Remove(string orderId)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = "DELETE FROM dbo.Orders WHERE OrderId = @OrderId";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@OrderId", orderId);

        return command.ExecuteNonQuery() > 0;
    }

    // The SELECT column order deliberately differs from the Order record's parameter order,
    // so every value is bound by name rather than position.
    private static Order ReadOrder(SqlDataReader reader) =>
        new(
            OrderId: reader.GetString(0),
            ClientId: reader.GetString(1),
            InstrumentId: reader.GetString(2),
            Side: Enum.Parse<OrderSide>(reader.GetString(3)),
            Qty: reader.GetDecimal(6),
            Type: Enum.Parse<OrderType>(reader.GetString(4)),
            LimitPrice: reader.IsDBNull(7) ? null : reader.GetDecimal(7),
            TimeInForce: Enum.Parse<TimeInForce>(reader.GetString(5)),
            Status: Enum.Parse<OrderStatus>(reader.GetString(8)),
            CreatedAt: reader.GetDateTimeOffset(9));
}