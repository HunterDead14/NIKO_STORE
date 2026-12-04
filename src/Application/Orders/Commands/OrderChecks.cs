using Application.Common.Interfaces.Queries;
using Application.Orders.Exceptions;
using Domain.Products;
using Domain.Users;
using LanguageExt;
using Unit = LanguageExt.Unit;

namespace Application.Orders.Commands;

internal static class OrderChecks
{
    public static async Task<Either<OrderException, Unit>> EnsureBuyerExistsAsync(
        this IUserQueries userQueries,
        UserId userId,
        CancellationToken cancellationToken)
        => (await userQueries.GetByIdAsync(userId, cancellationToken))
            .Match<Either<OrderException, Unit>>(
                Some: _ => Unit.Default,
                None: () => new OrderUserNotFoundException(userId));

    public static async Task<Either<OrderException, IReadOnlyList<Product>>> EnsureProductsExistAsync(
        this IProductQueries productQueries,
        IReadOnlyList<Guid> ids,
        CancellationToken cancellationToken)
    {
        var productIds = ids.Distinct().Select(id => new ProductId(id)).ToList();
        var products = await productQueries.GetByIdsAsync(productIds, cancellationToken);
        var missingIds = productIds.Except(products.Select(product => product.Id)).ToList();

        return missingIds.Count == 0
            ? Either<OrderException, IReadOnlyList<Product>>.Right(products)
            : new OrderProductsNotFoundException(missingIds);
    }
}
