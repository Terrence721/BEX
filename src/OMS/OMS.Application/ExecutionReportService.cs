using BEX.OMS.Domain;

namespace BEX.OMS.Application;

/// <summary>
/// Implementation of execution report operations using the execution report repository.
/// </summary>
public sealed class ExecutionReportService : IExecutionReportService
{
    private readonly IExecutionReportRepository _executionReportRepository;

    public ExecutionReportService(IExecutionReportRepository executionReportRepository)
    {
        _executionReportRepository = executionReportRepository;
    }

    public Task<IEnumerable<ExecutionReport>> GetExecutionReportsAsync(string orderId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_executionReportRepository.GetByOrderId(orderId));
    }

    public Task<ExecutionReport?> GetLatestExecutionReportAsync(string orderId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_executionReportRepository.GetLatestByOrderId(orderId));
    }
}