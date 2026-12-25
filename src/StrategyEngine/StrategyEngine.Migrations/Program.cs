using BEX.StrategyEngine.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

// Usage:
//   StrategyEngine.Migrations [--migrate | --seed | --both]
//       [--connection <connection-string>]
//       [--migrations-dir <path>] [--seeds-dir <path>]
//
// The connection string comes from --connection, else the BEX_SQL_CONNECTION
// environment variable, else the ConnectionStrings:BexSql environment variable
// that Aspire injects when this project runs as the bex-migrations resource in
// BEX.AppHost (with the BexSql database reference).
//
// Directory defaults: .\migrations and .\seeds — the layout this project's own
// build produces, which is also where Aspire runs it from, so a fresh database
// migrates on every app-host start with no flags.

var connectionString = argAfter("--connection")
    ?? Environment.GetEnvironmentVariable("BEX_SQL_CONNECTION")
    ?? Environment.GetEnvironmentVariable("ConnectionStrings__BexSql")
    ?? throw new ArgumentException(
        "No connection string: pass --connection <cs>, set BEX_SQL_CONNECTION, " +
        "or run under Aspire with the BexSql reference.");

// Directory defaults are resolved, not assumed:
//   1. next to the running exe (a deployed build runs from bin/ with the SQL copied
//      in by the .csproj), then
//   2. walking up from the current directory / the exe location for a `db/<leaf>`
//      folder (dotnet run and the Aspire host set the working directory to the
//      project folder, where the SQL lives at the repo root in db/), then
//   3. the bare `./<leaf>` (a manual run from the layout above).
var migrationsDir = argAfter("--migrations-dir") ?? ResolveDirectory("migrations");
var seedsDir = argAfter("--seeds-dir") ?? ResolveDirectory("seeds");

if (!Directory.Exists(migrationsDir))
    Console.WriteLine($"Warning: migrations directory '{migrationsDir}' does not exist; nothing to apply.");
if (!Directory.Exists(seedsDir))
    Console.WriteLine($"Warning: seeds directory '{seedsDir}' does not exist; nothing to seed.");

string ResolveDirectory(string leaf)
{
    var candidates = new List<string>();

    // 1. Next to the running executable.
    candidates.Add(Path.Combine(AppContext.BaseDirectory, leaf));

    // 2. Upward search for db/<leaf>, from the exe's directory (covers a bin/...
    //    launch) and from the current directory (covers `dotnet run` and Aspire).
    candidates.Add(FindAncestor(Path.GetDirectoryName(AppContext.BaseDirectory)!, leaf));
    candidates.Add(FindAncestor(Directory.GetCurrentDirectory(), leaf));

    // 3. The bare relative default.
    candidates.Add(Path.Combine(Directory.GetCurrentDirectory(), leaf));

    return candidates.First(Directory.Exists);
}

string FindAncestor(string startDir, string leaf)
{
    var dir = new DirectoryInfo(startDir);
    while (dir != null)
    {
        var candidate = Path.Combine(dir.FullName, "db", leaf);
        if (Directory.Exists(candidate))
        {
            return candidate;
        }
        dir = dir.Parent;
    }
    return Path.Combine(startDir, "db", leaf);
}

var mode = Array.Exists(args, a => a.Equals("--seed", StringComparison.OrdinalIgnoreCase)) ? "seed"
    : Array.Exists(args, a => a.Equals("--migrate", StringComparison.OrdinalIgnoreCase)) ? "migrate"
    : Array.Exists(args, a => a.Equals("--both", StringComparison.OrdinalIgnoreCase)) ? "both"
    : "both";

// Under the Aspire host (connection string arrived via ConnectionStrings__BexSql,
// i.e. no --connection flag and no BEX_SQL_CONNECTION) the process must stay
// alive — a one-shot exit would hand the host a dead resource to restart, and
// the APIs have no other way to observe "migrations done". Manual runs still exit.
var idle = Environment.GetEnvironmentVariable("BEX_SQL_CONNECTION") is null
    && argAfter("--connection") is null;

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

if (idle)
{
    // Under the Aspire host, DCP owns the resource's host port (bex-migrations is 5098
    // in BEX.AppHost) and forwards it to an internal port it assigns to the process,
    // published through the ASP.NET Core URL configuration — exactly the contract
    // the other BEX APIs use. So we host a Kestrel minimal API that keeps the process
    // alive and answers the readiness probe the APIs' WaitFor(migrations) polls,
    // 200 only after the
    // migration + seed pass above has completed. Binding the host port ourselves with
    // a raw HttpListener would collide with DCP (HttpListenerException 32) and crash
    // the resource to Finished — hence Kestrel, which honours the assigned internal URL.
    Console.WriteLine("Idle: serving readiness and leaving the process alive for the Aspire host.");
    // No-arg CreateBuilder(): the runner has its own --migrate/--connection arg
    // conventions, so we do not hand ASP.NET's config builder that arg array.
    var host = WebApplication.CreateBuilder().Build();
    host.MapGet("/", () => Results.Ok(new { status = "ready", migrations = true }));
    // cspell:ignore healthz
    host.MapGet("/healthz", () => Results.Ok());
    await host.RunAsync();
}

return 0;

string? argAfter(string name)
{
    var i = Array.FindIndex(args, a => a.Equals(name, StringComparison.OrdinalIgnoreCase));
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}
