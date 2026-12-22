using BEX.OMS.Domain;
using Microsoft.Data.SqlClient;

namespace BEX.OMS.Infrastructure.Repositories;

/// <summary>
/// SQL Server implementation of the execution report repository.
/// </summary>
public sealed class SqlExecutionReportRepository : IExecutionReportRepository
{
    private readonly string _connectionString;

    public SqlExecutionReportRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public IEnumerable<ExecutionReport> GetByOrderId(string orderId)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            SELECT OrderId, ClientId, InstrumentId, Side, Type, TimeInForce, Qty, LimitPrice, Status, LeavesQty, CumQty, AvgPx, LastPx, LastQty, ExecutionId, RejectReason, TransactTime
            FROM dbo.ExecutionReports
            WHERE OrderId = @OrderId
            ORDER BY TransactTime ASC";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@OrderId", orderId);

        using var reader = command.ExecuteReader();
        var reports = new List<ExecutionReport>();
        while (reader.Read())
        {
            reports.Add(ReadReport(reader));
        }
        return reports;
    }

    public ExecutionReport? GetLatestByOrderId(string orderId)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            SELECT TOP 1 OrderId, ClientId, InstrumentId, Side, Type, TimeInForce, Qty, LimitPrice, Status, LeavesQty, CumQty, AvgPx, LastPx, LastQty, ExecutionId, RejectReason, TransactTime
            FROM dbo.ExecutionReports
            WHERE OrderId = @OrderId
            ORDER BY TransactTime DESC";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@OrderId", orderId);

        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        return ReadReport(reader);
    }

    public void Add(ExecutionReport report)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            INSERT INTO dbo.ExecutionReports (OrderId, ClientId, InstrumentId, Side, Type, TimeInForce, Qty, LimitPrice, Status, LeavesQty, CumQty, AvgPx, LastPx, LastQty, ExecutionId, RejectReason, TransactTime)
            VALUES (@OrderId, @ClientId, @InstrumentId, @Side, @Type, @TimeInForce, @Qty, @LimitPrice, @Status, @LeavesQty, @CumQty, @AvgPx, @LastPx, @LastQty, @ExecutionId, @RejectReason, @TransactTime)";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@OrderId", report.OrderId);
        command.Parameters.AddWithValue("@ClientId", report.ClientId);
        command.Parameters.AddWithValue("@InstrumentId", report.InstrumentId);
        command.Parameters.AddWithValue("@Side", report.Side.ToString());
        command.Parameters.AddWithValue("@Type", report.Type.ToString());
        command.Parameters.AddWithValue("@TimeInForce", report.TimeInForce.ToString());
        command.Parameters.AddWithValue("@Qty", report.Qty);
        command.Parameters.AddWithValue("@LimitPrice", (object?)report.LimitPrice ?? DBNull.Value);
        command.Parameters.AddWithValue("@Status", report.Status.ToString());
        command.Parameters.AddWithValue("@LeavesQty", report.LeavesQty);
        command.Parameters.AddWithValue("@CumQty", report.CumQty);
        command.Parameters.AddWithValue("@AvgPx", (object?)report.AvgPx ?? DBNull.Value);
        command.Parameters.AddWithValue("@LastPx", (object?)report.LastPx ?? DBNull.Value);
        command.Parameters.AddWithValue("@LastQty", (object?)report.LastQty ?? DBNull.Value);
        // ExecutionId is the primary key, but a status report (new/cancel/replace) carries no
        // exchange fill id, so the service leaves it null and the repository mints one.
        command.Parameters.AddWithValue("@ExecutionId", report.ExecutionId ?? Guid.NewGuid().ToString("N"));
        command.Parameters.AddWithValue("@RejectReason", (object?)report.RejectReason ?? DBNull.Value);
        command.Parameters.AddWithValue("@TransactTime", report.TransactTime);

        command.ExecuteNonQuery();
    }

    private static ExecutionReport ReadReport(SqlDataReader reader)
    {
        return new ExecutionReport(
            reader.GetString(0),  // OrderId
            reader.GetString(1),  // ClientId
            reader.GetString(2),  // InstrumentId
            Enum.Parse<OrderSide>(reader.GetString(3)),   // Side
            Enum.Parse<OrderType>(reader.GetString(4)),   // Type
            Enum.Parse<TimeInForce>(reader.GetString(5)), // TimeInForce
            reader.GetDecimal(6), // Qty
            reader.IsDBNull(7) ? null : reader.GetDecimal(7), // LimitPrice
            Enum.Parse<OrderStatus>(reader.GetString(8)), // Status
            reader.GetDecimal(9), // LeavesQty
            reader.GetDecimal(10), // CumQty
            reader.IsDBNull(11) ? null : reader.GetDecimal(11), // AvgPx
            reader.IsDBNull(12) ? null : reader.GetDecimal(12), // LastPx
            reader.IsDBNull(13) ? null : reader.GetDecimal(13), // LastQty
            reader.IsDBNull(14) ? null : reader.GetString(14), // ExecutionId
            reader.IsDBNull(15) ? null : reader.GetString(15), // RejectReason
            reader.GetDateTimeOffset(16) // TransactTime
        );
    }
}