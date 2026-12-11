using System.Globalization;
using DealerQuoteToOrder.Edi.Partners;

namespace DealerQuoteToOrder.Edi.X12;

/// <summary>
/// Wraps the body of one transaction set in ST/SE, GS/GE and ISA/IEA with correct counts and control numbers. The date and time
/// come from the caller, never from a clock, so the output is reproducible.
/// </summary>
public sealed class InterchangeBuilder
{
    private const int InterchangeIdWidth = 15;
    private const string InterchangeVersion = "00401";

    private readonly InterchangeParty sender;
    private readonly InterchangeParty receiver;
    private readonly string usageIndicator;
    private readonly string version;
    private readonly Delimiters delimiters;

    /// <summary>Creates a builder for an explicit sender and receiver.</summary>
    /// <param name="sender">Who the interchange comes from.</param>
    /// <param name="receiver">Who it goes to.</param>
    /// <param name="usageIndicator">ISA15: <c>T</c> or <c>P</c>.</param>
    /// <param name="version">GS08, for example <c>004010</c>; ISA12 is fixed at <c>00401</c>.</param>
    /// <param name="delimiters">The separators to write.</param>
    public InterchangeBuilder(InterchangeParty sender, InterchangeParty receiver, string usageIndicator, string version, Delimiters delimiters)
    {
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(receiver);
        ArgumentException.ThrowIfNullOrEmpty(usageIndicator);
        ArgumentException.ThrowIfNullOrEmpty(version);
        ArgumentNullException.ThrowIfNull(delimiters);
        this.sender = sender;
        this.receiver = receiver;
        this.usageIndicator = usageIndicator;
        this.version = version;
        this.delimiters = delimiters;
    }

    /// <summary>A builder for documents we send to the partner: our ids as sender, the profile's delimiters.</summary>
    /// <param name="profile">The partner profile.</param>
    public static InterchangeBuilder ToPartner(PartnerProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return new InterchangeBuilder(
            new InterchangeParty(profile.Interchange.OurQualifier, profile.Interchange.OurId, profile.Group.OurId),
            new InterchangeParty(profile.Interchange.PartnerQualifier, profile.Interchange.PartnerId, profile.Group.PartnerId),
            profile.Interchange.UsageIndicator,
            profile.Version,
            profile.Delimiters);
    }

    /// <summary>A builder for documents the partner sends us: the partner's ids as sender, with the delimiters the partner chose. Used for certification samples and tests.</summary>
    /// <param name="profile">The partner profile.</param>
    /// <param name="delimiters">The separators the partner's document declares.</param>
    public static InterchangeBuilder FromPartner(PartnerProfile profile, Delimiters delimiters)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return new InterchangeBuilder(
            new InterchangeParty(profile.Interchange.PartnerQualifier, profile.Interchange.PartnerId, profile.Group.PartnerId),
            new InterchangeParty(profile.Interchange.OurQualifier, profile.Interchange.OurId, profile.Group.OurId),
            profile.Interchange.UsageIndicator,
            profile.Version,
            delimiters);
    }

    /// <summary>Builds the complete interchange text, one segment per line.</summary>
    /// <param name="functionalId">GS01: <c>FA</c>, <c>PR</c>, <c>SH</c>, <c>IN</c> or <c>PO</c>.</param>
    /// <param name="transactionSet">ST01: <c>997</c>, <c>855</c>, <c>856</c>, <c>810</c> or <c>850</c>.</param>
    /// <param name="body">The segments between ST and SE.</param>
    /// <param name="numbers">The control numbers to stamp.</param>
    /// <param name="now">The moment to stamp, in UTC.</param>
    public string Build(string functionalId, string transactionSet, IReadOnlyList<SegmentSpec> body, ControlNumbers numbers, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrEmpty(functionalId);
        ArgumentException.ThrowIfNullOrEmpty(transactionSet);
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(numbers);

        DateTime utc = now.UtcDateTime;
        string date = utc.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        string time = utc.ToString("HHmm", CultureInfo.InvariantCulture);
        X12Writer writer = new(delimiters);

        List<string> lines =
        [
            Isa(numbers, utc),
            writer.Segment(new SegmentSpec("GS", functionalId, sender.GroupId, receiver.GroupId, date, time, numbers.GroupText, "X", version)),
            writer.Segment(new SegmentSpec("ST", transactionSet, numbers.TransactionText)),
            .. body.Select(writer.Segment),
            writer.Segment(new SegmentSpec("SE", (body.Count + 2).ToString(CultureInfo.InvariantCulture), numbers.TransactionText)),
            writer.Segment(new SegmentSpec("GE", "1", numbers.GroupText)),
            writer.Segment(new SegmentSpec("IEA", "1", numbers.InterchangeText)),
        ];
        return X12Writer.Document(lines);
    }

    private string Isa(ControlNumbers numbers, DateTime utc) =>
        string.Join(
            delimiters.Element,
            "ISA",
            "00",
            new string(' ', 10),
            "00",
            new string(' ', 10),
            sender.Qualifier,
            sender.InterchangeId.PadRight(InterchangeIdWidth),
            receiver.Qualifier,
            receiver.InterchangeId.PadRight(InterchangeIdWidth),
            utc.ToString("yyMMdd", CultureInfo.InvariantCulture),
            utc.ToString("HHmm", CultureInfo.InvariantCulture),
            "U",
            InterchangeVersion,
            numbers.InterchangeText,
            "0",
            usageIndicator,
            delimiters.Component.ToString()) + delimiters.Segment;
}
