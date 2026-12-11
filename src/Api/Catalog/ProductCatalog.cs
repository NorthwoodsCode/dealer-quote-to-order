using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Domain.Catalog;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Catalog;

/// <summary>Reads Domain products from the database.</summary>
public sealed class ProductCatalog(AppDbContext db)
{
    /// <summary>Finds one product, or null.</summary>
    public async Task<Product?> FindAsync(string id, CancellationToken cancellationToken)
    {
        Data.Entities.ProductEntity? entity = await db.Products.AsNoTracking().SingleOrDefaultAsync(product => product.Id == id, cancellationToken);
        return entity is null ? null : ProductMapping.ToDomain(entity);
    }

    /// <summary>Finds the given products by id; unknown ids are simply absent from the result.</summary>
    public async Task<IReadOnlyDictionary<string, Product>> FindManyAsync(IEnumerable<string> ids, CancellationToken cancellationToken)
    {
        string[] wanted = [.. ids.Distinct(StringComparer.Ordinal)];
        List<Data.Entities.ProductEntity> entities = await db.Products.AsNoTracking()
            .Where(product => wanted.Contains(product.Id))
            .ToListAsync(cancellationToken);
        return entities.Select(ProductMapping.ToDomain).ToDictionary(product => product.Id, StringComparer.Ordinal);
    }
}
