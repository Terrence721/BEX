using BEX.OMS.Domain;

namespace BEX.OMS.Infrastructure;

/// <summary>
/// In-memory FIX message repository (stands in for SQL-backed persistence until Phase 4).
/// Implements IFixMessageRepository for FIX session lifecycle tracking.
/// </summary>
public class FixMessageRepository : IFixMessageRepository
{
    private readonly Dictionary<string, FixMessage> _messages = new();
    private readonly Dictionary<string, FixMessage> _byOrderId = new();

    public async Task SaveAsync(FixMessage message, CancellationToken cancellationToken = default)
    {
        var ct = cancellationToken.IsCancellationRequested ? CancellationToken.None : cancellationToken;

        if (!string.IsNullOrEmpty(message.ClOrdId))
            _messages[message.ClOrdId] = message;

        if (!string.IsNullOrEmpty(message.ClOrdId) && message.Type == FixMessageType.ExecutionReport)
        {
            var key = $"order_{message.ClOrdId}";
            _byOrderId[key] = message;
        }

        await Task.Yield();
    }

    public async Task<FixMessage?> GetByClOrdIdAsync(string clOrdId, CancellationToken cancellationToken = default)
    {
        await Task.Yield();
        return _messages.GetValueOrDefault(clOrdId);
    }

    public async Task<FixMessage?> GetLatestByOrderIdAsync(string orderId, CancellationToken cancellationToken = default)
    {
        await Task.Yield();
        // Simple lookup - in production would query by order ID
        foreach (var msg in _messages.Values)
        {
            if (msg.ClOrdId == orderId && msg.Type == FixMessageType.ExecutionReport)
                return msg;
        }
        return null;
    }
}