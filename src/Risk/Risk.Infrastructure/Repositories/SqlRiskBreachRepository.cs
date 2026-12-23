using BEX.Risk.Domain;
using Microsoft.Data.SqlClient;

namespace BEX.Risk.Infrastructure.Repositories;

/// <summary>
/// SQL Server implementation of the risk breach repository.
/// </summary>
public sealed class SqlRiskBreachRepository : IRiskBreachRepository
{
    private readonly string _connectionString;

    public SqlRiskBreachRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public void Add(RiskBreach breach)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            INSERT INTO dbo.RiskBreaches (BreachId, OrderId, ClientId, InstrumentId, CheckType, Severity, Reason, LimitValue, ActualValue, BreachedAtUtc, IsAcknowledged)
            VALUES (@BreachId, @OrderId, @ClientId, @InstrumentId, @CheckType, @Severity, @Reason, @LimitValue, @ActualValue, @BreachedAtUtc, 0)";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@BreachId", breach.BreachId);
        command.Parameters.AddWithValue("@OrderId", breach.OrderId);
        command.Parameters.AddWithValue("@ClientId", breach.ClientId);
        command.Parameters.AddWithValue("@InstrumentId", breach.InstrumentId);
        command.Parameters.AddWithValue("@CheckType", breach.CheckType.ToString());
        command.Parameters.AddWithValue("@Severity", breach.Severity.ToString());
        command.Parameters.AddWithValue("@Reason", breach.Reason);
        command.Parameters.AddWithValue("@LimitValue", breach.LimitValue);
        command.Parameters.AddWithValue("@ActualValue", breach.ActualValue);
        command.Parameters.AddWithValue("@BreachedAtUtc", breach.BreachedAtUtc);

        command.ExecuteNonQuery();
    }

    public IEnumerable<RiskBreach> GetByClientId(string clientId)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            SELECT BreachId, OrderId, ClientId, InstrumentId, CheckType, Severity, Reason, LimitValue, ActualValue, BreachedAtUtc
            FROM dbo.RiskBreaches
            WHERE ClientId = @ClientId
            ORDER BY BreachedAtUtc DESC";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@ClientId", clientId);

        using var reader = command.ExecuteReader();
        var breaches = new List<RiskBreach>();
        while (reader.Read())
        {
            breaches.Add(ReadRiskBreach(reader));
        }
        return breaches;
    }

    public IEnumerable<RiskBreach> GetBySeverity(RiskSeverity severity)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            SELECT BreachId, OrderId, ClientId, InstrumentId, CheckType, Severity, Reason, LimitValue, ActualValue, BreachedAtUtc
            FROM dbo.RiskBreaches
            WHERE Severity = @Severity
            ORDER BY BreachedAtUtc DESC";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@Severity", severity.ToString());

        using var reader = command.ExecuteReader();
        var breaches = new List<RiskBreach>();
        while (reader.Read())
        {
            breaches.Add(ReadRiskBreach(reader));
        }
        return breaches;
    }

    public IEnumerable<RiskBreach> GetUnacknowledged()
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            SELECT BreachId, OrderId, ClientId, InstrumentId, CheckType, Severity, Reason, LimitValue, ActualValue, BreachedAtUtc
            FROM dbo.RiskBreaches
            WHERE IsAcknowledged = 0
            ORDER BY BreachedAtUtc DESC";

        using var command = new SqlCommand(sql, connection);
        using var reader = command.ExecuteReader();
        var breaches = new List<RiskBreach>();
        while (reader.Read())
        {
            breaches.Add(ReadRiskBreach(reader));
        }
        return breaches;
    }

    public bool Acknowledge(string breachId)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = "UPDATE dbo.RiskBreaches SET IsAcknowledged = 1 WHERE BreachId = @BreachId";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@BreachId", breachId);

        return command.ExecuteNonQuery() > 0;
    }

    // The SELECT column order deliberately differs from the RiskBreach record's parameter order,
    // so every value is bound by name rather than position.
    private static RiskBreach ReadRiskBreach(SqlDataReader reader) =>
        new(
            BreachId: reader.GetString(0),
            OrderId: reader.GetString(1),
            ClientId: reader.GetString(2),
            InstrumentId: reader.GetString(3),
            CheckType: Enum.Parse<RiskCheckType>(reader.GetString(4)),
            Severity: Enum.Parse<RiskSeverity>(reader.GetString(5)),
            Reason: reader.GetString(6),
            LimitValue: reader.GetDecimal(7),
            ActualValue: reader.GetDecimal(8),
            BreachedAtUtc: reader.GetDateTimeOffset(9));
}
