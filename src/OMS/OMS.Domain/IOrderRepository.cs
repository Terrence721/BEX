namespace BEX.OMS.Domain;

/// <summary>
/// Repository for order persistence and retrieval.
/// </summary>
public interface IOrderRepository
{
    /// <summary>
    /// Gets an order by its ID.
    /// </summary>
    Order? GetById(string orderId);

    /// <summary>
    /// Gets all orders for a client.
    /// </summary>
    IEnumerable<Order> GetByClientId(string clientId);

    /// <summary>
    /// Gets all orders for an instrument.
    /// </summary>
    IEnumerable<Order> GetByInstrumentId(string instrumentId);

    /// <summary>
    /// Gets orders matching a status filter.
    /// </summary>
    IEnumerable<Order> GetByStatus(OrderStatus status);

    /// <summary>
    /// Adds a new order.
    /// </summary>
    void Add(Order order);

    /// <summary>
    /// Updates an existing order.
    /// </summary>
    void Update(Order order);

    /// <summary>
    /// Removes an order.
    /// </summary>
    bool Remove(string orderId);
}

/// <summary>
/// Repository for client operations.
/// </summary>
public interface IClientRepository
{
    /// <summary>
    /// Gets a client by its ID.
    /// </summary>
    Client? GetById(string clientId);

    /// <summary>
    /// Adds a new client.
    /// </summary>
    void Add(Client client);

    /// <summary>
    /// Updates an existing client.
    /// </summary>
    void Update(Client client);

    /// <summary>
    /// Gets all clients of a given type.
    /// </summary>
    IEnumerable<Client> GetByType(ClientType type);
}