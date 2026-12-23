using Microsoft.Extensions.Logging;

namespace src.Services.Email
{
    /// <summary>
    /// Hands mail to SQS, where a Lambda sends it. Used when Sqs:EmailQueueUrl is set.
    ///
    /// This runs on the request path, so the time is capped: an unreachable queue costs
    /// the caller a few seconds and a log line, never an error.
    /// </summary>
    public class SqsEmailQueue : IEmailQueue
    {
        public static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan TotalTimeout = TimeSpan.FromSeconds(4);

        private readonly SqsEmailPublisher _publisher;
        private readonly ILogger<SqsEmailQueue> _logger;

        public SqsEmailQueue(SqsEmailPublisher publisher, ILogger<SqsEmailQueue> logger)
        {
            _publisher = publisher;
            _logger = logger;
        }

        public async Task<IReadOnlyCollection<EmailMessage>> EnqueueAsync(IReadOnlyCollection<EmailMessage> messages)
        {
            using var timeout = new CancellationTokenSource(TotalTimeout);
            var result = await _publisher.PublishAsync(messages, timeout.Token);

            // counts and the SQS error only: the messages carry confirm and unsubscribe links
            if (result.NotQueued.Count > 0)
            {
                _logger.LogError(
                    "SQS did not take {FailedCount} of {Count} email(s): {Error}",
                    result.NotQueued.Count,
                    messages.Count,
                    result.Error
                );
            }

            return result.NotQueued;
        }
    }
}
