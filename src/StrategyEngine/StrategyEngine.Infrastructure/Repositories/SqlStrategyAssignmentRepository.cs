using BEX.StrategyEngine.Domain;
using Microsoft.Data.SqlClient;

namespace BEX.StrategyEngine.Infrastructure.Repositories;

/// <summary>
/// SQL Server implementation of <see cref="IStrategyAssignmentRepository"/>.
/// Reads the most effective strategy assignment for a (ClientId, InstrumentClass)
/// pair from the Cloud SQL StrategyAssignments table.
/// </summary>
public sealed class SqlStrategyAssignmentRepository : IStrategyAssignmentRepository
{
    private const string Sql = """
        SELECT ClientId, InstrumentClass, StrategyId, StrategyVersion, EffectiveFrom
        FROM dbo.StrategyAssignments
        WHERE ClientId = @ClientId
          AND InstrumentClass = @InstrumentClass
          AND EffectiveFrom <= @Now
        ORDER BY EffectiveFrom DESC
        OFFSET 0 ROWS FETCH NEXT 1 ROWS ONLY
        """;

    private readonly string _connectionString;

    public SqlStrategyAssignmentRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public StrategyAssignment GetAssignment(string clientId, string instrumentClass)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        using var command = new SqlCommand(Sql, connection);
        command.Parameters.AddWithValue("@ClientId", clientId);
        command.Parameters.AddWithValue("@InstrumentClass", instrumentClass);
        command.Parameters.AddWithValue("@Now", DateTimeOffset.UtcNow);

        using var reader = command.ExecuteReader();
        if (reader.Read())
        {
            return new StrategyAssignment(
                reader.GetString(0), // ClientId
                reader.GetString(1), // InstrumentClass
                reader.GetString(2), // StrategyId
                reader.GetString(3), // StrategyVersion
                reader.GetFieldValue<DateTimeOffset>(4)); // EffectiveFrom
        }

        throw new InvalidOperationException(
            $"No strategy assignment for client '{clientId}' / instrument class '{instrumentClass}'.");
    }
}