using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.SqlClient;

namespace BEX.StrategyEngine.Infrastructure;

/// <summary>
/// Raised when an applied migration file's contents have changed since it was
/// applied (the stored checksum no longer matches the file on disk). Applied
/// migrations are immutable by design — fix drift with a new forward-fixing
/// migration, never by editing an applied file.
/// </summary>
public sealed class SchemaDriftException : Exception
{
    public SchemaDriftException(string version, string storedChecksum, string actualChecksum)
        : base($"Applied migration '{version}' no longer matches: stored checksum {storedChecksum}, file checksum {actualChecksum}. " +
               "Applied migrations are immutable — add a new migration instead of editing one.")
    {
    }
}

/// <summary>
/// Raised when an applied migration has no file on disk — the migrations
/// directory was edited (file deleted) after it was applied.
/// </summary>
public sealed class MissingMigrationFileException : Exception
{
    public MissingMigrationFileException(string version)
        : base($"Applied migration '{version}' has no file on disk — the migrations directory was edited after application. " +
               "Restore the file; do not delete its tracking row to make this go away.")
    {
    }
}

/// <summary>
/// Runs versioned SQL migrations and idempotent seeds against a SQL Server
/// database (Cloud SQL), tracking applied migrations in a
/// <c>SchemaMigrations</c> table with content checksums.
///
/// Files are discovered from a directory as <c>NNN__name.sql</c>: the numeric
/// prefix orders them, and only files newer than the highest applied version
/// are ever applied. Each file runs inside a single transaction (all its
/// <c>GO</c>-separated batches plus its tracking row), so a file either fully
/// applies or leaves no trace.
///
/// Seeds (<c>NNN__name.sql</c> in the seeds directory) are idempotent by
/// convention (MERGE-based) and re-run on every call; they are not tracked.
///
/// Script limitation: batches are split on lines that are exactly <c>GO</c>
/// (the sqlcmd convention). A <c>GO</c> inside a string literal would be
/// treated as a batch separator.
/// </summary>
public sealed class SchemaMigrator
{
    // cspell:ignore NVARCHAR DATETIMEOFFSET SYSDATETIMEOFFSET
    private const string EnsureTableSql =
        """
        IF OBJECT_ID('dbo.SchemaMigrations', 'U') IS NULL
        BEGIN
            CREATE TABLE dbo.SchemaMigrations
            (
                Version NVARCHAR(260)  NOT NULL PRIMARY KEY,
                Checksum NVARCHAR(64)  NOT NULL,
                AppliedAtUtc DATETIMEOFFSET(7) NOT NULL
            );
        END
        """;

    private readonly string _connectionString;
    private readonly string _migrationsDirectory;
    private readonly string _seedsDirectory;

    public SchemaMigrator(string connectionString, string migrationsDirectory, string seedsDirectory)
    {
        _connectionString = connectionString;
        _migrationsDirectory = migrationsDirectory;
        _seedsDirectory = seedsDirectory;
    }

