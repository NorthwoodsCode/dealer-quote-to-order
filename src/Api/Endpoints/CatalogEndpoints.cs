using DealerQuoteToOrder.Api.Catalog;
using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Data.Entities;
using DealerQuoteToOrder.Api.Http;
using DealerQuoteToOrder.Domain.Catalog;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Endpoints;

/// <summary>Catalog routes: <c>/api/v1/products</c>. No prices travel on these routes.</summary>
public static class CatalogEndpoints
{
    private const int DefaultPageSize = 24;
    private const int MaxPageSize = 100;
    private const int MaxQueryLength = 100;

    /// <summary>Maps the catalog routes; both are anonymous.</summary>
    public static IEndpointRouteBuilder MapCatalog(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapGroup("/api/v1/products").AllowAnonymous();
        group.MapGet("/", ListAsync).WithName("listProducts");
        group.MapGet("/{id}", GetAsync).WithName("getProduct");
        return routes;
    }

    private static async Task<Results<Ok<ProductPageResponse>, ValidationProblem>> ListAsync(
        string? q,
        string? category,
        int? page,
        int? pageSize,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        Dictionary<string, string[]> errors = [];
        int pageNumber = page ?? 1;
        int size = pageSize ?? DefaultPageSize;
        if (pageNumber < 1)
        {
            errors["page"] = ["page must be at least 1."];
        }

        if (size is < 1 or > MaxPageSize)
        {
            errors["pageSize"] = [$"pageSize must be from 1 to {MaxPageSize}."];
        }

        if (q is not null && q.Length > MaxQueryLength)
        {
            errors["q"] = [$"q must be at most {MaxQueryLength} characters."];
        }

        ProductCategory? wanted = null;
        if (!string.IsNullOrEmpty(category))
        {
            if (CategoryWire.TryParse(category, out ProductCategory parsed))
            {
                wanted = parsed;
            }
            else
            {
                errors["category"] = [$"category must be one of {string.Join(", ", Enum.GetValues<ProductCategory>().Select(CategoryWire.ToWire))}."];
            }
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        IQueryable<ProductEntity> query = db.Products.AsNoTracking();
        if (wanted is not null)
        {
            string categoryName = wanted.Value.ToString();
            query = query.Where(product => product.Category == categoryName);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            string pattern = "%" + q.Trim().Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal) + "%";
            query = query.Where(product =>
                EF.Functions.Like(product.Id, pattern, "\\")
                || EF.Functions.Like(product.Name, pattern, "\\")
                || EF.Functions.Like(product.Description, pattern, "\\"));
        }

        int total = await query.CountAsync(cancellationToken);
        List<ProductEntity> rows = await query
            .OrderBy(product => product.Name)
            .ThenBy(product => product.Id)
            .Skip((pageNumber - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);
        return TypedResults.Ok(new ProductPageResponse([.. rows.Select(row => ProductResponse.From(ProductMapping.ToDomain(row)))], pageNumber, size, total));
    }

    private static async Task<Results<Ok<ProductResponse>, ProblemHttpResult>> GetAsync(string id, ProductCatalog catalog, CancellationToken cancellationToken)
    {
        Product? product = await catalog.FindAsync(id, cancellationToken);
        return product is null
            ? ProblemResults.NotFound($"No product '{id}'.")
            : TypedResults.Ok(ProductResponse.From(product));
    }
}
