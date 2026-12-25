using Aspire.Hosting;
using Aspire.Hosting.Dotnet;

var builder = DistributedApplication.CreateBuilder(args);

var sql = builder.AddSqlServer("bex-sql")
    .WithLifetime(ContainerLifetime.Persistent);

var sqlDb = sql.AddDatabase("BexSql");

// One-shot schema work: run the StrategyEngine.Migrations runner against BexSql so
// a fresh database migrates and seeds before any API touches it. After the pass the
// runner stays alive hosting a Kestrel readiness endpoint; DCP owns the 5098 host
// port and forwards it to the internal port Kestrel binds, so every API that
// WaitFor(migrations) starts on a live, migrated schema.
var migrations = builder
    .AddDotnetProject("bex-migrations", "../StrategyEngine/StrategyEngine.Migrations/StrategyEngine.Migrations.csproj")
    .WithReference(sqlDb)
    .WaitFor(sqlDb)
    .WithHttpEndpoint(name: "http", port: 5098);

// Helper to add an API project with the BexSql connection string injected.
// Ports are pinned so the BEX.Web Vite dev proxy has stable targets.
IResourceBuilder<DotnetProjectResource> AddApi(string name, string projectPath, int port) =>
    builder.AddDotnetProject(name, projectPath)
        .WithReference(sqlDb)
        .WaitFor(sqlDb)
        .WaitFor(migrations)
        .WithHttpEndpoint(name: "http", port: port);

var oms = AddApi("oms-api", "../OMS/OMS.Api/OMS.Api.csproj", 5093);
var analytics = AddApi("analytics-api", "../Analytics/Analytics.Api/Analytics.Api.csproj", 5015);
var risk = AddApi("risk-api", "../Risk/Risk.Api/Risk.Api.csproj", 5000);
var compliance = AddApi("compliance-api", "../Compliance/Compliance.Api/Compliance.Api.csproj", 5035);
var pricing = AddApi("pricing-api", "../Pricing/Pricing.Api/Pricing.Api.csproj", 5024);
var referenceData = AddApi("reference-data-api", "../ReferenceData/ReferenceData.Api/ReferenceData.Api.csproj", 5075);
var settlement = AddApi("settlement-api", "../Settlement/Settlement.Api/Settlement.Api.csproj", 5052);
var strategyEngine = AddApi("strategy-engine-api", "../StrategyEngine/StrategyEngine.Api/StrategyEngine.Api.csproj", 5041);

builder.Build().Run();
