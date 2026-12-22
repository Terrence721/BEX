using BEX.StrategyEngine.Infrastructure;

// Usage:
//   StrategyEngine.Migrations [--migrate | --seed | --both]
//       [--connection <connection-string>]
//       [--migrations-dir <path>] [--seeds-dir <path>]
//
// The connection string comes from --connection, else the BEX_SQL_CONNECTION
// environment variable. Directory defaults: .\migrations and .\seeds (the
// layout this project's own build produces).

var connectionString = argAfter("--connection")
    ?? Environment.GetEnvironmentVariable("BEX_SQL_CONNECTION")
    ?? throw new ArgumentException(
        "No connection string: pass --connection <cs>, or set BEX_SQL_CONNECTION.");

var migrationsDir = argAfter("--migrations-dir") ?? Path.Combine(Directory.GetCurrentDirectory(), "migrations");
var seedsDir = argAfter("--seeds-dir") ?? Path.Combine(Directory.GetCurrentDirectory(), "seeds");

var mode = Array.Exists(args, a => a.Equals("--seed", StringComparison.OrdinalIgnoreCase)) ? "seed"
    : Array.Exists(args, a => a.Equals("--migrate", StringComparison.OrdinalIgnoreCase)) ? "migrate"
    : Array.Exists(args, a => a.Equals("--both", StringComparison.OrdinalIgnoreCase)) ? "both"
    : "both";

var migrator = new SchemaMigrator(connectionString, migrationsDir, seedsDir);

if (mode is "migrate" or "both")
{
    var applied = await migrator.MigrateAsync();
    Console.WriteLine(applied.Count == 0
        ? "No pending migrations."
        : $"Applied {applied.Count} migration(s): {string.Join(", ", applied)}");
}

if (mode is "seed" or "both")
{
    var seeded = await migrator.SeedAsync();
    Console.WriteLine(seeded.Count == 0
        ? "No seed files."
        : $"Applied {seeded.Count} seed file(s): {string.Join(", ", seeded)}");
}

Console.WriteLine("Done.");
return 0;

string? argAfter(string name)
{
    var i = Array.FindIndex(args, a => a.Equals(name, StringComparison.OrdinalIgnoreCase));
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}
