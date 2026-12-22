# StrategyEngine.Api — multi-stage build for minimal production image
# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy csproj files and restore (leverages Docker layer caching)
COPY ["BEX.slnx", "."]
COPY ["src/StrategyEngine/StrategyEngine.Domain/StrategyEngine.Domain.csproj", "src/StrategyEngine/StrategyEngine.Domain/"]
COPY ["src/StrategyEngine/StrategyEngine.Infrastructure/StrategyEngine.Infrastructure.csproj", "src/StrategyEngine/StrategyEngine.Infrastructure/"]
COPY ["src/StrategyEngine/StrategyEngine.Api/StrategyEngine.Api.csproj", "src/StrategyEngine/StrategyEngine.Api/"]
COPY ["src/StrategyEngine/StrategyEngine.Migrations/StrategyEngine.Migrations.csproj", "src/StrategyEngine/StrategyEngine.Migrations/"]
RUN dotnet restore "src/StrategyEngine/StrategyEngine.Api/StrategyEngine.Api.csproj"

# Copy everything and build
COPY . .
WORKDIR /src/src/StrategyEngine/StrategyEngine.Api
RUN dotnet publish "StrategyEngine.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Runtime stage — distroless-like minimal image
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

# Copy published output
COPY --from=build /app/publish .

# Non-root user for security
USER app

ENTRYPOINT ["dotnet", "StrategyEngine.Api.dll"]