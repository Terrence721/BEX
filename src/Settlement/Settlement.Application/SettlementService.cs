namespace BEX.Settlement.Application;

using BEX.Settlement.Domain;

/// <summary>
/// Implementation of post-trade settlement operations using the settlement repository.
/// The state machine is Pending → Confirmed → Settled, with Pending/Confirmed → Failed
/// as the exception path; terminal states publish a <c>trade.settled</c> event.
/// </summary>
public sealed class SettlementService : ISettlementService
{
    private readonly ISettlementRepository _settlementRepository;
    private readonly ISettlementEventPublisher? _settlementEventPublisher;
    private readonly ISettlementHoldGate? _holdGate;

    public SettlementService(
        ISettlementRepository settlementRepository,
        ISettlementEventPublisher? settlementEventPublisher = null,
        ISettlementHoldGate? holdGate = null)
    {
        _settlementRepository = settlementRepository;
        _settlementEventPublisher = settlementEventPublisher;
        _holdGate = holdGate;
    }

    public Task<SettlementInstruction> CreateInstructionAsync(
        string tradeId,
        string orderId,
        string clientId,
        string instrumentId,
        string side,
        decimal execPrice,
        decimal execQty,
        string counterparty,
        string ssiReference,
        SettlementMethod method,
        DateTimeOffset? settlementDateUtc = null,
        CancellationToken cancellationToken = default)
    {
        var tradeDateUtc = DateTimeOffset.UtcNow;
        var settlementDate = settlementDateUtc ?? SettlementCalendar.SpotSettlementDate(tradeDateUtc);

        var instruction = new SettlementInstruction(
            Guid.NewGuid().ToString("N"),
            tradeId,
            orderId,
            clientId,
            instrumentId,
            side,
            execPrice,
            execQty,
            counterparty,
            ssiReference,
            method,
            tradeDateUtc,
            settlementDate);

        _settlementRepository.Add(instruction);

        return Task.FromResult(instruction);
    }

    public Task<SettlementInstruction?> GetByIdAsync(
        string settlementId,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_settlementRepository.GetById(settlementId));
    }

    public Task<IEnumerable<SettlementInstruction>> GetByClientAsync(
        string clientId,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_settlementRepository.GetByClientId(clientId));
    }

    public Task<IEnumerable<SettlementInstruction>> GetByTradeAsync(
        string tradeId,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_settlementRepository.GetByTradeId(tradeId));
    }

    public Task<IEnumerable<SettlementInstruction>> GetByStatusAsync(
        SettlementStatus status,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_settlementRepository.GetByStatus(status));
    }

    public Task<IEnumerable<SettlementInstruction>> GetPendingAsync(
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_settlementRepository.GetPending());
    }

    public Task<bool> ConfirmAsync(
        string settlementId,
        CancellationToken cancellationToken = default)
    {
        var instruction = _settlementRepository.GetById(settlementId);
        if (instruction is null || instruction.Status != SettlementStatus.Pending)
            return Task.FromResult(false);

        EnsureNotHeld(instruction, "confirm");

        var confirmed = instruction with
        {
            Status = SettlementStatus.Confirmed,
            ConfirmedAtUtc = DateTimeOffset.UtcNow,
        };

        return Task.FromResult(_settlementRepository.Update(confirmed));
    }

    public Task<bool> SettleAsync(
        string settlementId,
        CancellationToken cancellationToken = default)
    {
        var instruction = _settlementRepository.GetById(settlementId);
        if (instruction is null || instruction.Status != SettlementStatus.Confirmed)
            return Task.FromResult(false);

        EnsureNotHeld(instruction, "settle");

        var settled = instruction with
        {
            Status = SettlementStatus.Settled,
            SettledAtUtc = DateTimeOffset.UtcNow,
        };

        if (!_settlementRepository.Update(settled))
            return Task.FromResult(false);

        Publish(settled);
        return Task.FromResult(true);
    }

    public Task<bool> FailAsync(
        string settlementId,
        string reason,
        CancellationToken cancellationToken = default)
    {
        var instruction = _settlementRepository.GetById(settlementId);
        if (instruction is null || instruction.IsFinal)
            return Task.FromResult(false);

        EnsureNotHeld(instruction, "fail");

        var failed = instruction with
        {
            Status = SettlementStatus.Failed,
            FailureReason = reason,
        };

        if (!_settlementRepository.Update(failed))
            return Task.FromResult(false);

        Publish(failed);
        return Task.FromResult(true);
    }

    private void Publish(SettlementInstruction instruction) =>
        _settlementEventPublisher?.Publish(SettlementEvent.From(instruction));

    // Cross-context obligation: a client with an unacknowledged Critical
    // compliance alert is held by the gate; settlement transitions for that
    // client are rejected with the domain's own message (→ 400 via the
    // API's InvalidOperationException middleware) until the alert is
    // acknowledged and the hold is released.
    private void EnsureNotHeld(SettlementInstruction instruction, string action)
    {
        if (_holdGate is not null && _holdGate.IsHeld(instruction.ClientId))
        {
            throw new InvalidOperationException(
                $"Cannot {action} settlement '{instruction.SettlementId}': " +
                $"client '{instruction.ClientId}' is held by an unacknowledged critical compliance alert.");
        }
    }
}
