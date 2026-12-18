using System.Text.Json;
using System.Text.Json.Serialization;
using DealerQuoteToOrder.Edi.X12;

namespace DealerQuoteToOrder.Edi.Partners;

/// <summary>
/// One trading partner, read from <c>edi/partners/{id}.json</c>. A partner is configuration only: ids, delimiters, required
/// segments, unit map, price tolerance, variance action and within-tolerance price, acknowledgment and invoice settings.
/// </summary>
/// <param name="Id">The partner id, for example <c>BIGBOX</c>; also the inbox and outbox folder name.</param>
/// <param name="Name">Display name.</param>
/// <param name="CustomerId">The seeded customer the partner's orders belong to.</param>
/// <param name="Version">The X12 version in GS08, <c>004010</c>.</param>
/// <param name="Interchange">ISA ids.</param>
/// <param name="Group">GS ids.</param>
/// <param name="Delimiters">What we write outbound; inbound documents declare their own.</param>
/// <param name="RequiredSegments">Segments an 850 must carry.</param>
/// <param name="ItemCrossReference">File name of the item cross-reference CSV beside the profile.</param>
/// <param name="UnitOfMeasureMap">Partner unit code to our unit and factor (see <see cref="UnitMapping"/>); unlisted codes pass through at factor 1.</param>
/// <param name="PriceTolerancePercent">The largest price difference, in percent, that is accepted as written.</param>
/// <param name="PriceVarianceAction">What happens beyond the tolerance; see <see cref="VarianceActions"/>.</param>
/// <param name="WithinTolerancePrice">Which price the 855 acknowledges inside the tolerance; see <see cref="WithinTolerancePrices"/>. Omitted means <c>contract</c>.</param>
/// <param name="Acknowledgments">Which acknowledgments we send.</param>
/// <param name="ShipNotice">856 settings.</param>
/// <param name="Invoice">810 settings.</param>
public sealed record PartnerProfile(
    string Id,
    string Name,
    string CustomerId,
    string Version,
    InterchangeIds Interchange,
    GroupIds Group,
    Delimiters Delimiters,
    IReadOnlyList<string> RequiredSegments,
    string ItemCrossReference,
    IReadOnlyDictionary<string, UnitMapping> UnitOfMeasureMap,
    decimal PriceTolerancePercent,
    string PriceVarianceAction,
    string? WithinTolerancePrice,
    AcknowledgmentSettings Acknowledgments,
    ShipNoticeSettings ShipNotice,
    InvoiceSettings Invoice)
{
    private const int MaxIdLength = 32;

    /// <summary>The <c>withinTolerancePrice</c> that applies: the profile's value, or <see cref="WithinTolerancePrices.Default"/> when the profile leaves it out.</summary>
    [JsonIgnore]
    public string ResolvedWithinTolerancePrice => WithinTolerancePrice ?? WithinTolerancePrices.Default;
    private const int MaxInterchangeIdLength = 15;
    private const int QualifierLength = 2;

    /// <summary>Reads and validates a profile.</summary>
    /// <param name="json">The profile JSON.</param>
    /// <returns>The profile.</returns>
    /// <exception cref="PartnerConfigurationException">The JSON is invalid, a required field is missing, or a value breaks a rule (the message names the field).</exception>
    public static PartnerProfile Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        PartnerProfile? profile;
        try
        {
            profile = JsonSerializer.Deserialize(json, EdiJsonContext.Default.PartnerProfile);
        }
        catch (JsonException exception)
        {
            throw UnitMappingConverter.IsMapError(exception)
                ? new PartnerConfigurationException(UnitMappingConverter.Describe(exception))
                : new PartnerConfigurationException($"The partner profile is not valid JSON: {exception.Message}");
        }

        if (profile is null)
        {
            throw new PartnerConfigurationException("The partner profile is empty.");
        }

        Validate(profile);
        return profile;
    }

    private static void Validate(PartnerProfile profile)
    {
        Require(profile.Id, "id");
        if (profile.Id.Length > MaxIdLength || !profile.Id.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_'))
        {
            throw new PartnerConfigurationException($"id must be 1 to {MaxIdLength} letters, digits, hyphens or underscores.");
        }

        Require(profile.Name, "name");
        Require(profile.CustomerId, "customerId");
        if (profile.Version != "004010")
        {
            throw new PartnerConfigurationException("version must be 004010.");
        }

        ValidateParts(profile);
        if (!VarianceActions.IsProfileAction(profile.PriceVarianceAction))
        {
            throw new PartnerConfigurationException($"priceVarianceAction must be {VarianceActions.AcceptAtContract}, {VarianceActions.RejectLine} or {VarianceActions.Hold}.");
        }

        if (profile.WithinTolerancePrice is not null && !WithinTolerancePrices.IsKnown(profile.WithinTolerancePrice))
        {
            throw new PartnerConfigurationException($"withinTolerancePrice must be {WithinTolerancePrices.Po} or {WithinTolerancePrices.Contract}.");
        }

        if (profile.PriceTolerancePercent < 0)
        {
            throw new PartnerConfigurationException("priceTolerancePercent must not be negative.");
        }

        if (profile.RequiredSegments is null || profile.RequiredSegments.Any(string.IsNullOrWhiteSpace))
        {
            throw new PartnerConfigurationException("requiredSegments must be a list of segment ids.");
        }

        Require(profile.ItemCrossReference, "itemCrossReference");
        if (profile.UnitOfMeasureMap is null)
        {
            throw new PartnerConfigurationException("unitOfMeasureMap is required (it may be empty).");
        }

        string? nullKey = profile.UnitOfMeasureMap.FirstOrDefault(pair => pair.Value is null).Key;
        if (nullKey is not null)
        {
            throw new PartnerConfigurationException($"unitOfMeasureMap.{nullKey} must be a unit code or an object with uom and factor.");
        }
    }

    private static void ValidateParts(PartnerProfile profile)
    {
        if (profile.Interchange is null || profile.Group is null || profile.Delimiters is null || profile.Acknowledgments is null || profile.ShipNotice is null || profile.Invoice is null)
        {
            throw new PartnerConfigurationException("interchange, group, delimiters, acknowledgments, shipNotice and invoice are required.");
        }

        InterchangeIds ids = profile.Interchange;
        Require(ids.PartnerQualifier, "interchange.partnerQualifier");
        Require(ids.OurQualifier, "interchange.ourQualifier");
        Require(ids.PartnerId, "interchange.partnerId");
        Require(ids.OurId, "interchange.ourId");
        Require(profile.Group.PartnerId, "group.partnerId");
        Require(profile.Group.OurId, "group.ourId");
        if (ids.PartnerId.Length > MaxInterchangeIdLength || ids.OurId.Length > MaxInterchangeIdLength)
        {
            throw new PartnerConfigurationException($"interchange ids must be at most {MaxInterchangeIdLength} characters.");
        }

        if (ids.UsageIndicator is not ("T" or "P"))
        {
            throw new PartnerConfigurationException("interchange.usageIndicator must be T or P.");
        }

        if (!profile.Delimiters.AreDistinct)
        {
            throw new PartnerConfigurationException("delimiters.element, component and segment must be three distinct characters.");
        }

        if (ids.PartnerQualifier.Length != QualifierLength || ids.OurQualifier.Length != QualifierLength)
        {
            throw new PartnerConfigurationException($"interchange qualifiers must be {QualifierLength} characters.");
        }

        char[] reserved = [profile.Delimiters.Element, profile.Delimiters.Component, profile.Delimiters.Segment];
        if (reserved.Any(character => char.IsAsciiLetterOrDigit(character) || character == ' '))
        {
            throw new PartnerConfigurationException("delimiters must not be letters, digits or spaces.");
        }

        if (new[] { ids.PartnerId, ids.OurId, profile.Group.PartnerId, profile.Group.OurId }.Any(id => id.IndexOfAny(reserved) >= 0))
        {
            throw new PartnerConfigurationException("interchange and group ids must not contain the profile's delimiters.");
        }

        ShipNoticeSettings ship = profile.ShipNotice;
        if (ship.Gs1CompanyPrefix is not { Length: >= 6 and <= 12 } || !ship.Gs1CompanyPrefix.All(char.IsAsciiDigit))
        {
            throw new PartnerConfigurationException("shipNotice.gs1CompanyPrefix must be 6 to 12 digits.");
        }

        if (ship.ExtensionDigit is not { Length: 1 } || !char.IsAsciiDigit(ship.ExtensionDigit[0]))
        {
            throw new PartnerConfigurationException("shipNotice.extensionDigit must be one digit.");
        }

        if (profile.Invoice.TermsNetDays < 0 || profile.Invoice.TermsDiscountDays < 0 || profile.Invoice.TermsDiscountPercent < 0)
        {
            throw new PartnerConfigurationException("invoice terms must not be negative.");
        }
    }

    private static void Require(string? value, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new PartnerConfigurationException($"{field} is required.");
        }
    }
}