    /// <summary>Applies every migration file newer than the highest applied version, in version order.</summary>
    public async Task<IReadOnlyList<string>> MigrateAsync(CancellationToken cancellationToken = default)
    {
        var applied = await LoadAppliedAsync(cancellationToken);
        var files = EnumerateSqlFiles(_migrationsDirectory);
        var pending = files.Where(file => !applied.Contains(file)).OrderBy(file => VersionOf(file)).ToList();

        foreach (var file in pending)
        {
            var sql = await File.ReadAllTextAsync(Path.Combine(_migrationsDirectory, file), cancellationToken);
            var checksum = ChecksumOf(sql);

            await using var connection = Open();
            await connection.OpenAsync(cancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

            foreach (var batch in SplitBatches(sql))
            {
                await ExecuteBatchAsync(connection, transaction, batch, cancellationToken);
            }

            await ExecuteBatchAsync(connection, transaction,
                $"""
                INSERT INTO dbo.SchemaMigrations (Version, Checksum, AppliedAtUtc)
                VALUES ({Literal(file)}, {Literal(checksum)}, SYSDATETIMEOFFSET())
                """,
                cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return pending;
    }

    /// <summary>Applies every seed file. Seeds are idempotent and re-run on every call.</summary>
    public async Task<IReadOnlyList<string>> SeedAsync(CancellationToken cancellationToken = default)
    {
        var files = EnumerateSqlFiles(_seedsDirectory);

        foreach (var file in files)
        {
            var sql = await File.ReadAllTextAsync(Path.Combine(_seedsDirectory, file), cancellationToken);

            await using var connection = Open();
            await connection.OpenAsync(cancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

            foreach (var batch in SplitBatches(sql))
            {
                await ExecuteBatchAsync(connection, transaction, batch, cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }

        return files;
    }

    private SqlConnection Open() => new(_connectionString);

    private static string VersionOf(string fileName) => fileName[..fileName.IndexOf("__")];

    private static string ChecksumOf(string sql)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sql))).ToLowerInvariant();

    private static IReadOnlyList<string> EnumerateSqlFiles(string directory)
        => Directory.Exists(directory)
            ? Directory.EnumerateFiles(directory, "*.sql").Select(Path.GetFileName)!.Cast<string>().OrderBy(x => x).ToList()
            : new List<string>();

    private async Task<HashSet<string>> LoadAppliedAsync(CancellationToken cancellationToken)
    {
        await using var connection = Open();
        await connection.OpenAsync(cancellationToken);
        await ExecuteBatchAsync(connection, null, EnsureTableSql, cancellationToken);

        var applied = new HashSet<string>();
        await using (var command = new SqlCommand(
            """
            SELECT Version FROM dbo.SchemaMigrations ORDER BY Version
            """,
            connection))
        {
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                applied.Add(reader.GetString(0));
            }
        }

        // Drift checks: every applied row must still match a file on disk.
        foreach (var version in applied.OrderBy(v => v))
        {
            var path = Path.Combine(_migrationsDirectory, version);
            if (!File.Exists(path))
            {
                throw new MissingMigrationFileException(version);
            }

            var stored = await ChecksumOfAppliedAsync(connection, version, cancellationToken);
            var actual = ChecksumOf(await File.ReadAllTextAsync(path, cancellationToken));
            if (stored != actual)
            {
                throw new SchemaDriftException(version, stored, actual);
            }
        }

        return applied;
    }

    private static async Task<string> ChecksumOfAppliedAsync(
        SqlConnection connection, string version, CancellationToken cancellationToken)
    {
        await using var command = new SqlCommand(
            "SELECT Checksum FROM dbo.SchemaMigrations WHERE Version = @v",
            connection);
        command.Parameters.AddWithValue("@v", version);
        return (string)(await command.ExecuteScalarAsync(cancellationToken)!)!;
    }

    private static async Task ExecuteBatchAsync(
        SqlConnection connection,
        DbTransaction? transaction,
        string batch,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(batch))
        {
            return;
        }

        // .NET 10's BeginTransactionAsync returns the base DbTransaction type,
        // but Microsoft.Data.SqlClient always hands back a SqlTransaction instance.
        await using var command = new SqlCommand(batch, connection, transaction as SqlTransaction)
        {
            CommandTimeout = 120,
        };
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static string Literal(string value) => $"'{value.Replace("'", "''")}'";

    private static IReadOnlyList<string> SplitBatches(string sql)
    {
        var batches = new List<string>();
        var current = new List<string>();
        foreach (var line in sql.Split('\n'))
        {
            if (line.Trim().Equals("GO", StringComparison.OrdinalIgnoreCase))
            {
                batches.Add(string.Join('\n', current));
                current.Clear();
            }
            else
            {
                current.Add(line);
            }
        }
        batches.Add(string.Join('\n', current));
        return batches;
    }
}
