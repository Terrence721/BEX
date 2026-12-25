namespace BEX.Settlement.Domain.Tests;

public sealed class SettlementInstructionTests
{
    private static SettlementInstruction CreateInstruction(
        DateTimeOffset? tradeDateUtc = null,
        DateTimeOffset? settlementDateUtc = null) => new(
        "STL-001",
        "TRD-001",
        "ORD-001",
        "CLIENT-001",
        "EURUSD",
        "Buy",
        1.0850m,
        1_000_000m,
        "CLS-BANK-A",
        "SSI-001",
        SettlementMethod.Cls,
        tradeDateUtc ?? DateTimeOffset.UtcNow,
        settlementDateUtc ?? DateTimeOffset.UtcNow.AddDays(2));

    [Fact]
    public void CreateInstruction_DefaultValues()
    {
        var instruction = CreateInstruction();

        Assert.Equal("STL-001", instruction.SettlementId);
        Assert.Equal("TRD-001", instruction.TradeId);
        Assert.Equal("ORD-001", instruction.OrderId);
        Assert.Equal("CLIENT-001", instruction.ClientId);
        Assert.Equal("EURUSD", instruction.InstrumentId);
        Assert.Equal("Buy", instruction.Side);
        Assert.Equal(1.0850m, instruction.ExecPrice);
        Assert.Equal(1_000_000m, instruction.ExecQty);
        Assert.Equal("CLS-BANK-A", instruction.Counterparty);
        Assert.Equal("SSI-001", instruction.SsiReference);
        Assert.Equal(SettlementMethod.Cls, instruction.Method);
        Assert.Equal(SettlementStatus.Pending, instruction.Status);
        Assert.Null(instruction.ConfirmedAtUtc);
        Assert.Null(instruction.SettledAtUtc);
        Assert.Null(instruction.FailureReason);
        Assert.False(instruction.IsFinal);
    }

    [Fact]
    public void Notional_IsPriceTimesQuantity()
    {
        var instruction = CreateInstruction();

        Assert.Equal(1_085_000m, instruction.Notional);
    }

    [Fact]
    public void Instruction_Immutability()
    {
        var original = CreateInstruction();
        var confirmedAt = DateTimeOffset.UtcNow;

        var confirmed = original with
        {
            Status = SettlementStatus.Confirmed,
            ConfirmedAtUtc = confirmedAt,
        };

        Assert.Equal(SettlementStatus.Pending, original.Status);
        Assert.Null(original.ConfirmedAtUtc);
        Assert.Equal(SettlementStatus.Confirmed, confirmed.Status);
        Assert.Equal(confirmedAt, confirmed.ConfirmedAtUtc);
        Assert.NotSame(original, confirmed);
        Assert.False(original.IsFinal);
        Assert.False(confirmed.IsFinal);
    }

    [Fact]
    public void IsFinal_TrueForSettledAndFailed()
    {
        var instruction = CreateInstruction();

        Assert.True((instruction with { Status = SettlementStatus.Settled }).IsFinal);
        Assert.True((instruction with { Status = SettlementStatus.Failed }).IsFinal);
        Assert.False((instruction with { Status = SettlementStatus.Confirmed }).IsFinal);
    }

    [Fact]
    public void Enums_ValuesAreDistinct()
    {
        Assert.NotEqual(SettlementMethod.Cls, SettlementMethod.Correspondent);
        Assert.NotEqual(SettlementMethod.Correspondent, SettlementMethod.Bilateral);
        Assert.NotEqual(SettlementStatus.Pending, SettlementStatus.Confirmed);
        Assert.NotEqual(SettlementStatus.Confirmed, SettlementStatus.Settled);
        Assert.NotEqual(SettlementStatus.Settled, SettlementStatus.Failed);
    }
}
