namespace src.Database
{
    /// <summary>
    /// One-off database work requested on the command line: --migrate, --seed, or both.
    ///
    /// The process does the work and exits instead of serving traffic, which is what
    /// lets a deploy run it as its own container task and gate on the exit code.
    /// </summary>
    public sealed class MaintenanceCommand
    {
        private const string MigrateFlag = "--migrate";
        private const string SeedFlag = "--seed";

        public bool Migrate { get; }
        public bool Seed { get; }
        public bool IsRequested => Migrate || Seed;

        // What is left for WebApplication.CreateBuilder. The flags have to come out
        // first: its command-line configuration provider reads "--key value" pairs, so
        // a bare "--seed" would swallow whichever argument follows it as its value.
        public string[] HostArgs { get; }

        public MaintenanceCommand(string[] args)
        {
            Migrate = args.Any(arg => IsFlag(arg, MigrateFlag));
            Seed = args.Any(arg => IsFlag(arg, SeedFlag));
            HostArgs = args.Where(arg => !IsFlag(arg, MigrateFlag) && !IsFlag(arg, SeedFlag)).ToArray();
        }

        private static bool IsFlag(string arg, string flag) =>
            arg.Equals(flag, StringComparison.OrdinalIgnoreCase);

        /// <summary>Returns the process exit code: 0 on success, 1 on any failure.</summary>
        public async Task<int> RunAsync(IServiceProvider services)
        {
            var logger = services.GetRequiredService<ILogger<MaintenanceCommand>>();
            var step = "startup";

            try
            {
                // always in this order: the seed needs the tables
                if (Migrate)
                {
                    step = "migrate";
                    logger.LogInformation("Migrate: starting");
                    DatabaseMigrator.ApplyPendingMigrations(services);
                    logger.LogInformation("Migrate: schema is up to date");
                }

                if (Seed)
                {
                    step = "seed";
                    logger.LogInformation("Seed: starting");
                    using var scope = services.CreateScope();
                    var seeder = ActivatorUtilities.CreateInstance<DatabaseSeeder>(scope.ServiceProvider);
                    await seeder.SeedAsync();
                    logger.LogInformation("Seed: finished");
                }

                return 0;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Database command failed during {Step}", step);
                return 1;
            }
        }
    }
}
