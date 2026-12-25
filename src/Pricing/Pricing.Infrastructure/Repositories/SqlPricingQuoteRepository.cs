using BEX.Pricing.Domain;
using Microsoft.Data.SqlClient;

namespace BEX.Pricing.Infrastructure.Repositories;

/// <summary>
/// SQL Server implementation of the pricing quote repository.
/// </summary>
public sealed class SqlPricingQuoteRepository : IPricingQuoteRepository
{
    private readonly string _connectionString;

    public SqlPricingQuoteRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public PricingQuote? GetById(string quoteId)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            SELECT QuoteId, InstrumentId, BidPrice, AskPrice, MidPrice, Model, QuotedAtUtc
            FROM dbo.PricingQuotes
            WHERE QuoteId = @QuoteId";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@QuoteId", quoteId);

        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        return ReadPricingQuote(reader);
    }

    public IEnumerable<PricingQuote> GetByInstrumentId(string instrumentId)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            SELECT QuoteId, InstrumentId, BidPrice, AskPrice, MidPrice, Model, QuotedAtUtc
            FROM dbo.PricingQuotes
            WHERE InstrumentId = @InstrumentId
            ORDER BY QuotedAtUtc DESC";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@InstrumentId", instrumentId);

        using var reader = command.ExecuteReader();
        var quotes = new List<PricingQuote>();
        while (reader.Read())
        {
            quotes.Add(ReadPricingQuote(reader));
        }
        return quotes;
    }

    public PricingQuote? GetLatestByInstrumentId(string instrumentId)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            SELECT TOP 1 QuoteId, InstrumentId, BidPrice, AskPrice, MidPrice, Model, QuotedAtUtc
            FROM dbo.PricingQuotes
            WHERE InstrumentId = @InstrumentId
            ORDER BY QuotedAtUtc DESC";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@InstrumentId", instrumentId);

        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        return ReadPricingQuote(reader);
    }

    public IEnumerable<PricingQuote> GetByModel(PricingModel model)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            SELECT QuoteId, InstrumentId, BidPrice, AskPrice, MidPrice, Model, QuotedAtUtc
            FROM dbo.PricingQuotes
            WHERE Model = @Model
            ORDER BY QuotedAtUtc DESC";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@Model", model.ToString());

        using var reader = command.ExecuteReader();
        var quotes = new List<PricingQuote>();
        while (reader.Read())
        {
            quotes.Add(ReadPricingQuote(reader));
        }
        return quotes;
    }

    public void Add(PricingQuote quote)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = @"
            INSERT INTO dbo.PricingQuotes (QuoteId, InstrumentId, BidPrice, AskPrice, MidPrice, Model, QuotedAtUtc)
            VALUES (@QuoteId, @InstrumentId, @BidPrice, @AskPrice, @MidPrice, @Model, @QuotedAtUtc)";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@QuoteId", quote.QuoteId);
        command.Parameters.AddWithValue("@InstrumentId", quote.InstrumentId);
        command.Parameters.AddWithValue("@BidPrice", quote.BidPrice);
        command.Parameters.AddWithValue("@AskPrice", quote.AskPrice);
        command.Parameters.AddWithValue("@MidPrice", quote.MidPrice);
        command.Parameters.AddWithValue("@Model", quote.Model.ToString());
        command.Parameters.AddWithValue("@QuotedAtUtc", quote.QuotedAtUtc);

        command.ExecuteNonQuery();
    }

    public bool Remove(string quoteId)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();

        const string sql = "DELETE FROM dbo.PricingQuotes WHERE QuoteId = @QuoteId";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@QuoteId", quoteId);

        return command.ExecuteNonQuery() > 0;
    }

    // The SELECT column order deliberately differs from the PricingQuote record's parameter order,
    // so every value is bound by name rather than position.
    private static PricingQuote ReadPricingQuote(SqlDataReader reader) =>
        new(
            QuoteId: reader.GetString(0),
            InstrumentId: reader.GetString(1),
            BidPrice: reader.GetDecimal(2),
            AskPrice: reader.GetDecimal(3),
            MidPrice: reader.GetDecimal(4),
            Model: Enum.Parse<PricingModel>(reader.GetString(5)),
            QuotedAtUtc: reader.GetDateTimeOffset(6));
}
