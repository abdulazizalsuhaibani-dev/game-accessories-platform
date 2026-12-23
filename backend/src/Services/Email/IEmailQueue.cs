namespace src.Services.Email
{
    /// <summary>
    /// Where outbound mail waits to be sent. In-process by default (EmailQueue), or an
    /// SQS queue when Sqs:EmailQueueUrl is configured (SqsEmailQueue).
    /// </summary>
    public interface IEmailQueue
    {
        /// <summary>
        /// Queues the messages and returns the ones that could not be queued. Never
        /// throws for a queue that is full or unreachable: mail must not fail the
        /// request that caused it.
        /// </summary>
        Task<IReadOnlyCollection<EmailMessage>> EnqueueAsync(IReadOnlyCollection<EmailMessage> messages);
    }
}
