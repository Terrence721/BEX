namespace BEX.StrategyEngine.Domain;

public sealed class InMemoryStrategyAssignmentRepository : IStrategyAssignmentRepository
{
    private readonly Dictionary<(string ClientId, string InstrumentClass), StrategyAssignment> _assignments = new();

    public InMemoryStrategyAssignmentRepository() : this(Array.Empty<StrategyAssignment>())
    {
    }

    public InMemoryStrategyAssignmentRepository(params StrategyAssignment[] assignments)
    {
        foreach (var assignment in assignments)
            SetAssignment(assignment);
    }

    public void SetAssignment(StrategyAssignment assignment) =>
        _assignments[(assignment.ClientId, assignment.InstrumentClass)] = assignment;

    public StrategyAssignment GetAssignment(string clientId, string instrumentClass)
    {
        if (!_assignments.TryGetValue((clientId, instrumentClass), out var assignment))
            throw new InvalidOperationException($"No strategy assignment found for client '{clientId}' and instrument class '{instrumentClass}'.");

        return assignment;
    }
}
