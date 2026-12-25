using BEX.Analytics.Application;
using Microsoft.Extensions.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddAnalyticsApplication(builder.Configuration);
builder.Services.AddOpenApi();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.MapOpenApi();
app.MapSwagger();
app.MapAnalyticsEndpoints();

app.Run();