namespace BEX.Settlement.Domain;

/// <summary>
/// Settlement rail used to settle a trade — CLS (continuous linked settlement),
/// correspondent bank, or bilateral between the counterparties.
/// </summary>
public enum SettlementMethod
{
    Cls,
    Correspondent,
    Bilateral
}
