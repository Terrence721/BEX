using BEX.Risk.Domain;
using Microsoft.Data.SqlClient;

namespace BEX.Risk.Infrastructure.Repositories;

/// <summary>
/// SQL Server implementation of the risk limit repository.
/// </summary>
public sealed class SqlRiskLimitRepository : IRiskLimitRepository
{
    private readonly string _connectionString;

    public SqlRiskLimitRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public RiskLimit? GetById(string limitId)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            SELECT LimitId, ClientId, InstrumentId, LimitType, LimitValue, IsActive, CreatedAtUtc
            FROM dbo.RiskLimits
            WHERE LimitId = @LimitId";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@LimitId", limitId);

        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        return ReadRiskLimit(reader);
    }

    public IEnumerable<RiskLimit> GetByClientId(string clientId)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            SELECT LimitId, ClientId, InstrumentId, LimitType, LimitValue, IsActive, CreatedAtUtc
            FROM dbo.RiskLimits
            WHERE ClientId = @ClientId
            ORDER BY CreatedAtUtc DESC";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@ClientId", clientId);

        using var reader = command.ExecuteReader();
        var limits = new List<RiskLimit>();
        while (reader.Read())
        {
            limits.Add(ReadRiskLimit(reader));
        }
        return limits;
    }

    public IEnumerable<RiskLimit> GetActiveByClientId(string clientId, string? instrumentId = null)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        var sql = @"
            SELECT LimitId, ClientId, InstrumentId, LimitType, LimitValue, IsActive, CreatedAtUtc
            FROM dbo.RiskLimits
            WHERE ClientId = @ClientId AND IsActive = 1";

        if (instrumentId is not null)
        {
            sql += " AND (InstrumentId = @InstrumentId OR InstrumentId IS NULL)";
        }

        sql += " ORDER BY CreatedAtUtc DESC";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@ClientId", clientId);
        if (instrumentId is not null)
        {
            command.Parameters.AddWithValue("@InstrumentId", instrumentId);
        }

        using var reader = command.ExecuteReader();
        var limits = new List<RiskLimit>();
        while (reader.Read())
        {
            limits.Add(ReadRiskLimit(reader));
        }
        return limits;
    }

    public IEnumerable<RiskLimit> GetByLimitType(RiskLimitType limitType)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            SELECT LimitId, ClientId, InstrumentId, LimitType, LimitValue, IsActive, CreatedAtUtc
            FROM dbo.RiskLimits
            WHERE LimitType = @LimitType
            ORDER BY CreatedAtUtc DESC";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@LimitType", limitType.ToString());

        using var reader = command.ExecuteReader();
        var limits = new List<RiskLimit>();
        while (reader.Read())
        {
            limits.Add(ReadRiskLimit(reader));
        }
        return limits;
    }

    public void Add(RiskLimit limit)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            INSERT INTO dbo.RiskLimits (LimitId, ClientId, InstrumentId, LimitType, LimitValue, IsActive, CreatedAtUtc)
            VALUES (@LimitId, @ClientId, @InstrumentId, @LimitType, @LimitValue, @IsActive, @CreatedAtUtc)";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@LimitId", limit.LimitId);
        command.Parameters.AddWithValue("@ClientId", limit.ClientId);
        command.Parameters.AddWithValue("@InstrumentId", (object?)limit.InstrumentId ?? DBNull.Value);
        command.Parameters.AddWithValue("@LimitType", limit.LimitType.ToString());
        command.Parameters.AddWithValue("@LimitValue", limit.LimitValue);
        command.Parameters.AddWithValue("@IsActive", limit.IsActive);
        command.Parameters.AddWithValue("@CreatedAtUtc", limit.CreatedAtUtc);

        command.ExecuteNonQuery();
    }

    public void Update(RiskLimit limit)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            UPDATE dbo.RiskLimits
            SET InstrumentId = @InstrumentId, LimitType = @LimitType, LimitValue = @LimitValue, IsActive = @IsActive
            WHERE LimitId = @LimitId";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@LimitId", limit.LimitId);
        command.Parameters.AddWithValue("@InstrumentId", (object?)limit.InstrumentId ?? DBNull.Value);
        command.Parameters.AddWithValue("@LimitType", limit.LimitType.ToString());
        command.Parameters.AddWithValue("@LimitValue", limit.LimitValue);
        command.Parameters.AddWithValue("@IsActive", limit.IsActive);

        command.ExecuteNonQuery();
    }

    public bool Remove(string limitId)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = "DELETE FROM dbo.RiskLimits WHERE LimitId = @LimitId";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@LimitId", limitId);

        return command.ExecuteNonQuery() > 0;
    }

    // The SELECT column order deliberately differs from the RiskLimit record's parameter order,
    // so every value is bound by name rather than position.
    private static RiskLimit ReadRiskLimit(SqlDataReader reader) =>
        new(
            LimitId: reader.GetString(0),
            ClientId: reader.GetString(1),
            InstrumentId: reader.IsDBNull(2) ? null : reader.GetString(2),
            LimitType: Enum.Parse<RiskLimitType>(reader.GetString(3)),
            LimitValue: reader.GetDecimal(4),
            IsActive: reader.GetBoolean(5),
            CreatedAtUtc: reader.GetDateTimeOffset(6));
}
