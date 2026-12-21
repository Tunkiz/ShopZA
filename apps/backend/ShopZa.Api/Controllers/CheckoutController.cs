using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using ShopZa.Application.Shopping;
using ShopZa.Contracts.Shopping;

namespace ShopZa.Api.Controllers;

[ApiController]
[Route("api/v1/checkout")]
public sealed class CheckoutController(ICheckoutService checkout) : ControllerBase
{
    [HttpPost("quote")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateQuote(
        CheckoutQuoteRequest request, CancellationToken cancellationToken)
    {
        var result = await checkout.CreateQuoteAsync(
            CurrentCustomerId(), GuestToken(), request, cancellationToken);
        return result.Failure is null
            ? Ok(result.Quote)
            : QuoteProblem(result.Failure.Value);
    }

    [HttpGet("{quoteId:guid}")]
    public async Task<IActionResult> GetQuote(Guid quoteId, CancellationToken cancellationToken)
    {
        var result = await checkout.GetQuoteAsync(
            CurrentCustomerId(), GuestToken(), quoteId, cancellationToken);
        return result.Failure is null
            ? Ok(result.Quote)
            : QuoteProblem(result.Failure.Value);
    }

    private Guid? CurrentCustomerId() =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    private string? GuestToken() =>
        Request.Headers.TryGetValue("X-ShopZa-Cart-Token", out var values)
            ? values.FirstOrDefault()
            : null;

    private IActionResult QuoteProblem(CheckoutQuoteFailure failure) => failure switch
    {
        CheckoutQuoteFailure.InvalidRequest =>
            Problem(statusCode: StatusCodes.Status400BadRequest, title: "A delivery location and valid fulfilment method are required"),
        CheckoutQuoteFailure.CartEmpty =>
            Problem(statusCode: StatusCodes.Status409Conflict, title: "Your cart is empty"),
        CheckoutQuoteFailure.CartUnavailable =>
            Problem(statusCode: StatusCodes.Status409Conflict, title: "Your cart has unavailable items or changed stock"),
        CheckoutQuoteFailure.QuoteExpired =>
            Problem(statusCode: StatusCodes.Status410Gone, title: "This checkout quote has expired"),
        CheckoutQuoteFailure.QuoteNotFound =>
            Problem(statusCode: StatusCodes.Status404NotFound, title: "Checkout quote not found"),
        _ => throw new InvalidOperationException("Unknown checkout quote failure.")
    };
}
