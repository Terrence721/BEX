using BEX.Risk.Domain;
using Microsoft.Data.SqlClient;

namespace BEX.Risk.Infrastructure.Repositories;

/// <summary>
/// SQL Server implementation of the risk check repository.
/// </summary>
public sealed class SqlRiskCheckRepository : IRiskCheckRepository
{
    private readonly string _connectionString;

    public SqlRiskCheckRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public RiskCheck? GetById(string checkId)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            SELECT CheckId, OrderId, ClientId, InstrumentId, CheckType, Status, BreachReason, CheckedAtUtc
            FROM dbo.RiskChecks
            WHERE CheckId = @CheckId";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@CheckId", checkId);

        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        return ReadRiskCheck(reader);
    }

    public IEnumerable<RiskCheck> GetByOrderId(string orderId)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            SELECT CheckId, OrderId, ClientId, InstrumentId, CheckType, Status, BreachReason, CheckedAtUtc
            FROM dbo.RiskChecks
            WHERE OrderId = @OrderId
            ORDER BY CheckedAtUtc DESC";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@OrderId", orderId);

        using var reader = command.ExecuteReader();
        var checks = new List<RiskCheck>();
        while (reader.Read())
        {
            checks.Add(ReadRiskCheck(reader));
        }
        return checks;
    }

    public IEnumerable<RiskCheck> GetByClientId(string clientId)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            SELECT CheckId, OrderId, ClientId, InstrumentId, CheckType, Status, BreachReason, CheckedAtUtc
            FROM dbo.RiskChecks
            WHERE ClientId = @ClientId
            ORDER BY CheckedAtUtc DESC";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@ClientId", clientId);

        using var reader = command.ExecuteReader();
        var checks = new List<RiskCheck>();
        while (reader.Read())
        {
            checks.Add(ReadRiskCheck(reader));
        }
        return checks;
    }

    public IEnumerable<RiskCheck> GetByStatus(RiskStatus status)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            SELECT CheckId, OrderId, ClientId, InstrumentId, CheckType, Status, BreachReason, CheckedAtUtc
            FROM dbo.RiskChecks
            WHERE Status = @Status
            ORDER BY CheckedAtUtc DESC";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@Status", status.ToString());

        using var reader = command.ExecuteReader();
        var checks = new List<RiskCheck>();
        while (reader.Read())
        {
            checks.Add(ReadRiskCheck(reader));
        }
        return checks;
    }

    public void Add(RiskCheck check)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            INSERT INTO dbo.RiskChecks (CheckId, OrderId, ClientId, InstrumentId, CheckType, Status, BreachReason, CheckedAtUtc)
            VALUES (@CheckId, @OrderId, @ClientId, @InstrumentId, @CheckType, @Status, @BreachReason, @CheckedAtUtc)";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@CheckId", check.CheckId);
        command.Parameters.AddWithValue("@OrderId", check.OrderId);
        command.Parameters.AddWithValue("@ClientId", check.ClientId);
        command.Parameters.AddWithValue("@InstrumentId", check.InstrumentId);
        command.Parameters.AddWithValue("@CheckType", check.CheckType.ToString());
        command.Parameters.AddWithValue("@Status", check.Status.ToString());
        command.Parameters.AddWithValue("@BreachReason", (object?)check.BreachReason ?? DBNull.Value);
        command.Parameters.AddWithValue("@CheckedAtUtc", check.CheckedAtUtc);

        command.ExecuteNonQuery();
    }

    public bool Remove(string checkId)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = "DELETE FROM dbo.RiskChecks WHERE CheckId = @CheckId";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@CheckId", checkId);

        return command.ExecuteNonQuery() > 0;
    }

    // The SELECT column order deliberately differs from the RiskCheck record's parameter order,
    // so every value is bound by name rather than position.
    private static RiskCheck ReadRiskCheck(SqlDataReader reader) =>
        new(
            CheckId: reader.GetString(0),
            OrderId: reader.GetString(1),
            ClientId: reader.GetString(2),
            InstrumentId: reader.GetString(3),
            CheckType: Enum.Parse<RiskCheckType>(reader.GetString(4)),
            Status: Enum.Parse<RiskStatus>(reader.GetString(5)),
            BreachReason: reader.IsDBNull(6) ? null : reader.GetString(6),
            CheckedAtUtc: reader.GetDateTimeOffset(7));
}
