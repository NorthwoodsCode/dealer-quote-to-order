using DealerQuoteToOrder.Api.Carts;
using DealerQuoteToOrder.Api.Catalog;
using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Domain.Carts;
using DealerQuoteToOrder.Domain.Catalog;

namespace DealerQuoteToOrder.Api.Agent;

/// <summary>
/// The consequential tool: applies add, update and remove changes to the customer's cart. The whole request is checked against a
/// copy of the cart first; one reason names the change index, and nothing is written unless every change passes.
/// </summary>
public sealed class AgentCartEditor(CartRepository carts, CartPresenter presenter, ProductCatalog catalog, AgentOptions options)
{
    private const int MaxChanges = 25;
    private const int MaxQuantity = 9999;

    private static readonly string[] Actions = ["add", "update", "remove"];
    private static readonly string[] Units = ["EA", "PK", "CT"];

    /// <summary>Validates and applies the changes, then returns the priced cart marked agent-prepared.</summary>
    public async Task<AgentCallResult> SetLinesAsync(string customerId, SetCartLinesRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        List<AgentCartChange> changes = request.Changes ?? [];
        if (changes.Count is < 1 or > MaxChanges)
        {
            return AgentCallResult.Rejected("changes", $"changes must hold from 1 to {MaxChanges} entries.");
        }

        CartEntity entity = await carts.GetOrCreateAsync(customerId, cancellationToken);
        Cart cart = CartRepository.ToDomain(entity);
        IReadOnlyDictionary<string, Product> products = await catalog.FindManyAsync(changes.Select(change => change.ProductId ?? string.Empty), cancellationToken);
        Dictionary<string, string[]> errors = Validate(changes, cart, products);
        if (errors.Count > 0)
        {
            return AgentCallResult.Rejected(errors);
        }

        foreach (AgentCartChange change in changes)
        {
            cart = Apply(cart, change);
        }

        await carts.SaveAsync(entity, cart, cancellationToken, agentPrepared: true);
        return AgentCallResult.Ok(await presenter.PresentAsync(cart, entity.UpdatedAt, entity.AgentPreparedAt, cancellationToken));
    }

    private static CartLine? Find(Cart cart, string productId, string uom) =>
        cart.Lines.FirstOrDefault(line => line.Configuration is null && line.ProductId == productId && line.Uom == uom);

    private static Cart Apply(Cart cart, AgentCartChange change)
    {
        string productId = change.ProductId!;
        string uom = change.Uom!;
        return change.Action switch
        {
            "add" => cart.Add(new CartLine(Guid.NewGuid(), productId, uom, change.Qty!.Value, null)),
            "update" => cart.ChangeQty(Find(cart, productId, uom)!.Id, change.Qty!.Value),
            _ => cart.Remove(Find(cart, productId, uom)!.Id),
        };
    }

    private Dictionary<string, string[]> Validate(List<AgentCartChange> changes, Cart cart, IReadOnlyDictionary<string, Product> products)
    {
        Dictionary<string, string[]> errors = [];
        Dictionary<(string ProductId, string Uom), int> quantities = cart.Lines
            .Where(line => line.Configuration is null)
            .ToDictionary(line => (line.ProductId, line.Uom), line => line.Qty);
        int lineCount = cart.Lines.Count;
        int lastAdd = -1;
        for (int index = 0; index < changes.Count; index++)
        {
            AgentCartChange change = changes[index];
            string? reason = CheckShape(change, products, out Product? product);
            if (reason is null)
            {
                (string ProductId, string Uom) key = (product!.Id, change.Uom!);
                bool exists = quantities.TryGetValue(key, out int current);
                reason = change.Action switch
                {
                    "add" => CheckQuantity(exists ? current + change.Qty!.Value : change.Qty!.Value, exists),
                    "update" => exists ? CheckQuantity(change.Qty!.Value, exists: false) : $"The cart has no {product.Id} line in {change.Uom} to update.",
                    _ => exists ? null : $"The cart has no {product.Id} line in {change.Uom} to remove.",
                };
                if (reason is null)
                {
                    lineCount += Track(quantities, key, change, exists);
                    lastAdd = change.Action == "add" ? index : lastAdd;
                }
            }

            if (reason is not null)
            {
                errors[$"changes[{index}]"] = [reason];
            }
        }

        // Only an add can raise the line count, so a request of updates and removes is never held to the cap.
        if (errors.Count == 0 && lastAdd >= 0 && lineCount > options.MaxCartLines)
        {
            errors[$"changes[{lastAdd}]"] = [$"The cart would hold {lineCount} lines, above the cap of {options.MaxCartLines}."];
        }

        return errors;
    }

    private static int Track(Dictionary<(string ProductId, string Uom), int> quantities, (string ProductId, string Uom) key, AgentCartChange change, bool exists)
    {
        switch (change.Action)
        {
            case "add":
                quantities[key] = (exists ? quantities[key] : 0) + change.Qty!.Value;
                return exists ? 0 : 1;
            case "update":
                quantities[key] = change.Qty!.Value;
                return 0;
            default:
                quantities.Remove(key);
                return -1;
        }
    }

    private string? CheckQuantity(int resulting, bool exists) =>
        resulting > options.MaxLineQuantity
            ? $"A quantity of {resulting} is above the per-line cap of {options.MaxLineQuantity}{(exists ? " (the cart line already holds some)" : string.Empty)}."
            : null;

    private static string? CheckShape(AgentCartChange change, IReadOnlyDictionary<string, Product> products, out Product? product)
    {
        product = null;
        if (change.Action is null || !Actions.Contains(change.Action, StringComparer.Ordinal))
        {
            return "action must be add, update or remove.";
        }

        if (string.IsNullOrWhiteSpace(change.ProductId) || !products.TryGetValue(change.ProductId, out product))
        {
            return $"Unknown product '{change.ProductId}'.";
        }

        if (product.IsConfigurable)
        {
            return $"Product '{product.Id}' is configurable; configure it in the storefront, not through a tool.";
        }

        if (change.Uom is null || !Units.Contains(change.Uom, StringComparer.Ordinal) || !product.Sells(change.Uom))
        {
            return $"Product '{product.Id}' is not sold in unit '{change.Uom}'.";
        }

        if (change.Action != "remove" && change.Qty is not (>= 1 and <= MaxQuantity))
        {
            return $"qty must be from 1 to {MaxQuantity} for {change.Action}.";
        }

        return null;
    }
}
