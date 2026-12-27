using BEX.StrategyEngine.Infrastructure;
using System.Reflection;

namespace BEX.StrategyEngine.Infrastructure.Tests;

/// <summary>
/// Offline tests for <see cref="SchemaMigrator"/>. <see cref="SchemaMigrator"/> has no
/// seam for a fake database (it opens real <c>SqlConnection</c>s), so these exercise the
/// pure helpers through reflection — GO batch splitting, version parsing, checksums,
/// file enumeration, and T-SQL literal escaping — plus the two public drift exception
/// types, without needing SQL Server. <see cref="SchemaMigrator.MigrateAsync"/>'s database
/// round-trips are covered by <c>BEX.Integration.Tests</c> against a live SQL Server.
/// </summary>
public sealed class SchemaMigratorTests : IDisposable
{
    private readonly string _tempDir;

    public SchemaMigratorTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "BEX-SchemaMigratorTests", Guid.NewGuid().ToString());
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); }
        catch { /* best-effort cleanup */ }
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void SplitBatches_SplitsOnGoLines()
    {
        // A leading empty batch (blank line + GO) and the trailing remainder after the
        // final GO are both produced — callers skip whitespace-only batches.
        var batches = Call<IReadOnlyList<string>>("SplitBatches",
            "GO\nCREATE TABLE Test (Id INT);\nGO\nINSERT INTO Test VALUES (1);\nGO\n");

        Assert.Equal(4, batches.Count);
        Assert.Equal(string.Empty, batches[0]);
        Assert.Equal("CREATE TABLE Test (Id INT);", batches[1]);
        Assert.Equal("INSERT INTO Test VALUES (1);", batches[2]);
        Assert.Equal(string.Empty, batches[3]);
    }

    [Fact]
    public void SplitBatches_SeparatorIsCaseInsensitiveAndTrimmed()
    {
        // An indented lowercase "go" still separates. Without a GO before the final newline,
        // that last (empty) line stays part of the trailing batch instead of forming its own.
        var batches = Call<IReadOnlyList<string>>("SplitBatches", "A\n  go  \nB\n");

        Assert.Equal(2, batches.Count);
        Assert.Equal("A", batches[0]);
        Assert.Equal("B\n", batches[1]);
    }

    [Fact]
    public void SplitBatches_WithoutGoSeparator_IsSingleBatch()
    {
        var batches = Call<IReadOnlyList<string>>("SplitBatches", "SELECT 1;\nSELECT 2;\n");

        Assert.Single(batches);
        Assert.Equal("SELECT 1;\nSELECT 2;\n", batches[0]);
    }

    [Fact]
    public void SplitBatches_TerminatingGoStartsAFinalBatch()
    {
        // The remainder is always appended, so a script ending in GO yields an empty final
        // batch. ExecuteBatchAsync skips whitespace-only batches, so it never reaches the server.
        var batches = Call<IReadOnlyList<string>>("SplitBatches", "SELECT 1;\nGO\n");

        Assert.Equal(2, batches.Count);
        Assert.Equal("SELECT 1;", batches[0]);
        Assert.Equal(string.Empty, batches[1]);
    }

    [Fact]
    public void ChecksumOf_IsLowercaseSha256Hex()
    {
        // Known vectors: SHA-256 of UTF-8 "abc" and of the empty string.
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
            Call<string>("ChecksumOf", "abc"));
        Assert.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855",
            Call<string>("ChecksumOf", string.Empty));
    }

    [Fact]
    public void ChecksumOf_IsContentSensitive()
    {
        var a = Call<string>("ChecksumOf", "CREATE TABLE Test (Id INT);");
        var b = Call<string>("ChecksumOf", "CREATE TABLE Test (Id INT); -- edited");

        Assert.NotEqual(a, b);
    }

    [Fact]
    public void VersionOf_ReadsNumericPrefix()
    {
        Assert.Equal("003", Call<string>("VersionOf", "003__oms_order_lifecycle.sql"));
        Assert.Equal("010", Call<string>("VersionOf", "010__risk_breaches_table.sql"));
        Assert.Equal("1", Call<string>("VersionOf", "1__first.sql"));
    }

    [Fact]
    public void EnumerateSqlFiles_ReturnsSqlFilesInNameOrder()
    {
        var dir = Path.Combine(_tempDir, "migrations");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "003__later.sql"), "-- later");
        File.WriteAllText(Path.Combine(dir, "001__initial.sql"), "-- initial");
        File.WriteAllText(Path.Combine(dir, "002__notes.txt"), "-- ignored, not a .sql file");

        var files = Call<IReadOnlyList<string>>("EnumerateSqlFiles", dir);

        Assert.Equal(new[] { "001__initial.sql", "003__later.sql" }, files);
    }

    [Fact]
    public void EnumerateSqlFiles_NonexistentDirectory_ReturnsEmpty()
    {
        var files = Call<IReadOnlyList<string>>("EnumerateSqlFiles",
            Path.Combine(_tempDir, "does-not-exist"));

        Assert.Empty(files);
    }

    [Fact]
    public void Literal_EscapesSingleQuotesForTSql()
    {
        Assert.Equal("'abc'", Call<string>("Literal", "abc"));
        Assert.Equal("'it''s'", Call<string>("Literal", "it's"));
        Assert.Equal("''''", Call<string>("Literal", "'"));
    }

    [Fact]
    public void Constructor_RequiresAllThreeArguments()
    {
        var migrator = new SchemaMigrator(
            "unused-connection-string",
            Path.Combine(_tempDir, "migrations"),
            Path.Combine(_tempDir, "seeds"));

        Assert.NotNull(migrator);
    }

    [Fact]
    public void SchemaDriftException_MessageCarriesVersionAndBothChecksums()
    {
        var ex = new SchemaDriftException("001__initial.sql", "aaa", "bbb");

        Assert.Contains("'001__initial.sql'", ex.Message);
        Assert.Contains("aaa", ex.Message);
        Assert.Contains("bbb", ex.Message);
    }

    [Fact]
    public void MissingMigrationFileException_MessageCarriesVersion()
    {
        var ex = new MissingMigrationFileException("004__risk_tables.sql");

        Assert.Contains("'004__risk_tables.sql'", ex.Message);
    }

    private static T Call<T>(string name, params object?[] args)
        => (T)typeof(SchemaMigrator)
            .GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!
            .Invoke(null, args)!;
}
