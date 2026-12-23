using Microsoft.EntityFrameworkCore;

namespace src.Database
{
    // The one place migrations are applied, shared by normal startup and --migrate so
    // the two cannot drift apart.
    public static class DatabaseMigrator
    {
        public static void ApplyPendingMigrations(IServiceProvider services)
        {
            using var scope = services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
            var pending = context.Database.GetPendingMigrations().ToList();
            if (pending.Count > 0)
            {
                Console.WriteLine($"Applying {pending.Count} pending migration(s): {string.Join(", ", pending)}");
                context.Database.Migrate();
            }
            Console.WriteLine("Database connection successful");
        }
    }
}
