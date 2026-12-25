using BEX.OMS.Domain;

namespace BEX.OMS.Application;

/// <summary>
/// Interface for FIX session management and order routing to/from third-party venues.
/// Implements Phase 3 Third-party GA FIX connectivity.
/// </summary>
public interface IFixApplicationService
{
    /// <summary>
    /// Process an incoming FIX order single (New Order).
    /// </summary>
    Task<Order> ProcessOrderSingleAsync(FixMessage message, CancellationToken cancellationToken = default);

    /// <summary>
    /// Process an incoming FIX order cancel/replace.
    /// </summary>
    Task<Order> ProcessOrderCancelReplaceAsync(FixMessage message, CancellationToken cancellationToken = default);

    /// <summary>
    /// Process an incoming FIX order cancel.
    /// </summary>
    Task<Order> ProcessOrderCancelAsync(FixMessage message, CancellationToken cancellationToken = default);

    /// <summary>
    /// Send an execution report back to the FIX client.
    /// </summary>
    Task<FixMessage> SendExecutionReportAsync(FixMessage report);

    /// <summary>
    /// Established FIX session state.
    /// </summary>
    FixSessionState SessionState { get; }

    /// <summary>
    /// Connect to the FIX gateway (Apigee-terminating endpoint).
    /// </summary>
    Task ConnectAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Disconnect from the FIX gateway.
    /// </summary>
    Task DisconnectAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// FIX session state tracking.
/// </summary>
public sealed record FixSessionState
{
    public bool IsConnected { get; init; }
    public string? PeerIp { get; init; }
    public int? PeerPort { get; init; }
    public string? SessionId { get; init; }
    public DateTimeOffset? LastHeartbeat { get; init; }
    public DateTimeOffset? LastMessageSeq { get; init; }
}