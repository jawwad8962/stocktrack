using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;

namespace StockTrack.Api.Errors;

/// <summary>
/// Turns a body that cannot be read (broken JSON, an unknown field, text where a number belongs)
/// into a 400 that says where the problem is.
/// </summary>
public class UnreadableRequestHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext context,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not BadHttpRequestException badRequest)
        {
            return false;
        }

        var detail = badRequest.InnerException is JsonException { Path: { Length: > 0 } path }
            ? $"The request body has an unknown field or a wrong value at '{path}'."
            : "The request body is missing or is not valid JSON.";

        await TypedResults
            .Problem(title: "Request could not be read", detail: detail, statusCode: badRequest.StatusCode)
            .ExecuteAsync(context);

        return true;
    }
}
