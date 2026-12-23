using Npgsql;

namespace SalesCalculation;

public record Settings(
    string ConnectionString,
    string PasswordParameter,
    string EmailQueueUrl,
    string StorefrontBaseUrl
)
{
    public static Settings FromEnvironment() => new(
        ReadConnectionString(Required("DB_CONNECTION_STRING")),
        Required("DB_PASSWORD_PARAMETER"),
        Required("EMAIL_QUEUE_URL"),
        Required("STOREFRONT_BASE_URL")
    );

    public static string ReadConnectionString(string value)
    {
        var builder = new NpgsqlConnectionStringBuilder(value);

        if (!string.IsNullOrEmpty(builder.Password))
        {
            throw new InvalidOperationException(
                "DB_CONNECTION_STRING must not contain a password; name its parameter in DB_PASSWORD_PARAMETER"
            );
        }

        // Always encrypted, whatever the setting says. Require does not check the
        // server's certificate, which would need the RDS CA bundle in the package;
        // VerifyFull with "Root Certificate" set is kept when the setting asks for it.
        if (builder.SslMode < SslMode.Require) builder.SslMode = SslMode.Require;

        // One connection per run, ten minutes apart. A pooled one would be frozen with
        // the function and dead by the next run.
        builder.Pooling = false;
        builder.Timeout = 5;
        builder.CommandTimeout = 3;

        return builder.ConnectionString;
    }

    private static string Required(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"The environment variable {name} is not set")
            : value;
    }
}
