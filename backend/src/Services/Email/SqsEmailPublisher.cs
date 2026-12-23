using System.Collections.Concurrent;
using Amazon;
using Amazon.Runtime;
using Amazon.SQS;
using Amazon.SQS.Model;

namespace src.Services.Email
{
    /// <param name="NotQueued">The messages SQS did not confirm.</param>
    /// <param name="Error">One of the reasons, for the log. Never message content.</param>
    public record SqsPublishResult(IReadOnlyCollection<EmailMessage> NotQueued, string? Error);

    /// <summary>
    /// Writes messages to SQS in batches. Compiled into the sales Lambda as well as the
    /// API, so it depends on nothing but the SDK.
    /// </summary>
    public class SqsEmailPublisher
    {
        private const int MaxBatchEntries = 10;

        // SQS counts the whole batch against one limit. That is 1 MiB today and was
        // 256 KiB; staying under the old one costs nothing, as a mail is about 2 KB.
        private const int MaxBatchBytes = 256 * 1024;

        private const int ConcurrentBatches = 4;
        private const int Attempts = 2;

        private readonly IAmazonSQS _sqs;
        private readonly string _queueUrl;

        public SqsEmailPublisher(IAmazonSQS sqs, string queueUrl)
        {
            _sqs = sqs;
            _queueUrl = queueUrl;
        }

        /// <summary>
        /// A client for the queue's own region, using the default credential chain. Any
        /// other host is taken as an SQS-compatible endpoint, for running locally.
        /// </summary>
        public static IAmazonSQS CreateClient(string queueUrl, TimeSpan timeout, int maxRetries)
        {
            if (
                !Uri.TryCreate(queueUrl, UriKind.Absolute, out var url)
                || (url.Scheme != Uri.UriSchemeHttps && url.Scheme != Uri.UriSchemeHttp)
            )
            {
                throw new ArgumentException("The email queue setting must be the full URL of an SQS queue");
            }

            var config = new AmazonSQSConfig { Timeout = timeout, MaxErrorRetry = maxRetries };

            var host = url.Host.Split('.');
            if (host.Length >= 4 && host[0] == "sqs" && host[2] == "amazonaws")
            {
                config.RegionEndpoint = RegionEndpoint.GetBySystemName(host[1]);
            }
            else
            {
                config.ServiceURL = url.GetLeftPart(UriPartial.Authority);
                config.AuthenticationRegion = "us-east-1";
            }

            return new AmazonSQSClient(config);
        }

        /// <summary>
        /// Sends everything it can until the token is cancelled, and reports the rest.
        /// A message whose call timed out counts as not queued although SQS may have
        /// taken it.
        /// </summary>
        public async Task<SqsPublishResult> PublishAsync(
            IReadOnlyCollection<EmailMessage> messages,
            CancellationToken cancellationToken
        )
        {
            var notQueued = new ConcurrentBag<EmailMessage>();
            string? error = null;

            // the token is not given to the loop: a cancelled batch still has to be reported
            await Parallel.ForEachAsync(
                SplitIntoBatches(messages),
                new ParallelOptions { MaxDegreeOfParallelism = ConcurrentBatches },
                async (batch, _) =>
                {
                    var (failed, reason) = await SendBatchAsync(batch, cancellationToken);
                    foreach (var message in failed) notQueued.Add(message);
                    if (reason is not null) error = reason;
                }
            );

            return new SqsPublishResult(notQueued, error);
        }

        private async Task<(IEnumerable<EmailMessage> Failed, string? Reason)> SendBatchAsync(
            List<Entry> batch,
            CancellationToken cancellationToken
        )
        {
            var pending = batch;
            string? reason = null;

            for (var attempt = 1; attempt <= Attempts && pending.Count > 0; attempt++)
            {
                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (attempt > 1) await Task.Delay(200, cancellationToken);

                    var request = new SendMessageBatchRequest
                    {
                        QueueUrl = _queueUrl,
                        Entries = pending
                            .Select((entry, index) => new SendMessageBatchRequestEntry(index.ToString(), entry.Body))
                            .ToList()
                    };

                    // WaitAsync because looking up credentials does not always observe the token
                    var response = await _sqs
                        .SendMessageBatchAsync(request, cancellationToken)
                        .WaitAsync(cancellationToken);

                    // a 200 can still carry failed entries, so only what SQS lists as
                    // successful counts
                    var sent = (response.Successful ?? []).Select(entry => entry.Id).ToHashSet();
                    pending = pending.Where((_, index) => !sent.Contains(index.ToString())).ToList();
                    reason = response.Failed?.FirstOrDefault()?.Code;
                }
                catch (OperationCanceledException)
                {
                    return (pending.Select(entry => entry.Message), reason ?? "Ran out of time");
                }
                catch (Exception exception)
                {
                    // the SDK has already retried what is worth retrying
                    return (pending.Select(entry => entry.Message), Describe(exception));
                }
            }

            return (pending.Select(entry => entry.Message), pending.Count > 0 ? reason ?? "Not confirmed" : null);
        }

        private static string Describe(Exception exception) =>
            exception is AmazonServiceException { ErrorCode: { Length: > 0 } code }
                ? $"{code}: {exception.Message}"
                : $"{exception.GetType().Name}: {exception.Message}";

        private record Entry(EmailMessage Message, string Body);

        private static IEnumerable<List<Entry>> SplitIntoBatches(IEnumerable<EmailMessage> messages)
        {
            var batch = new List<Entry>();
            var bytes = 0;

            foreach (var message in messages)
            {
                var body = EmailMessageJson.Serialize(message);

                // a message over the limit on its own still goes out, alone, and SQS decides
                if (batch.Count > 0 && (batch.Count == MaxBatchEntries || bytes + body.Length > MaxBatchBytes))
                {
                    yield return batch;
                    batch = new List<Entry>();
                    bytes = 0;
                }

                batch.Add(new Entry(message, body));
                bytes += body.Length;
            }

            if (batch.Count > 0) yield return batch;
        }
    }
}
