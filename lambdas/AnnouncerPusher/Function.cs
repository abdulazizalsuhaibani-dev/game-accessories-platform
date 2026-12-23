using System.Text.Json;
using Amazon.Lambda.Core;
using Amazon.Lambda.Serialization.SystemTextJson;
using Amazon.Lambda.SQSEvents;
using Amazon.Runtime;
using Amazon.SimpleEmailV2;
using Amazon.SimpleEmailV2.Model;
using src.Services.Email;

[assembly: LambdaSerializer(typeof(DefaultLambdaJsonSerializer))]

namespace AnnouncerPusher;

/// <summary>
/// Sends each queued message through SES.
///
/// The ids of the messages that failed are returned, so SQS retries those alone and
/// moves them to the dead-letter queue once they run out of attempts. A malformed
/// message takes the same route: it will never succeed, but it can be looked at there.
///
/// Logs carry the SQS message id and never the message: its links hold the subscriber's
/// tokens, and SES error texts can quote the address.
/// </summary>
public class Function
{
    // kept back from the function's timeout, so that the result still gets returned.
    // Without one, SQS would redeliver the whole batch, sent messages included.
    private static readonly TimeSpan TimeToFinish = TimeSpan.FromSeconds(2);

    private readonly IAmazonSimpleEmailServiceV2 _ses;
    private readonly string _from;

    public Function()
        : this(
            new AmazonSimpleEmailServiceV2Client(
                new AmazonSimpleEmailServiceV2Config { Timeout = TimeSpan.FromSeconds(4), MaxErrorRetry = 2 }
            ),
            Environment.GetEnvironmentVariable("SES_FROM_ADDRESS")
        )
    { }

    public Function(IAmazonSimpleEmailServiceV2 ses, string? from)
    {
        if (string.IsNullOrWhiteSpace(from))
            throw new InvalidOperationException("The environment variable SES_FROM_ADDRESS is not set");

        _ses = ses;
        _from = from;
    }

    public async Task<SQSBatchResponse> HandleAsync(SQSEvent batch, ILambdaContext context)
    {
        using var deadline = new CancellationTokenSource();
        var available = context.RemainingTime - TimeToFinish;
        deadline.CancelAfter(available > TimeSpan.Zero ? available : TimeSpan.Zero);

        var failures = new List<SQSBatchResponse.BatchItemFailure>();

        // one after the other: a new SES account may send only one message a second
        foreach (var record in batch.Records)
        {
            try
            {
                deadline.Token.ThrowIfCancellationRequested();
                await SendAsync(EmailMessageJson.Parse(record.Body), deadline.Token);
                context.Logger.LogInformation("Sent message {MessageId}", record.MessageId);
            }
            catch (Exception exception)
            {
                failures.Add(new SQSBatchResponse.BatchItemFailure { ItemIdentifier = record.MessageId });
                context.Logger.LogError(
                    "Could not send message {MessageId}: {Reason}",
                    record.MessageId,
                    Describe(exception)
                );
            }
        }

        return new SQSBatchResponse(failures);
    }

    private async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        await _ses.SendEmailAsync(
            new SendEmailRequest
            {
                FromEmailAddress = _from,
                Destination = new Destination { ToAddresses = [message.To] },
                Content = new EmailContent
                {
                    Simple = new Message
                    {
                        Subject = Utf8(message.Subject),
                        Body = new Body { Html = Utf8(message.HtmlBody), Text = Utf8(message.TextBody) }
                    }
                }
            },
            cancellationToken
        );
    }

    private static Content Utf8(string text) => new() { Charset = "UTF-8", Data = text };

    private static string Describe(Exception exception) => exception switch
    {
        JsonException => "it is not a valid email message",
        OperationCanceledException => "ran out of time",
        AmazonServiceException { ErrorCode: { Length: > 0 } code } => $"SES answered {code}",
        _ => exception.GetType().Name
    };
}
