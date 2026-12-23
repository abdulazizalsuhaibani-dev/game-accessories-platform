using Amazon.Lambda.Core;
using Amazon.SimpleSystemsManagement;
using Amazon.SimpleSystemsManagement.Model;
using Npgsql;
using src.Services.Email;

namespace SalesCalculation;

/// <summary>
/// Runs on a schedule: queues a mail to every confirmed subscriber about each sale that
/// has become active. The input event is not used.
/// </summary>
public class Function
{
    // kept back from the function's timeout, to record what was sent
    private static readonly TimeSpan TimeToFinish = TimeSpan.FromSeconds(4);

    private readonly Settings _settings;
    private readonly IAmazonSimpleSystemsManagement _parameters;
    private readonly SqsEmailPublisher _publisher;

    // read once per execution environment, so a new password needs a cold start
    private string? _password;

    public Function()
        : this(
            Settings.FromEnvironment(),
            new AmazonSimpleSystemsManagementClient(
                new AmazonSimpleSystemsManagementConfig { Timeout = TimeSpan.FromSeconds(3), MaxErrorRetry = 1 }
            )
        )
    { }

    public Function(Settings settings, IAmazonSimpleSystemsManagement parameters)
    {
        _settings = settings;
        _parameters = parameters;
        _publisher = new SqsEmailPublisher(
            SqsEmailPublisher.CreateClient(settings.EmailQueueUrl, TimeSpan.FromSeconds(3), maxRetries: 2),
            settings.EmailQueueUrl
        );
    }

    public async Task HandleAsync(ILambdaContext context)
    {
        using var deadline = new CancellationTokenSource();
        var available = context.RemainingTime - TimeToFinish;
        deadline.CancelAfter(available > TimeSpan.Zero ? available : TimeSpan.Zero);

        _password ??= await ReadPasswordAsync(deadline.Token);

        var connectionString = new NpgsqlConnectionStringBuilder(_settings.ConnectionString)
        {
            Password = _password
        };

        var announcer = new SaleAnnouncer(
            connectionString.ConnectionString,
            _publisher,
            _settings.StorefrontBaseUrl,
            context.Logger
        );
        await announcer.RunAsync(deadline.Token);
    }

    private async Task<string> ReadPasswordAsync(CancellationToken cancellationToken)
    {
        var response = await _parameters.GetParameterAsync(
            new GetParameterRequest { Name = _settings.PasswordParameter, WithDecryption = true },
            cancellationToken
        );
        return response.Parameter.Value;
    }
}
