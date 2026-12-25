using BEX.Analytics.Application;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddAnalyticsApplication(builder.Configuration);

var app = builder.Build();

app.MapAnalyticsEndpoints();

app.Run();