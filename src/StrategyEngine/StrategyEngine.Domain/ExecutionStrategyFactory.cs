namespace BEX.StrategyEngine.Domain;

public sealed class ExecutionStrategyFactory : IExecutionStrategyFactory
{
    private readonly IStrategyAssignmentRepository _assignments;
    private readonly IReadOnlyDictionary<string, Func<IExecutionStrategy>> _registry;

    public ExecutionStrategyFactory(IStrategyAssignmentRepository assignments, IReadOnlyDictionary<string, Func<IExecutionStrategy>> registry)
    {
        _assignments = assignments;
        _registry = registry;
    }

    public IExecutionStrategy ResolveExecutionStrategy(string clientId, string instrumentClass)
        => Resolve(clientId, instrumentClass, _assignments, _registry);

    private static IExecutionStrategy Resolve(
        string clientId,
        string instrumentClass,
        IStrategyAssignmentRepository assignments,
        IReadOnlyDictionary<string, Func<IExecutionStrategy>> registry)
    {
        var assignment = assignments.GetAssignment(clientId, instrumentClass);
        var (strategyId, _) = Pick(assignment, clientId);
        if (!registry.TryGetValue(strategyId, out var factory))
            throw new InvalidOperationException($"No execution strategy registered for StrategyId '{strategyId}'.");
        return factory();
    }

    public static (string StrategyId, string Version) Pick(StrategyAssignment assignment, string clientId)
    {
        if (assignment.HasCanary && CanaryBucket(clientId, assignment.InstrumentClass) < assignment.CanaryWeight)
            return (assignment.CanaryStrategyId!, assignment.CanaryVersion!);
        return (assignment.StrategyId, assignment.Version);
    }

    private static int CanaryBucket(string clientId, string instrumentClass)
    {
        unchecked
        {
            var hash = (clientId + "::" + instrumentClass).GetHashCode();
            return Math.Abs(hash % 100);
        }
    }
}