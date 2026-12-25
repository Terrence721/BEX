namespace BEX.OMS.Domain;

/// <summary>
/// Represents a client of the OMS, with regulatory classification and tier assignment.
/// Used for client onboarding, MiFID II reporting, and partner tier quota enforcement.
/// </summary>
public sealed record Client
(
    string ClientId,
    string Name,
    ClientType Type,
    string? CountryCode = null,
    string? TaxId = null,
    bool IsActive = true,
    DateTimeOffset? OnboardedAt = null
)
{
    /// <summary>
    /// Stamped with the current UTC time when the caller does not supply one,
    /// so an onboarding event is always attributable to the moment it was recorded.
    /// </summary>
    public DateTimeOffset? OnboardedAt { get; init; } = OnboardedAt == default ? DateTimeOffset.UtcNow : OnboardedAt;
}