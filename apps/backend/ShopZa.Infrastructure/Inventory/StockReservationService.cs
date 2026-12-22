using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using ShopZa.Application.Inventory;
using ShopZa.Contracts.Inventory;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Infrastructure.Inventory;

public sealed class StockReservationService(
    ShopZaDbContext db,
    TimeProvider timeProvider,
    StockReservationPolicy policy) : IStockReservationService
{
    public async Task<StockReservationResult> ReserveAsync(
        Guid checkoutSessionId,
        Guid customerId,
        IReadOnlyCollection<StockReservationRequestLine> lines,
        CancellationToken cancellationToken)
    {
        var normalizedLines = Normalize(lines);
        if (checkoutSessionId == Guid.Empty || customerId == Guid.Empty || normalizedLines is null)
            return new StockReservationResult(StockReservationFailure.InvalidRequest);

        await using var transaction = await BeginAtomicOperationAsync(cancellationToken);
        var session = await LockCheckoutSessionAsync(checkoutSessionId, cancellationToken);
        if (session?.CustomerId != customerId)
            return new StockReservationResult(StockReservationFailure.CheckoutNotFound);

        var now = timeProvider.GetUtcNow();
        var existing = await db.StockReservations.AsNoTracking()
            .Where(reservation => reservation.CheckoutSessionId == checkoutSessionId)
            .ToListAsync(cancellationToken);
        if (existing.Count > 0)
        {
            var matches = existing.Count == normalizedLines.Length &&
                existing.All(reservation =>
                    normalizedLines.Any(line => line.InventoryItemId == reservation.InventoryItemId &&
                        line.Quantity == reservation.Quantity));
            if (matches && existing.All(reservation => reservation.Status == "Active"))
            {
                if (existing.All(reservation => reservation.ExpiresAt > now))
                {
                    await transaction.CommitAsync(cancellationToken);
                    return new StockReservationResult(null, existing.Count, AlreadyApplied: true);
                }
                return new StockReservationResult(StockReservationFailure.ReservationExpired);
            }
            return new StockReservationResult(StockReservationFailure.ReservationConflict);
        }

        if (session.Status != "Quoted")
            return new StockReservationResult(StockReservationFailure.CheckoutNotQuoted);
        if (session.QuoteExpiresAt <= now)
            return new StockReservationResult(StockReservationFailure.CheckoutExpired);
        if (policy.Lifetime <= TimeSpan.Zero)
            throw new InvalidOperationException("The stock reservation lifetime must be positive.");

        var expiresAt = now.Add(policy.Lifetime);
        var reservationsToAdd = new List<StockReservation>(normalizedLines.Length);
        var movementsToAdd = new List<StockMovement>(normalizedLines.Length);
        foreach (var line in normalizedLines)
        {
            var updated = await db.InventoryItems
                .Where(item => item.Id == line.InventoryItemId &&
                    item.PhysicalQuantity - item.ReservedQuantity >= line.Quantity)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(item => item.ReservedQuantity,
                        item => item.ReservedQuantity + line.Quantity)
                    .SetProperty(item => item.UpdatedAt, now), cancellationToken);
            if (updated != 1)
                return new StockReservationResult(StockReservationFailure.InsufficientStock);

            reservationsToAdd.Add(new StockReservation
            {
                Id = Guid.CreateVersion7(),
                InventoryItemId = line.InventoryItemId,
                CheckoutSessionId = checkoutSessionId,
                Quantity = line.Quantity,
                Status = "Active",
                ExpiresAt = expiresAt,
                CreatedAt = now
            });
            movementsToAdd.Add(CreateMovement(
                line.InventoryItemId, "Reservation", -line.Quantity,
                $"CheckoutSession:{checkoutSessionId:N}", session.CustomerId.Value, now));
        }

        db.StockReservations.AddRange(reservationsToAdd);
        db.StockMovements.AddRange(movementsToAdd);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new StockReservationResult(null, normalizedLines.Length);
    }

    public Task<StockReservationResult> ReleaseAsync(
        Guid checkoutSessionId, CancellationToken cancellationToken) =>
        TransitionAsync(checkoutSessionId, "Released", null, expiredOnly: false, cancellationToken);

    public Task<StockReservationResult> ConvertAsync(
        Guid checkoutSessionId, Guid orderId, CancellationToken cancellationToken) =>
        orderId == Guid.Empty
            ? Task.FromResult(new StockReservationResult(StockReservationFailure.InvalidRequest))
            : TransitionAsync(checkoutSessionId, "Converted", orderId, expiredOnly: false, cancellationToken);

    public async Task<int> ReleaseExpiredAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var sessionIds = await db.StockReservations.AsNoTracking()
            .Where(reservation => reservation.Status == "Active" && reservation.ExpiresAt <= now)
            .Select(reservation => reservation.CheckoutSessionId)
            .Distinct()
            .OrderBy(id => id)
            .ToArrayAsync(cancellationToken);

        var released = 0;
        foreach (var sessionId in sessionIds)
        {
            var result = await TransitionAsync(
                sessionId, "Expired", null, expiredOnly: true, cancellationToken);
            if (result.Failure is not null)
                throw new InvalidOperationException(
                    $"Expired stock reservations for checkout {sessionId} could not be released: {result.Failure}.");
            released += result.ReservationCount;
        }
        return released;
    }

    private async Task<StockReservationResult> TransitionAsync(
        Guid checkoutSessionId,
        string targetStatus,
        Guid? orderId,
        bool expiredOnly,
        CancellationToken cancellationToken)
    {
        if (checkoutSessionId == Guid.Empty)
            return new StockReservationResult(StockReservationFailure.InvalidRequest);

        await using var transaction = await BeginAtomicOperationAsync(cancellationToken);
        var session = await LockCheckoutSessionAsync(checkoutSessionId, cancellationToken);
        if (session is null)
            return new StockReservationResult(StockReservationFailure.CheckoutNotFound);
        if (session.CustomerId is not { } customerId)
            throw new InvalidOperationException("A stock reservation must belong to a signed-in customer.");

        var lockedReservations = await db.StockReservations.FromSqlInterpolated($"""
            SELECT * FROM inventory."StockReservations"
            WHERE "CheckoutSessionId" = {checkoutSessionId}
            ORDER BY "InventoryItemId"
            FOR UPDATE
            """).AsNoTracking().ToListAsync(cancellationToken);
        var reservations = new List<StockReservation>(lockedReservations.Count);
        foreach (var lockedReservation in lockedReservations)
        {
            var trackedReservation = db.StockReservations.Local
                .SingleOrDefault(reservation => reservation.Id == lockedReservation.Id);
            if (trackedReservation is null)
            {
                reservations.Add(lockedReservation);
                continue;
            }
            await db.Entry(trackedReservation).ReloadAsync(cancellationToken);
            reservations.Add(trackedReservation);
        }
        var now = timeProvider.GetUtcNow();
        var activeReservations = reservations
            .Where(reservation => reservation.Status == "Active" &&
                (!expiredOnly || reservation.ExpiresAt <= now))
            .ToArray();
        if (targetStatus == "Converted" && reservations.Any(reservation => reservation.Status != "Active"))
        {
            var alreadyConverted = reservations.Count > 0 &&
                reservations.All(reservation =>
                    reservation.Status == "Converted" && reservation.OrderId == orderId);
            return alreadyConverted
                ? new StockReservationResult(null, AlreadyApplied: true)
                : new StockReservationResult(StockReservationFailure.ReservationConflict);
        }
        if (targetStatus == "Converted" && activeReservations.Any(reservation => reservation.ExpiresAt <= now))
            return new StockReservationResult(StockReservationFailure.ReservationExpired);
        if (targetStatus == "Converted" && activeReservations.Length == 0)
            return new StockReservationResult(StockReservationFailure.ReservationConflict);

        foreach (var reservation in activeReservations)
        {
            var inventoryQuery = db.InventoryItems
                .Where(item => item.Id == reservation.InventoryItemId &&
                    item.ReservedQuantity >= reservation.Quantity);
            var updated = targetStatus == "Converted"
                ? await inventoryQuery.Where(item => item.PhysicalQuantity >= reservation.Quantity)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(item => item.PhysicalQuantity,
                            item => item.PhysicalQuantity - reservation.Quantity)
                        .SetProperty(item => item.ReservedQuantity,
                            item => item.ReservedQuantity - reservation.Quantity)
                        .SetProperty(item => item.UpdatedAt, now), cancellationToken)
                : await inventoryQuery.ExecuteUpdateAsync(setters => setters
                    .SetProperty(item => item.ReservedQuantity,
                        item => item.ReservedQuantity - reservation.Quantity)
                    .SetProperty(item => item.UpdatedAt, now), cancellationToken);
            if (updated != 1)
                return new StockReservationResult(StockReservationFailure.ReservationConflict);
        }

        foreach (var reservation in activeReservations)
        {
            if (db.Entry(reservation).State == EntityState.Detached)
                db.StockReservations.Attach(reservation);
            reservation.Status = targetStatus;
            reservation.OrderId = orderId;
            var movement = targetStatus switch
            {
                "Converted" => CreateMovement(
                    reservation.InventoryItemId, "Sale", -reservation.Quantity,
                    $"Order:{orderId}", customerId, now),
                "Released" => CreateMovement(
                    reservation.InventoryItemId, "ReservationReleased", reservation.Quantity,
                    $"CheckoutSession:{checkoutSessionId:N}", customerId, now),
                "Expired" => CreateMovement(
                    reservation.InventoryItemId, "ReservationExpired", reservation.Quantity,
                    $"CheckoutSession:{checkoutSessionId:N}", customerId, now),
                _ => throw new InvalidOperationException("Unknown stock reservation transition.")
            };
            db.StockMovements.Add(movement);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new StockReservationResult(null, activeReservations.Length);
    }

    private async Task<ReservationTransaction> BeginAtomicOperationAsync(CancellationToken cancellationToken)
    {
        var current = db.Database.CurrentTransaction;
        if (current is null)
            return new ReservationTransaction(
                await db.Database.BeginTransactionAsync(cancellationToken), ownsTransaction: true, null);

        var savepoint = $"stock_reservation_{Guid.NewGuid():N}";
        await current.CreateSavepointAsync(savepoint, cancellationToken);
        return new ReservationTransaction(current, ownsTransaction: false, savepoint);
    }

    private async Task<CheckoutSession?> LockCheckoutSessionAsync(
        Guid checkoutSessionId, CancellationToken cancellationToken)
    {
        var sessions = await db.CheckoutSessions.FromSqlInterpolated($"""
            SELECT * FROM shopping."CheckoutSessions"
            WHERE "Id" = {checkoutSessionId}
            FOR UPDATE
            """).AsNoTracking().ToListAsync(cancellationToken);
        return sessions.SingleOrDefault();
    }

    private static StockReservationRequestLine[]? Normalize(
        IReadOnlyCollection<StockReservationRequestLine> lines)
    {
        if (lines is null || lines.Count == 0 ||
            lines.Any(line => line.InventoryItemId == Guid.Empty || line.Quantity <= 0))
            return null;

        try
        {
            return lines.GroupBy(line => line.InventoryItemId)
                .Select(group => new StockReservationRequestLine(
                    group.Key, group.Aggregate(0, (total, line) => checked(total + line.Quantity))))
                .OrderBy(line => line.InventoryItemId)
                .ToArray();
        }
        catch (OverflowException)
        {
            return null;
        }
    }

    private static StockMovement CreateMovement(
        Guid inventoryItemId, string movementType, int quantity, string reference,
        Guid createdBy, DateTimeOffset createdAt) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            InventoryItemId = inventoryItemId,
            MovementType = movementType,
            Quantity = quantity,
            Reference = reference,
            CreatedBy = createdBy,
            CreatedAt = createdAt
        };

    private sealed class ReservationTransaction(
        IDbContextTransaction transaction,
        bool ownsTransaction,
        string? savepoint) : IAsyncDisposable
    {
        private bool _completed;

        public async Task CommitAsync(CancellationToken cancellationToken)
        {
            if (ownsTransaction)
                await transaction.CommitAsync(cancellationToken);
            else
                await transaction.ReleaseSavepointAsync(savepoint!, cancellationToken);
            _completed = true;
        }

        public async ValueTask DisposeAsync()
        {
            if (!_completed)
            {
                if (ownsTransaction)
                    await transaction.RollbackAsync(CancellationToken.None);
                else
                    await transaction.RollbackToSavepointAsync(savepoint!, CancellationToken.None);
            }
            if (ownsTransaction)
                await transaction.DisposeAsync();
        }
    }
}
