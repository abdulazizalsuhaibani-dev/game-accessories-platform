extern alias pusher;

using Amazon;
using Amazon.Lambda.SQSEvents;
using Amazon.Lambda.TestUtilities;
using Amazon.Runtime;
using Amazon.SimpleEmailV2;
using Amazon.SimpleEmailV2.Model;
using src.Services.Email;
using Xunit;

namespace Tests;

public class AnnouncerPusherTests
{
    private const string Secret = "token=0f8fad5b";

    private class FakeSes() : AmazonSimpleEmailServiceV2Client(new AnonymousAWSCredentials(), RegionEndpoint.EUWest1)
    {
        public List<SendEmailRequest> Sent { get; } = [];
        public TimeSpan Delay { get; init; }

        public override async Task<SendEmailResponse> SendEmailAsync(
            SendEmailRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await Task.Delay(Delay, cancellationToken);
            var to = request.Destination.ToAddresses.Single();
            if (to.StartsWith("rejected"))
                throw new MessageRejectedException($"Email address is not verified: {to}") { ErrorCode = "MessageRejected" };
            Sent.Add(request);
            return new SendEmailResponse { MessageId = "ses-id" };
        }
    }

    private static SQSEvent.SQSMessage Record(string id, string body) => new() { MessageId = id, Body = body };

    private static string Mail(string to) =>
        EmailMessageJson.Serialize(new EmailMessage(to, "تخفيض 20%", $"<a href='{Secret}'>", Secret));

    [Fact]
    public async Task Reports_only_the_messages_that_failed()
    {
        var ses = new FakeSes();
        var logger = new TestLambdaLogger();
        var batch = new SQSEvent
        {
            Records =
            [
                Record("good-1", Mail("one@example.com")),
                Record("not-json", "{ nope " + Secret),
                Record("empty", ""),
                Record("null", "null"),
                Record("incomplete", """{"To":"x@example.com","Subject":"s"}"""),
                Record("rejected", Mail("rejected@example.com")),
                Record("good-2", Mail("two@example.com"))
            ]
        };

        var response = await new pusher::AnnouncerPusher.Function(ses, "shop@example.com").HandleAsync(
            batch,
            new TestLambdaContext { Logger = logger, RemainingTime = TimeSpan.FromSeconds(15) }
        );

        Assert.Equal(
            ["not-json", "empty", "null", "incomplete", "rejected"],
            response.BatchItemFailures.Select(failure => failure.ItemIdentifier)
        );
        Assert.Equal(
            ["one@example.com", "two@example.com"],
            ses.Sent.Select(request => request.Destination.ToAddresses.Single())
        );
        Assert.All(ses.Sent, request =>
        {
            Assert.Equal("shop@example.com", request.FromEmailAddress);
            Assert.Equal("تخفيض 20%", request.Content.Simple.Subject.Data);
            Assert.Equal(Secret, request.Content.Simple.Body.Text.Data);
        });

        var log = logger.Buffer.ToString();
        Assert.DoesNotContain(Secret, log);
        Assert.DoesNotContain("@example.com", log);
    }

    [Fact]
    public async Task Hands_back_what_it_has_no_time_for()
    {
        var ses = new FakeSes { Delay = TimeSpan.FromMilliseconds(400) };
        var batch = new SQSEvent
        {
            Records = [.. Enumerable.Range(0, 5).Select(i => Record($"m{i}", Mail($"{i}@example.com")))]
        };

        // a second to work with, after the two that are kept back
        var response = await new pusher::AnnouncerPusher.Function(ses, "shop@example.com").HandleAsync(
            batch,
            new TestLambdaContext { RemainingTime = TimeSpan.FromSeconds(3) }
        );

        Assert.InRange(ses.Sent.Count, 1, 4);
        Assert.Equal(5 - ses.Sent.Count, response.BatchItemFailures.Count);
        Assert.Equal("m4", response.BatchItemFailures[^1].ItemIdentifier);
    }
}
