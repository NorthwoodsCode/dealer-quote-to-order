namespace DealerQuoteToOrder.Edi.Partners;

/// <summary>Thrown when a partner profile or an item cross-reference file is unreadable or breaks a rule. The message names the field or line.</summary>
/// <param name="message">What was wrong.</param>
public sealed class PartnerConfigurationException(string message) : Exception(message);
