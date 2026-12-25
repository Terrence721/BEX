// cspell:ignore EURUSD Scholes
namespace BEX.Pricing.Domain.Tests;

public sealed class PricingTests
{
    [Fact]
    public void CreatePricingQuote_DefaultValues()
    {
        var quote = new PricingQuote(
            "QUOTE-001",
            "EURUSD",
            1.0850m,
            1.0852m,
            1.0851m,
            PricingModel.Market,
            default);

        Assert.Equal("QUOTE-001", quote.QuoteId);
        Assert.Equal("EURUSD", quote.InstrumentId);
        Assert.Equal(1.0850m, quote.BidPrice);
        Assert.Equal(1.0852m, quote.AskPrice);
        Assert.Equal(1.0851m, quote.MidPrice);
        Assert.Equal(PricingModel.Market, quote.Model);
        Assert.Equal(DateTimeOffset.UtcNow.Date, quote.QuotedAt.Date);
    }

    [Fact]
    public void CreatePricingParameters_Valid()
    {
        var parameters = new PricingParameters(
            "SPY_20260115_500C",
            510.25m,
            500.00m,
            0.18m,
            0.045m,
            0.25m,
            PricingModel.BlackScholes);

        Assert.Equal("SPY_20260115_500C", parameters.InstrumentId);
        Assert.Equal(510.25m, parameters.SpotPrice);
        Assert.Equal(500.00m, parameters.StrikePrice);
        Assert.Equal(0.18m, parameters.Volatility);
        Assert.Equal(0.045m, parameters.RiskFreeRate);
        Assert.Equal(0.25m, parameters.TimeToExpiry);
        Assert.Equal(PricingModel.BlackScholes, parameters.Model);

        // A well-formed parameter set must not throw.
        parameters.Validate();
    }

    [Theory]
    [InlineData(0.00, 100.00, 0.20, 0.0, 0.0)]
    [InlineData(-1.00, 100.00, 0.20, 0.0, 0.0)]
    public void PricingParameters_Validate_RejectsNonPositiveSpotPrice(double spot, double strike, double vol, double rate, double tte)
    {
        var parameters = new PricingParameters(
            "EURUSD",
            (decimal)spot,
            (decimal)strike,
            (decimal)vol,
            (decimal)rate,
            (decimal)tte,
            PricingModel.Market);

        var ex = Assert.Throws<InvalidOperationException>(() => parameters.Validate());
        Assert.Equal("Spot price must be greater than zero.", ex.Message);
    }

    [Fact]
    public void PricingParameters_Validate_RejectsNegativeVolatility()
    {
        var parameters = new PricingParameters(
            "EURUSD",
            1.0850m,
            1.0850m,
            -0.20m,
            0.0m,
            0.0m,
            PricingModel.Market);

        var ex = Assert.Throws<InvalidOperationException>(() => parameters.Validate());
        Assert.Equal("Volatility must be non-negative.", ex.Message);
    }

    [Fact]
    public void PricingQuote_Immutability()
    {
        var original = new PricingQuote(
            "QUOTE-001",
            "EURUSD",
            1.0850m,
            1.0852m,
            1.0851m,
            PricingModel.Market,
            DateTimeOffset.UtcNow);

        var modified = original with { AskPrice = 1.0860m };

        Assert.Equal(1.0852m, original.AskPrice);
        Assert.Equal(1.0860m, modified.AskPrice);
        Assert.NotSame(original, modified);
    }
}
