using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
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

    [HttpPost("confirm")]
    [Authorize(Roles = "Customer")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(
        CheckoutConfirmRequest request, CancellationToken cancellationToken)
    {
        var customerId = CurrentCustomerId();
        if (customerId is null)
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Customer authentication is required");

        var idempotencyKeys = Request.Headers["Idempotency-Key"];
        var idempotencyKey = idempotencyKeys.Count == 1 ? idempotencyKeys[0] : null;
        var result = await checkout.ConfirmAsync(
            customerId.Value, request.CheckoutSessionId, idempotencyKey, cancellationToken);
        return result.Failure is null
            ? Ok(result.Confirmation)
            : ConfirmationProblem(result.Failure.Value);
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

    private IActionResult ConfirmationProblem(CheckoutConfirmationFailure failure) => failure switch
    {
        CheckoutConfirmationFailure.InvalidRequest =>
            Problem(statusCode: StatusCodes.Status400BadRequest, title: "A valid checkout session and Idempotency-Key are required"),
        CheckoutConfirmationFailure.QuoteNotFound =>
            Problem(statusCode: StatusCodes.Status404NotFound, title: "Checkout quote not found"),
        CheckoutConfirmationFailure.QuoteExpired =>
            Problem(statusCode: StatusCodes.Status410Gone, title: "This checkout quote has expired"),
        CheckoutConfirmationFailure.CartChanged =>
            Problem(statusCode: StatusCodes.Status409Conflict, title: "Your cart changed after the quote was created"),
        CheckoutConfirmationFailure.CartUnavailable =>
            Problem(statusCode: StatusCodes.Status409Conflict, title: "Your cart or delivery option is unavailable"),
        CheckoutConfirmationFailure.DeliveryQuoteExpired =>
            Problem(statusCode: StatusCodes.Status410Gone, title: "The delivery quote has expired"),
        CheckoutConfirmationFailure.InsufficientStock =>
            Problem(statusCode: StatusCodes.Status409Conflict, title: "There is not enough stock to confirm checkout"),
        CheckoutConfirmationFailure.ReservationConflict =>
            Problem(statusCode: StatusCodes.Status409Conflict, title: "The stock reservation could not be created"),
        CheckoutConfirmationFailure.IdempotencyConflict =>
            Problem(statusCode: StatusCodes.Status409Conflict, title: "The Idempotency-Key was already used for another request"),
        CheckoutConfirmationFailure.CheckoutNotQuoted =>
            Problem(statusCode: StatusCodes.Status409Conflict, title: "This checkout session cannot be confirmed"),
        _ => throw new InvalidOperationException("Unknown checkout confirmation failure.")
    };
}
