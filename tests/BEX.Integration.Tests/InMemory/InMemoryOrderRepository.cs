using BEX.OMS.Domain;

namespace BEX.Integration.Tests.InMemory;

/// <summary>
/// In-memory implementation of IOrderRepository (stands in for the SQL-backed OMS store).
/// </summary>
public sealed class InMemoryOrderRepository : IOrderRepository
{
    private readonly Dictionary<string, Order> _orders = new(StringComparer.OrdinalIgnoreCase);

    public Order? GetById(string orderId) =>
        _orders.TryGetValue(orderId, out var order) ? order : null;

    public IEnumerable<Order> GetByClientId(string clientId) =>
        _orders.Values.Where(o => string.Equals(o.ClientId, clientId, StringComparison.OrdinalIgnoreCase));

    public IEnumerable<Order> GetByInstrumentId(string instrumentId) =>
        _orders.Values.Where(o => string.Equals(o.InstrumentId, instrumentId, StringComparison.OrdinalIgnoreCase));

    public IEnumerable<Order> GetByStatus(OrderStatus status) =>
        _orders.Values.Where(o => o.Status == status);

    public void Add(Order order)
    {
        if (_orders.ContainsKey(order.OrderId))
            throw new InvalidOperationException($"Order '{order.OrderId}' already exists.");
        _orders[order.OrderId] = order;
    }

    public void Update(Order order)
    {
        if (!_orders.ContainsKey(order.OrderId))
            throw new InvalidOperationException($"Order '{order.OrderId}' not found.");
        _orders[order.OrderId] = order;
    }

    public bool Remove(string orderId) =>
        _orders.Remove(orderId);
}
