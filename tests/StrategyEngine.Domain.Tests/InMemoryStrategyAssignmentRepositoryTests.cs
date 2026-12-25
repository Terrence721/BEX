using BEX.StrategyEngine.Domain;

namespace BEX.StrategyEngine.Domain.Tests;

public class InMemoryStrategyAssignmentRepositoryTests
{
    [Fact]
    public void GetAssignment_WithStoredAssignment_ReturnsTheStoredAssignment()
    {
        var assignment = new StrategyAssignment("client-1", "Spot", "mm-1", "1.0", DateTimeOffset.UtcNow);
        var repository = new InMemoryStrategyAssignmentRepository(assignment);

        var result = repository.GetAssignment("client-1", "Spot");

        Assert.Equal(assignment, result);
    }

    [Fact]
    public void GetAssignment_WithUnknownKey_Throws()
    {
        var repository = new InMemoryStrategyAssignmentRepository();

        var ex = Assert.Throws<InvalidOperationException>(() => repository.GetAssignment("client-1", "Spot"));
        Assert.Contains("client-1", ex.Message);
        Assert.Contains("Spot", ex.Message);
    }

    [Fact]
    public void SetAssignment_ForSameKey_ReplacesTheStoredAssignment()
    {
        var original = new StrategyAssignment("client-1", "Spot", "mm-1", "1.0", DateTimeOffset.UtcNow);
        var replacement = new StrategyAssignment("client-1", "Spot", "mm-1", "2.0", DateTimeOffset.UtcNow);
        var repository = new InMemoryStrategyAssignmentRepository(original);

        repository.SetAssignment(replacement);

        var result = repository.GetAssignment("client-1", "Spot");
        Assert.Equal("2.0", result.Version);
    }
}
