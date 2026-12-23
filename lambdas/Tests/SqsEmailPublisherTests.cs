using Amazon.SQS;
using src.Services.Email;
using Xunit;

namespace Tests;

public class SqsEmailPublisherTests
{
    private static List<EmailMessage> Messages(int count, int bodyLength = 10) =>
        [.. Enumerable.Range(0, count).Select(i =>
            new EmailMessage($"{i}@example.com", "s", new string('x', bodyLength), "t"))];

    private static Task<SqsPublishResult> Publish(FakeSqs sqs, List<EmailMessage> messages, CancellationToken token) =>
        new SqsEmailPublisher(sqs, "https://sqs.eu-west-1.amazonaws.com/000000000000/q").PublishAsync(messages, token);

    [Fact]
    public async Task Sends_ten_at_a_time()
    {
        var sqs = new FakeSqs();
        var messages = Messages(25);

        var result = await Publish(sqs, messages, TestContext.Current.CancellationToken);

        Assert.Empty(result.NotQueued);
        Assert.Equal([5, 10, 10], sqs.Requests.Select(request => request.Entries.Count).Order());
        Assert.Equal(messages.ToHashSet(), sqs.Queued.ToHashSet());
        Assert.Equal(25, sqs.Queued.Count);
    }

    [Fact]
    public async Task Keeps_a_batch_under_the_size_limit()
    {
        var sqs = new FakeSqs();

        await Publish(sqs, Messages(10, bodyLength: 60_000), TestContext.Current.CancellationToken);

        Assert.Equal(10, sqs.Queued.Count);
        Assert.All(sqs.Requests, request =>
            Assert.True(request.Entries.Sum(entry => entry.MessageBody.Length) <= 256 * 1024));
    }

    [Fact]
    public async Task Retries_only_the_entries_that_failed()
    {
        var sqs = new FakeSqs();
        var rejections = 0;
        sqs.Reject = message => message.To == "3@example.com" && Interlocked.Increment(ref rejections) == 1;

        var result = await Publish(sqs, Messages(10), TestContext.Current.CancellationToken);

        Assert.Empty(result.NotQueued);
        Assert.Equal([10, 1], sqs.Requests.Select(request => request.Entries.Count));
        Assert.Equal(10, sqs.Queued.Count);
    }

    [Fact]
    public async Task Reports_what_was_never_accepted()
    {
        var sqs = new FakeSqs { Reject = message => message.To == "3@example.com" };

        var result = await Publish(sqs, Messages(10), TestContext.Current.CancellationToken);

        Assert.Equal("3@example.com", Assert.Single(result.NotQueued).To);
        Assert.Equal("InternalError", result.Error);
    }

    [Fact]
    public async Task Reports_instead_of_throwing_when_the_call_fails_or_hangs()
    {
        var down = new FakeSqs { Fail = () => new AmazonSQSException("down") };
        Assert.Equal(12, (await Publish(down, Messages(12), TestContext.Current.CancellationToken)).NotQueued.Count);

        var hanging = new FakeSqs { Delay = TimeSpan.FromMinutes(1) };
        using var timeout = new CancellationTokenSource(200);
        Assert.Equal(12, (await Publish(hanging, Messages(12), timeout.Token)).NotQueued.Count);
    }
}
