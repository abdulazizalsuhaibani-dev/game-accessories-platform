using Microsoft.EntityFrameworkCore;
using src.Entity;
using src.Repository;
using src.Services.Subscriptions;
using src.Utils;
using static src.Entity.User;

namespace src.Database
{
    /// <summary>
    /// Fills an empty database with a demo catalogue and, when configured, one admin.
    ///
    /// It only ever inserts. The catalogue is all or nothing: if a single category,
    /// subcategory or product already exists it is left alone entirely. That makes a
    /// repeat run a no-op, keeps a product an admin deleted from coming back on the next
    /// deploy, and means pointing this at a real store cannot mix fictional products in.
    /// </summary>
    public class DatabaseSeeder
    {
        // Arbitrary, but must stay the same: it is what two overlapping runs contend on.
        private const long SeedLockKey = 5125_0001;

        private readonly DatabaseContext _database;
        private readonly IConfiguration _config;
        private readonly StorefrontOptions _storefront;
        private readonly ILogger<DatabaseSeeder> _logger;

        public DatabaseSeeder(
            DatabaseContext database,
            IConfiguration config,
            StorefrontOptions storefront,
            ILogger<DatabaseSeeder> logger
        )
        {
            _database = database;
            _config = config;
            _storefront = storefront;
            _logger = logger;
        }

        public async Task SeedAsync()
        {
            // One transaction, so a failure leaves nothing half-seeded. The lock is held
            // until commit: a second run started at the same moment waits here, then finds
            // the rows already in place instead of inserting its own copy.
            await using var transaction = await _database.Database.BeginTransactionAsync();
            await _database.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({SeedLockKey})");

            await SeedCatalogueAsync();
            await SeedAdminAsync();

            await _database.SaveChangesAsync();
            await transaction.CommitAsync();
        }

        private async Task SeedCatalogueAsync()
        {
            if (await _database.Category.AnyAsync()
                || await _database.SubCategory.AnyAsync()
                || await _database.Product.AnyAsync())
            {
                _logger.LogInformation("Seed: the catalogue already has data, leaving it untouched");
                return;
            }

            var reviewerIds = await GetOrAddReviewersAsync();
            var nowUtc = DateTime.UtcNow;
            var productCount = 0;
            var reviewCount = 0;

            foreach (var seedCategory in SeedCatalogue.Categories)
            {
                var category = new Category { Id = Guid.NewGuid(), CategoryName = $"Gaming {seedCategory.Name}" };
                _database.Category.Add(category);

                // subcategories are a category's products grouped by brand
                foreach (var brandProducts in seedCategory.Products.GroupBy(product => product.Brand))
                {
                    var subCategory = new SubCategory
                    {
                        SubCategoryId = Guid.NewGuid(),
                        CategoryId = category.Id,
                        Name = $"{brandProducts.Key} {seedCategory.Name}"
                    };
                    _database.SubCategory.Add(subCategory);

                    foreach (var seed in brandProducts)
                    {
                        var product = new Product
                        {
                            ProductId = Guid.NewGuid(),
                            SubCategoryId = subCategory.SubCategoryId,
                            SubCategoryName = subCategory.Name,
                            ProductName = $"{seed.Brand} {seed.Name}",
                            Brand = seed.Brand,
                            NameAr = $"{seed.Brand} {seed.NameAr}",
                            Description = seed.Description,
                            DescriptionAr = seed.DescriptionAr,
                            ProductColor = seed.Color,
                            ProductImage = $"{_storefront.BaseUrl.TrimEnd('/')}{seedCategory.Image}",
                            ProductPrice = seed.Price,
                            SKU = seed.Stock,
                            DiscountPercentage = seed.Discount,
                            // already announced, so seeding never mails anybody
                            SaleAnnouncedAt = seed.Discount > 0 ? nowUtc : null,
                            AddedDate = nowUtc.AddDays(-productCount),
                            // the same average ReviewRepository recomputes, so the first
                            // real review moves the rating instead of replacing it
                            AverageRating = seed.Reviews.Length == 0
                                ? null
                                : (decimal)seed.Reviews.Average(review => review.Rating)
                        };
                        _database.Product.Add(product);
                        productCount++;

                        for (var i = 0; i < seed.Reviews.Length; i++)
                        {
                            _database.Review.Add(new Review
                            {
                                ReviewId = Guid.NewGuid(),
                                ProductId = product.ProductId,
                                UserId = reviewerIds[(productCount + i) % reviewerIds.Count],
                                Rating = seed.Reviews[i].Rating,
                                Comment = seed.Reviews[i].Comment
                            });
                            reviewCount++;
                        }
                    }
                }
            }

            _logger.LogInformation(
                "Seed: adding {CategoryCount} categories, {ProductCount} products and {ReviewCount} reviews",
                SeedCatalogue.Categories.Length,
                productCount,
                reviewCount
            );
        }

        // Review authors. They carry no password or salt, and sign-in refuses a row
        // without either, so these accounts cannot be used by anyone.
        private async Task<List<Guid>> GetOrAddReviewersAsync()
        {
            var ids = new List<Guid>();
            foreach (var (firstName, lastName) in SeedCatalogue.Reviewers)
            {
                var email = $"{firstName}.{lastName}@example.com".ToLowerInvariant();
                var user = await _database.User.FirstOrDefaultAsync(existing => existing.Email == email);
                if (user == null)
                {
                    user = new User
                    {
                        UserId = Guid.NewGuid(),
                        FirstName = firstName,
                        LastName = lastName,
                        Email = email,
                        BirthDate = new DateOnly(2000, 1, 1),
                        Role = UserRole.Customer,
                        CartId = Guid.NewGuid()
                    };
                    _database.User.Add(user);
                }
                ids.Add(user.UserId);
            }
            return ids;
        }

        private async Task SeedAdminAsync()
        {
            var email = _config["Seed:AdminEmail"];
            var password = _config["Seed:AdminPassword"];
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                _logger.LogWarning("Seed: Seed:AdminEmail or Seed:AdminPassword is not set, skipping the admin user");
                return;
            }

            // sign-in looks the address up normalised, so it has to be stored that way
            email = UserRepository.NormalizeEmail(email);
            var existing = await _database.User.FirstOrDefaultAsync(user => user.Email == email);
            if (existing != null)
            {
                if (existing.Role == UserRole.Admin)
                    _logger.LogInformation("Seed: the admin user already exists, leaving it untouched");
                else
                    _logger.LogWarning("Seed: Seed:AdminEmail belongs to an existing user who is not an admin, leaving it untouched");
                return;
            }

            PasswordUtils.HashPassword(password, out string hashedPassword, out byte[] salt);
            _database.User.Add(new User
            {
                UserId = Guid.NewGuid(),
                FirstName = "Store",
                LastName = "Admin",
                Email = email,
                BirthDate = new DateOnly(2000, 1, 1),
                Role = UserRole.Admin,
                Password = hashedPassword,
                Salt = salt,
                CartId = Guid.NewGuid()
            });
            _logger.LogInformation("Seed: adding the admin user");
        }
    }
}
