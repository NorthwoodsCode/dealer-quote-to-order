using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using DealerQuoteToOrder.Domain.Catalog;
using DealerQuoteToOrder.Domain.Configurator;
using DealerQuoteToOrder.Domain.Pricing;
using DealerQuoteToOrder.Domain.Seed;

namespace DealerQuoteToOrder.Domain.Preview;

/// <summary>
/// The business rules the browser-only preview runs: configuration validation with price, and
/// contract pricing with quantity breaks. Each function takes a JSON string and returns one, in
/// the shapes of the storefront contract, so the web app can call them through WebAssembly.
/// Prices come from the embedded seed the same way the mock ERP computes them.
/// </summary>
public static class PreviewFunctions
{
    /// <summary>The <c>source</c> every preview price carries: the storefront contract value reserved for the browser-only preview.</summary>
    public const string PriceSource = "simulated";

    private const int MaxQuantity = 9999;
    private const int MaxLines = 50;
    private const string BaseUom = "EA";

    private static readonly Lazy<PriceBook> Book = new(() => new PriceBook(SeedData.Load()));

    /// <summary>Validates a configuration and, for a known customer, prices it.</summary>
    /// <param name="json">A <see cref="PreviewValidateRequest"/> as JSON.</param>
    /// <returns>A <see cref="PreviewConfigurationResult"/> as JSON, or a <see cref="PreviewError"/>.</returns>
    public static string ValidateConfiguration(string json)
    {
        if (!TryRead(json, PreviewJsonContext.Default.PreviewValidateRequest, out PreviewValidateRequest? request, out string error))
        {
            return error;
        }

        string model = request.Model ?? string.Empty;
        if (!ConfigurableModels.TryGet(model, out IConfigurableModel? found))
        {
            return Fail(404, "model", $"No configurable model '{model}'.");
        }

        if (request.Selections is null)
        {
            return Fail(400, "selections", "selections is required.");
        }

        int qty = request.Qty ?? 1;
        if (qty is < 1 or > MaxQuantity)
        {
            return Fail(400, "qty", $"qty must be from 1 to {MaxQuantity}.");
        }

        PriceBook book = Book.Value;
        if (request.CustomerId is not null && !book.HasCustomer(request.CustomerId))
        {
            return Fail(400, "customerId", $"Unknown customer '{request.CustomerId}'.");
        }

        ConfigurationResult result = found.Validate(request.Selections);
        PreviewConfiguredPrice? price = null;
        if (request.CustomerId is not null && book.Find(request.CustomerId, found.Schema.BaseProductId) is { } basePrice)
        {
            PriceQuote quote = PriceCalculator.Quote(basePrice.Product, basePrice.Price, BaseUom, qty);
            ConfiguredPrice composed = ConfiguredPricing.Compose(result, quote.ListPrice, quote.UnitPrice);
            price = new PreviewConfiguredPrice(
                composed.Base,
                [.. composed.Adders.Select(adder => new PreviewPriceAdder(adder.RuleId, adder.Label, adder.Amount))],
                composed.ContractAdjustment,
                composed.Total,
                quote.Currency,
                PriceSource,
                (request.AsOf ?? DateTimeOffset.UtcNow).ToUniversalTime());
        }

        return JsonSerializer.Serialize(
            new PreviewConfigurationResult(
                result.Model,
                result.Valid,
                [.. result.Violations.Select(violation => new PreviewViolation(violation.RuleId, violation.Message, violation.OptionIds))],
                result.Derived,
                [.. result.Bom.Select(line => new PreviewBomLine(line.Sku, line.Description, line.Qty))],
                price,
                result.LeadTimeDays),
            PreviewJsonContext.Default.PreviewConfigurationResult);
    }

