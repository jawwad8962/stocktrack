using Microsoft.AspNetCore.Http.HttpResults;

namespace StockTrack.Api.Errors;

/// <summary>The refusals a caller can get, in one place so their wording stays consistent.</summary>
public static class Problems
{
    public static ProblemHttpResult ProductNotFound(int id) => TypedResults.Problem(
        title: "Product not found",
        detail: $"There is no product with id {id}.",
        statusCode: StatusCodes.Status404NotFound);

    public static ProblemHttpResult WrongLogin() => TypedResults.Problem(
        title: "Could not sign in",
        detail: "The username or password is wrong.",
        statusCode: StatusCodes.Status401Unauthorized);

    public static ProblemHttpResult DuplicateSku(string sku) => TypedResults.Problem(
        title: "SKU already in use",
        detail: $"Another product already has the SKU '{sku}'.",
        statusCode: StatusCodes.Status409Conflict);

    public static ProblemHttpResult NotEnoughStock(int requested, int available) => TypedResults.Problem(
        title: "Not enough stock",
        detail: $"Cannot take out {requested}. Only {available} in stock.",
        statusCode: StatusCodes.Status409Conflict);

    public static ProblemHttpResult TooMuchStock(int requested, int available) => TypedResults.Problem(
        title: "Too much stock",
        detail: $"Cannot add {requested} to the {available} in stock. The total would pass the limit.",
        statusCode: StatusCodes.Status409Conflict);
}
