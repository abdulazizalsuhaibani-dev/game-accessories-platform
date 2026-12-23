using Amazon.Lambda.Core;
using Npgsql;
using src.Services.Email;
using src.Utils;

namespace SalesCalculation;

/// <summary>
/// The AWS counterpart of the API's SaleAnnouncerBackgroundService.
///
/// Each sale is one transaction: take the lock, queue the mails, stamp SaleAnnouncedAt,
/// commit. So the order is send, then stamp:
///
/// - Nothing was queued: the sale stays unstamped, and the next run tries again.
/// - Some were queued: the sale is stamped, and the rest are logged and lost. Trying
///   again would mail everyone else a second time, every ten minutes for as long as one
///   message keeps failing.
/// - The function dies, or the commit fails, after queueing: the next run mails that
///   sale again. This is the one way to get a duplicate.
///
/// Stamping first would turn that last case, and every SQS outage, into a sale that
/// nobody ever hears about.
/// </summary>
public class SaleAnnouncer
{
    // any fixed number, as long as nothing else on this database locks the same one
    private const long LockKey = 7_301_946_250_114;

    private readonly string _connectionString;
    private readonly SqsEmailPublisher _publisher;
    private readonly string _storefrontBaseUrl;
    private readonly ILambdaLogger _logger;

    public SaleAnnouncer(
        string connectionString,
        SqsEmailPublisher publisher,
        string storefrontBaseUrl,
        ILambdaLogger logger
    )
    {
        _connectionString = connectionString;
        _publisher = publisher;
        _storefrontBaseUrl = storefrontBaseUrl;
        _logger = logger;
    }

    /// <summary>
    /// Announces sales until none are left or the token is cancelled. Throws when a sale
    /// could not be queued at all, so that the run counts as failed and is retried.
    /// </summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        // if this function is killed without closing its connection, the server drops the
        // transaction, and the lock with it
        await ExecuteAsync(connection, "SET idle_in_transaction_session_timeout = '30s'", cancellationToken);

        var announced = 0;
        var failed = new HashSet<Guid>();

        while (!cancellationToken.IsCancellationRequested)
        {
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

            if (!await TryLockAsync(connection, cancellationToken))
            {
                _logger.LogInformation("Another run is announcing sales, leaving it to that one");
                break;
            }

            var nowUtc = DateTime.UtcNow;
            var sale = (await GetUnannouncedAsync(connection, cancellationToken)).FirstOrDefault(product =>
                !failed.Contains(product.Id)
                && PricingUtils.IsOnSale(product.DiscountPercentage, product.StartsAt, product.EndsAt, nowUtc)
            );
            if (sale is null) break;

            var subscribers = await GetSubscribersAsync(connection, cancellationToken);
            var messages = subscribers
                .Select(subscriber => SaleAnnouncement.Render(
                    subscriber.Email,
                    subscriber.Locale,
                    subscriber.UnsubscribeToken,
                    sale.Id,
                    sale.Name,
                    sale.DiscountPercentage,
                    _storefrontBaseUrl
                ))
                .ToList();

            var result = await _publisher.PublishAsync(messages, cancellationToken);
            var queued = messages.Count - result.NotQueued.Count;

            if (result.NotQueued.Count > 0)
            {
                _logger.LogError(
                    "Product {ProductId}: SQS did not take {FailedCount} of {Count} email(s): {Error}",
                    sale.Id,
                    result.NotQueued.Count,
                    messages.Count,
                    result.Error ?? "unknown"
                );
            }

            if (messages.Count > 0 && queued == 0)
            {
                failed.Add(sale.Id);
                continue;
            }

            // Not cancelled by the deadline: the mails are out, and this is what stops
            // the next run from sending them again. A sale with no subscribers is stamped
            // too, as someone who subscribes tomorrow should not be mailed about it.
            await StampAsync(connection, sale.Id, nowUtc);
            await transaction.CommitAsync(CancellationToken.None);

            announced++;
            _logger.LogInformation("Product {ProductId}: queued {Count} sale email(s)", sale.Id, queued);
        }

        _logger.LogInformation("Announced {SaleCount} sale(s)", announced);

        if (failed.Count > 0)
        {
            throw new InvalidOperationException(
                $"{failed.Count} sale(s) could not be queued and are left for the next run"
            );
        }
    }

    // One run at a time, by an advisory lock rather than by locking the product rows:
    // those would be held while SQS is called, and an order updates the same rows.
    // Released when the transaction ends, however it ends.
    private static async Task<bool> TryLockAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("SELECT pg_try_advisory_xact_lock($1)", connection);
        command.Parameters.Add(new NpgsqlParameter { Value = LockKey });
        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    private record Sale(Guid Id, string? Name, decimal DiscountPercentage, DateTime? StartsAt, DateTime? EndsAt);

    // only narrows the rows down; PricingUtils decides which of them are on sale now
    private static async Task<List<Sale>> GetUnannouncedAsync(
        NpgsqlConnection connection,
        CancellationToken cancellationToken
    )
    {
        await using var command = new NpgsqlCommand(
            """
            SELECT "ProductId", "ProductName", "DiscountPercentage", "SaleStartsAt", "SaleEndsAt"
            FROM "Product"
            WHERE "DiscountPercentage" > 0 AND "SaleAnnouncedAt" IS NULL
            ORDER BY "ProductId"
            """,
            connection
        );
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var sales = new List<Sale>();
        while (await reader.ReadAsync(cancellationToken))
        {
            sales.Add(new Sale(
                reader.GetGuid(0),
                reader.IsDBNull(1) ? null : reader.GetString(1),
                reader.GetDecimal(2),
                reader.IsDBNull(3) ? null : reader.GetDateTime(3),
                reader.IsDBNull(4) ? null : reader.GetDateTime(4)
            ));
        }
        return sales;
    }

    private record Subscriber(string Email, string Locale, Guid UnsubscribeToken);

    private static async Task<List<Subscriber>> GetSubscribersAsync(
        NpgsqlConnection connection,
        CancellationToken cancellationToken
    )
    {
        await using var command = new NpgsqlCommand(
            """
            SELECT "Email", "Locale", "UnsubscribeToken"
            FROM "Subscription"
            WHERE "Type" = 'Sales' AND "ConfirmedAt" IS NOT NULL
            """,
            connection
        );
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var subscribers = new List<Subscriber>();
        while (await reader.ReadAsync(cancellationToken))
            subscribers.Add(new Subscriber(reader.GetString(0), reader.GetString(1), reader.GetGuid(2)));
        return subscribers;
    }

    private static async Task StampAsync(NpgsqlConnection connection, Guid productId, DateTime nowUtc)
    {
        // An admin who ends the sale while its mails are going out has cleared the stamp,
        // so that the product's next sale is announced. Leave it cleared.
        await using var command = new NpgsqlCommand(
            """
            UPDATE "Product" SET "SaleAnnouncedAt" = $1
            WHERE "ProductId" = $2 AND "DiscountPercentage" > 0
            """,
            connection
        );
        command.Parameters.Add(new NpgsqlParameter { Value = nowUtc });
        command.Parameters.Add(new NpgsqlParameter { Value = productId });
        await command.ExecuteNonQueryAsync(CancellationToken.None);
    }

    private static async Task ExecuteAsync(
        NpgsqlConnection connection,
        string sql,
        CancellationToken cancellationToken
    )
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