    /// <summary>Prices catalog lines at a customer's contract prices.</summary>
    /// <param name="json">A <see cref="PreviewPriceRequest"/> as JSON.</param>
    /// <returns>A <see cref="PreviewPricingResponse"/> as JSON, or a <see cref="PreviewError"/>.</returns>
    public static string PriceLines(string json)
    {
        if (!TryRead(json, PreviewJsonContext.Default.PreviewPriceRequest, out PreviewPriceRequest? request, out string error))
        {
            return error;
        }

        PriceBook book = Book.Value;
        if (request.CustomerId is null || !book.HasCustomer(request.CustomerId))
        {
            return Fail(400, "customerId", $"Unknown customer '{request.CustomerId}'.");
        }

        List<PreviewPriceLine> lines = request.Lines ?? [];
        if (lines.Count is < 1 or > MaxLines)
        {
            return Fail(400, "lines", $"lines must hold from 1 to {MaxLines} entries.");
        }

        DateTimeOffset asOf = (request.AsOf ?? DateTimeOffset.UtcNow).ToUniversalTime();
        List<PreviewPriceResult> results = [];
        for (int index = 0; index < lines.Count; index++)
        {
            PreviewPriceLine line = lines[index];
            Priced? priced = string.IsNullOrWhiteSpace(line.ProductId) ? null : book.Find(request.CustomerId, line.ProductId);
            if (priced is null)
            {
                return Fail(400, $"lines[{index}].productId", $"Unknown product '{line.ProductId}'.");
            }

            string uom = line.Uom ?? string.Empty;
            if (!priced.Product.Sells(uom))
            {
                return Fail(400, $"lines[{index}].uom", $"Product '{priced.Product.Id}' is not sold in unit '{uom}'.");
            }

            if (line.Qty is < 1 or > MaxQuantity)
            {
                return Fail(400, $"lines[{index}].qty", $"qty must be from 1 to {MaxQuantity}.");
            }

            PriceQuote quote = PriceCalculator.Quote(priced.Product, priced.Price, uom, line.Qty);
            results.Add(new PreviewPriceResult(
                quote.ProductId,
                quote.Uom,
                quote.Qty,
                quote.UnitPrice,
                quote.ExtendedPrice,
                quote.ListPrice,
                quote.Currency,
                PriceSource,
                asOf,
                BreaksIn(priced.Product, priced.Price, uom)));
        }

        return JsonSerializer.Serialize(new PreviewPricingResponse(results), PreviewJsonContext.Default.PreviewPricingResponse);
    }

    // The mock ERP lists breaks in the requested unit: the minimum rounds up to whole units and the
    // price is the base-unit price times the unit factor. The Api passes that list through unchanged.
    private static List<PreviewPriceBreak> BreaksIn(Product product, ContractPrice price, string uom)
    {
        int factor = product.Unit(uom).Factor;
        return [.. price.Breaks
            .OrderBy(priceBreak => priceBreak.MinQty)
            .Select(priceBreak => new PreviewPriceBreak(
                (priceBreak.MinQty + factor - 1) / factor,
                Math.Round(priceBreak.UnitPrice * factor, 2, MidpointRounding.ToEven)))];
    }

    internal static bool TryRead<T>(string json, JsonTypeInfo<T> info, [NotNullWhen(true)] out T? value, out string error)
        where T : class
    {
        try
        {
            T? parsed = JsonSerializer.Deserialize(json, info);
            if (parsed is not null)
            {
                value = parsed;
                error = string.Empty;
                return true;
            }

            error = Fail(400, "request", "The request body is empty.");
        }
        catch (JsonException exception)
        {
            error = Fail(400, "request", $"The request is not valid JSON: {exception.Message}");
        }
        catch (ArgumentNullException)
        {
            error = Fail(400, "request", "The request body is empty.");
        }

        value = null;
        return false;
    }

    internal static string Fail(int status, string field, string message) =>
        JsonSerializer.Serialize(new PreviewError(new PreviewErrorBody(status, field, message)), PreviewJsonContext.Default.PreviewError);

    private sealed record Priced(Product Product, ContractPrice Price);

    private sealed class PriceBook(SeedSnapshot seed)
    {
        private readonly HashSet<string> customers = [.. seed.Customers.Select(customer => customer.Id)];
        private readonly Dictionary<string, Product> products = seed.Products.ToDictionary(product => product.Id, StringComparer.Ordinal);
        private readonly Dictionary<(string Customer, string Product), ContractPrice> prices = seed.Prices.ToDictionary(price => (price.CustomerId, price.ProductId));

        public bool HasCustomer(string customerId) => customers.Contains(customerId);

        public Priced? Find(string customerId, string productId) =>
            products.TryGetValue(productId, out Product? product) && prices.TryGetValue((customerId, productId), out ContractPrice? price)
                ? new Priced(product, price)
                : null;
    }
}
