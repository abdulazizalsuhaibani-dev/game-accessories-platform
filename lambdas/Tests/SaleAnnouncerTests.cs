using Amazon.Lambda.TestUtilities;
using Amazon.SQS;
using Npgsql;
using SalesCalculation;
using src.Services.Email;
using Xunit;

namespace Tests;

/// <summary>
/// Against a real PostgreSQL holding the API's schema and seed; see lambdas/README.md.
/// Skipped when LAMBDA_TEST_DB is not set.
/// </summary>
public class SaleAnnouncerTests : IAsyncLifetime
{
    private static readonly string? ConnectionString = Environment.GetEnvironmentVariable("LAMBDA_TEST_DB");
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private readonly FakeSqs _sqs = new();
    private readonly TestLambdaLogger _logger = new();
    private NpgsqlDataSource _database = null!;

    public async ValueTask InitializeAsync()
    {
        Assert.SkipWhen(string.IsNullOrEmpty(ConnectionString), "LAMBDA_TEST_DB is not set");

        // these tests delete rows, so they refuse to run against a real database
        var name = new NpgsqlConnectionStringBuilder(ConnectionString).Database;
        Assert.StartsWith("lambda_test", name);

        _database = NpgsqlDataSource.Create(ConnectionString!);
        await Sql("""DELETE FROM "Subscription" """);
        await Sql("""
            UPDATE "Product" SET "DiscountPercentage" = 0, "SaleStartsAt" = NULL,
                "SaleEndsAt" = NULL, "SaleAnnouncedAt" = NULL
            """);
    }

    public async ValueTask DisposeAsync()
    {
        if (_database is not null) await _database.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    private async Task<int> Sql(string sql)
    {
        await using var command = _database.CreateCommand(sql);
        return await command.ExecuteNonQueryAsync(Token);
    }

    private async Task<long> UnstampedSales()
    {
        await using var command = _database.CreateCommand(
            """SELECT count(*) FROM "Product" WHERE "DiscountPercentage" > 0 AND "SaleAnnouncedAt" IS NULL"""
        );
        return (long)(await command.ExecuteScalarAsync(Token))!;
    }

    // puts the nth seeded product on sale
    private Task PutOnSale(int n, string startsAt = "NULL", string endsAt = "NULL", string percent = "20") => Sql($"""
        UPDATE "Product" SET "DiscountPercentage" = {percent}, "SaleStartsAt" = {startsAt}, "SaleEndsAt" = {endsAt}
        WHERE "ProductId" = (SELECT "ProductId" FROM "Product" ORDER BY "ProductName" OFFSET {n} LIMIT 1)
        """);

    private Task Subscribe(string email, string type = "Sales", bool confirmed = true, string locale = "en") => Sql($"""
        INSERT INTO "Subscription"
            ("Id", "Email", "Type", "ProductId", "Locale", "ConfirmedAt", "ConfirmToken", "UnsubscribeToken", "CreatedAt")
        VALUES (gen_random_uuid(), '{email}', '{type}',
            {(type == "Sales" ? "NULL" : "(SELECT \"ProductId\" FROM \"Product\" LIMIT 1)")}, '{locale}',
            {(confirmed ? "now()" : "NULL")}, gen_random_uuid(), gen_random_uuid(), now())
        """);

    private Task Run(FakeSqs? sqs = null, CancellationToken? deadline = null) => new SaleAnnouncer(
        ConnectionString!,
        new SqsEmailPublisher(sqs ?? _sqs, "https://sqs.eu-west-1.amazonaws.com/000000000000/q"),
        "https://shop.example.com/",
        _logger
    ).RunAsync(deadline ?? Token);

    [Fact]
    public async Task Announces_active_sales_once_to_confirmed_subscribers()
    {
        await PutOnSale(0, percent: "24.6");
        await PutOnSale(1, startsAt: "now() - interval '1 day'", endsAt: "now() + interval '1 day'");
        await PutOnSale(2, startsAt: "now() + interval '1 day'");
        await PutOnSale(3, endsAt: "now() - interval '1 hour'");
        await Subscribe("en@example.com");
        await Subscribe("ar@example.com", locale: "ar");
        await Subscribe("unconfirmed@example.com", confirmed: false);
        await Subscribe("restock@example.com", type: "Restock");

        await Run();

        Assert.Equal(4, _sqs.Queued.Count);
        Assert.Equal(4, _sqs.Queued.Distinct().Count());
        Assert.Equal(2, _sqs.Queued.Count(message => message.To == "en@example.com"));
        Assert.Equal(2, _sqs.Queued.Count(message => message.To == "ar@example.com"));
        Assert.Contains(_sqs.Queued, message => message.Subject.StartsWith("25% off "));
        Assert.Contains(_sqs.Queued, message => message.Subject.StartsWith("تخفيض 25% على "));
        Assert.All(_sqs.Queued, message =>
        {
            Assert.Contains("https://shop.example.com/products/", message.TextBody);
            Assert.Contains("https://shop.example.com/subscriptions/unsubscribe?token=", message.HtmlBody);
        });
        Assert.Equal(2, await UnstampedSales());

        await Run();

        Assert.Equal(4, _sqs.Queued.Count);
        Assert.DoesNotContain("token=", _logger.Buffer.ToString());
        Assert.DoesNotContain("@example.com", _logger.Buffer.ToString());
    }

    [Fact]
    public async Task Stamps_a_sale_nobody_is_subscribed_to()
    {
        await PutOnSale(0);
        await Run();
        await Subscribe("late@example.com");
        await Run();

        Assert.Empty(_sqs.Queued);
        Assert.Equal(0, await UnstampedSales());
    }

    [Fact]
    public async Task Overlapping_runs_send_no_duplicates()
    {
        for (var i = 0; i < 6; i++) await PutOnSale(i);
        for (var i = 0; i < 12; i++) await Subscribe($"{i}@example.com");
        _sqs.Delay = TimeSpan.FromMilliseconds(50);

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Run()));

