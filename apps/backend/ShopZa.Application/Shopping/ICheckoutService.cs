using ShopZa.Contracts.Shopping;

namespace ShopZa.Application.Shopping;

public sealed record CheckoutQuoteResult(CheckoutQuoteResponse? Quote, CheckoutQuoteFailure? Failure);
public sealed record CheckoutVatPolicy(decimal StandardRatePercent);

public enum CheckoutQuoteFailure
{
    InvalidRequest,
    CartEmpty,
    CartUnavailable,
    QuoteNotFound,
    QuoteExpired
}

public sealed record CheckoutConfirmationResult(
    CheckoutConfirmResponse? Confirmation,
    CheckoutConfirmationFailure? Failure);

public enum CheckoutConfirmationFailure
{
    InvalidRequest,
    QuoteNotFound,
    QuoteExpired,
    CartChanged,
    CartUnavailable,
    DeliveryQuoteExpired,
    InsufficientStock,
    ReservationConflict,
    IdempotencyConflict,
    CheckoutNotQuoted
}

public interface ICheckoutService
{
    Task<CheckoutQuoteResult> CreateQuoteAsync(
        Guid? customerId, string? guestCartToken, CheckoutQuoteRequest request,
        CancellationToken cancellationToken);

    Task<CheckoutQuoteResult> GetQuoteAsync(
        Guid? customerId, string? guestCartToken, Guid quoteId, CancellationToken cancellationToken);

    Task<CheckoutConfirmationResult> ConfirmAsync(
        Guid customerId, Guid checkoutSessionId, string? idempotencyKey,
        CancellationToken cancellationToken);
}

public sealed record DeliveryQuoteProviderResult(
    string ProviderCode, decimal? Amount, string? ProviderQuoteReference, string? UnavailableReason);

public interface IDeliveryQuoteProvider
{
    Task<DeliveryQuoteProviderResult> GetQuoteAsync(
        Guid storeId, string city, string province, CancellationToken cancellationToken);
}
