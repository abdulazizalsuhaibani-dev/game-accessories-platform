using System.Text.Json;

namespace src.Services.Email
{
    // This file is compiled into the Lambdas as well (see lambdas/README.md): the record
    // is the body of an SQS message, so the API and both functions must agree on it.
    public record EmailMessage(string To, string Subject, string HtmlBody, string TextBody);

    public static class EmailMessageJson
    {
        // The default encoder escapes everything outside ASCII. That keeps the text to
        // characters SQS accepts, and makes its length its size in bytes.
        public static string Serialize(EmailMessage message) => JsonSerializer.Serialize(message);

        /// <summary>Throws JsonException when the text is not a complete message.</summary>
        public static EmailMessage Parse(string? json)
        {
            var message = JsonSerializer.Deserialize<EmailMessage>(json ?? string.Empty);

            // the serializer leaves a missing property null, whatever the record declares
            if (
                message is null
                || string.IsNullOrWhiteSpace(message.To)
                || string.IsNullOrWhiteSpace(message.Subject)
                || string.IsNullOrWhiteSpace(message.HtmlBody)
                || string.IsNullOrWhiteSpace(message.TextBody)
            )
            {
                throw new JsonException("The email message is missing a field");
            }

            return message;
        }
    }
}