        Assert.Equal(72, _sqs.Queued.Count);
        Assert.Equal(72, _sqs.Queued.Distinct().Count());
        Assert.Equal(0, await UnstampedSales());
        Assert.Contains("Another run", _logger.Buffer.ToString());
    }

    [Fact]
    public async Task Leaves_the_sale_for_the_next_run_when_nothing_was_queued()
    {
        await PutOnSale(0);
        await PutOnSale(1);
        await Subscribe("a@example.com");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Run(new FakeSqs { Fail = () => new AmazonSQSException("down") }));
        Assert.Equal(2, await UnstampedSales());

        await Run();
        Assert.Equal(2, _sqs.Queued.Count);
        Assert.Equal(0, await UnstampedSales());
    }

    [Fact]
    public async Task Does_not_mail_the_others_again_when_one_message_fails()
    {
        await PutOnSale(0);
        await Subscribe("a@example.com");
        await Subscribe("b@example.com");
        _sqs.Reject = message => message.To == "b@example.com";

        await Run();
        await Run();

        Assert.Equal("a@example.com", Assert.Single(_sqs.Queued).To);
        Assert.Equal(0, await UnstampedSales());
        Assert.Contains("SQS did not take", _logger.Buffer.ToString());
    }

    [Fact]
    public async Task Stamps_what_was_sent_when_time_runs_out()
    {
        await PutOnSale(0);
        for (var i = 0; i < 100; i++) await Subscribe($"{i}@example.com");
        _sqs.Delay = TimeSpan.FromMilliseconds(400);
        using var deadline = new CancellationTokenSource(1000);

        await Run(deadline: deadline.Token);

        Assert.InRange(_sqs.Queued.Count, 10, 90);
        Assert.Equal(0, await UnstampedSales());
    }

    [Fact]
    public async Task Leaves_the_stamp_cleared_when_the_sale_ends_meanwhile()
    {
        await PutOnSale(0);
        await Subscribe("a@example.com");
        // also shows that the product row is not locked while SQS is being called
        _sqs.Reject = _ =>
        {
            Sql("""UPDATE "Product" SET "DiscountPercentage" = 0, "SaleAnnouncedAt" = NULL""").Wait();
            return false;
        };
        await Run();

        _sqs.Reject = _ => false;
        await PutOnSale(0, percent: "30");
        await Run();

        Assert.Equal(2, _sqs.Queued.Count);
        Assert.Contains(_sqs.Queued, message => message.Subject.StartsWith("30% off "));
    }

    [Fact]
    public void Connection_string_is_always_encrypted_and_never_holds_a_password()
    {
        var read = new NpgsqlConnectionStringBuilder(Settings.ReadConnectionString("Host=h;SSL Mode=Disable"));
        Assert.Equal(SslMode.Require, read.SslMode);
        Assert.Throws<InvalidOperationException>(() => Settings.ReadConnectionString("Host=h;Password=x"));
    }
}
