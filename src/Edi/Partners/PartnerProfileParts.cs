namespace DealerQuoteToOrder.Edi.Partners;

/// <summary>The ISA ids and qualifiers of both sides.</summary>
/// <param name="PartnerQualifier">ISA05 of the partner's documents and ISA07 of ours.</param>
/// <param name="PartnerId">The partner's interchange id.</param>
/// <param name="OurQualifier">Our qualifier.</param>
/// <param name="OurId">Our interchange id.</param>
/// <param name="UsageIndicator">ISA15: <c>T</c> test or <c>P</c> production.</param>
public sealed record InterchangeIds(string PartnerQualifier, string PartnerId, string OurQualifier, string OurId, string UsageIndicator);

/// <summary>The GS ids of both sides.</summary>
/// <param name="PartnerId">The partner's application id.</param>
/// <param name="OurId">Our application id.</param>
public sealed record GroupIds(string PartnerId, string OurId);

/// <summary>Which acknowledgments we send.</summary>
/// <param name="Send997">Send a 997 for every interchange received.</param>
/// <param name="Send855">Send an 855 for every order received.</param>
public sealed record AcknowledgmentSettings(bool Send997, bool Send855);

/// <summary>How shipments are announced.</summary>
/// <param name="Send856">Send a ship notice when an order ships.</param>
/// <param name="Gs1CompanyPrefix">The synthetic GS1 company prefix SSCC-18 numbers are built from.</param>
/// <param name="ExtensionDigit">The first SSCC digit.</param>
/// <param name="CarrierRequired">The partner requires a carrier code.</param>
/// <param name="BillOfLadingRequired">The partner requires a bill of lading number.</param>
public sealed record ShipNoticeSettings(bool Send856, string Gs1CompanyPrefix, string ExtensionDigit, bool CarrierRequired, bool BillOfLadingRequired);

/// <summary>Invoice delivery and terms.</summary>
/// <param name="Send810">Send an invoice when an order ships.</param>
/// <param name="TermsNetDays">ITD07.</param>
/// <param name="TermsDiscountPercent">ITD03.</param>
/// <param name="TermsDiscountDays">ITD05.</param>
public sealed record InvoiceSettings(bool Send810, int TermsNetDays, decimal TermsDiscountPercent, int TermsDiscountDays);
