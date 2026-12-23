using System.Collections.Concurrent;
using Amazon;
using Amazon.Runtime;
using Amazon.SQS;
using Amazon.SQS.Model;
using src.Services.Email;

namespace Tests;

/// <summary>Accepts everything, except what Reject or Fail say otherwise about.</summary>
public class FakeSqs() : AmazonSQSClient(new AnonymousAWSCredentials(), RegionEndpoint.EUWest1)
{
    public ConcurrentQueue<EmailMessage> Queued { get; } = [];
    public ConcurrentQueue<SendMessageBatchRequest> Requests { get; } = [];
    public Func<EmailMessage, bool> Reject { get; set; } = _ => false;
    public Func<Exception?> Fail { get; set; } = () => null;
    public TimeSpan Delay { get; set; }

    public override async Task<SendMessageBatchResponse> SendMessageBatchAsync(
        SendMessageBatchRequest request,
        CancellationToken cancellationToken = default
    )
    {
        Requests.Enqueue(request);
        await Task.Delay(Delay, cancellationToken);
        if (Fail() is { } exception) throw exception;

        var response = new SendMessageBatchResponse { Successful = [], Failed = [] };
        foreach (var entry in request.Entries)
        {
            var message = EmailMessageJson.Parse(entry.MessageBody);
            if (Reject(message))
            {
                response.Failed.Add(new BatchResultErrorEntry { Id = entry.Id, Code = "InternalError" });
                continue;
            }
            Queued.Enqueue(message);
            response.Successful.Add(new SendMessageBatchResultEntry { Id = entry.Id });
        }
        return response;
    }
}
