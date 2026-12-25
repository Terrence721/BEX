namespace BEX.Settlement.Infrastructure;

using BEX.Settlement.Domain;
using BEX.Settlement.Infrastructure.Publishers;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for registering the Settlement Infrastructure layer services.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers the Infrastructure layer (settlement instruction store + the
    /// <c>trade.settled</c> event publisher). Cloud SQL replaces the in-memory
    /// repository when the production persistence pipeline lands.
    /// </summary>
    public static IServiceCollection AddSettlementInfrastructure(this IServiceCollection services)
    {
        // Settlement instruction store — a shared, in-memory stand-in until Cloud SQL replaces
        // it. Registered as a singleton (not scoped) so an instruction created in one request
        // is still visible to the next: a scoped in-memory dictionary would hand every request
        // scope a fresh, empty store, making the dashboard instructions screen a perpetual
        // "no instructions". Seeded with a settled and a pending leg for client-1's filled
        // ord-2003 (trade exec-2003-02, GBP/USD 250 @ 1.2841) so both the list and the
        // pending filter have rows.
        var settlementRepository = new InMemorySettlementRepository();
        settlementRepository.Add(new SettlementInstruction(
            "settle-2003-01", "exec-2003-02", "ord-2003", "client-1", "GBP/USD", "Buy",
            1.284100m, 250m, "J.P. Morgan Chase", "ssi-2003-01", SettlementMethod.Cls,
            new DateTimeOffset(2026, 1, 2, 9, 5, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 1, 4, 9, 5, 0, TimeSpan.Zero))
        {
            Status = SettlementStatus.Settled,
            ConfirmedAtUtc = new DateTimeOffset(2026, 1, 2, 9, 5, 30, TimeSpan.Zero),
            SettledAtUtc = new DateTimeOffset(2026, 1, 4, 10, 15, 0, TimeSpan.Zero),
            CreatedAt = new DateTimeOffset(2026, 1, 2, 9, 5, 10, TimeSpan.Zero),
        });
        settlementRepository.Add(new SettlementInstruction(
            "settle-2003-02", "exec-2003-02", "ord-2003", "client-1", "GBP/USD", "Buy",
            1.284100m, 250m, "J.P. Morgan Chase", "ssi-2003-02", SettlementMethod.Cls,
            new DateTimeOffset(2026, 1, 2, 9, 5, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 1, 4, 9, 5, 0, TimeSpan.Zero))
        {
            Status = SettlementStatus.Pending,
            CreatedAt = new DateTimeOffset(2026, 1, 2, 9, 5, 10, TimeSpan.Zero),
        });
        services.AddSingleton<ISettlementRepository>(settlementRepository);

        // Settlement event backbone: the Settlement service publishes to the
        // trade.settled Pub/Sub topic. The in-memory double stands in until the
        // GCP Pub/Sub publisher (workload-identity service account, item #13) lands.
        services.AddScoped<ISettlementEventPublisher, InMemorySettlementEventPublisher>();

        // Cross-context obligation: settlement hold gate. A client with an
        // unacknowledged Critical compliance alert is held; the Compliance
        // context marks/releases holds on the shared instance. The in-memory
        // double starts empty (no holds), so the Settlement service and its
        // tests run hermetically until the integration tests wire the bridge.
        services.AddScoped<ISettlementHoldGate, InMemorySettlementHoldGate>();
        return services;
    }
}
