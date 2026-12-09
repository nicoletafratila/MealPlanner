using Common.Data.DataContext;
using Common.Pagination;
using MealPlanner.Api.Repositories;
using MealPlanner.Data.Entities;
using MealPlanner.Data.TableConfigurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RecipeBook.Data.Entities;
using RecipeBook.Data.TableConfigurations;

namespace MealPlanner.Api.Tests.Repositories
{
    [TestFixture]
    public class ShopRepositoryTests
    {
        private ServiceProvider _provider = null!;

        [SetUp]
        public void SetUp()
        {
            var services = new ServiceCollection();

            services.AddSingleton(new TableConfigurationAssemblies([
                typeof(RecipeTableConfiguration).Assembly,
                typeof(MealPlanTableConfiguration).Assembly
            ]));

            services.AddDbContext<MealPlannerDbContext>(options =>
                options.UseInMemoryDatabase("ShopRepositoryTests_" + TestContext.CurrentContext.Test.ID));

            services.AddScoped<ShopRepository>();

            _provider = services.BuildServiceProvider();
        }

        [TearDown]
        public void TearDown()
        {
            _provider.Dispose();
        }

        private ShopRepository CreateRepository(out MealPlannerDbContext context)
        {
            context = _provider.GetRequiredService<MealPlannerDbContext>();
            return new ShopRepository(context);
        }

        // Deterministic mapping so a given int seed always maps to the same Guid,
        // preserving the linkage between Shop.Id and ShopDisplaySequence.ShopId.
        private static Guid ShopGuid(int seed) => new(seed, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

        // Maps the int seed used throughout these tests to a deterministic ProductCategory Guid, so
        // call sites can keep passing simple seeds while the entity uses a uniqueidentifier key.
        private static Guid ProductCategoryGuid(int seed) => new(seed, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

        private static Shop CreateShopGraph(
            Guid id,
            string name,
            params (int categoryId, int value)[] displaySeq)
        {
            var display = new List<ShopDisplaySequence>();
            foreach (var (categoryId, value) in displaySeq)
            {
                var category = new ProductCategory
                {
                    Id = ProductCategoryGuid(categoryId),
                    Name = $"Cat{categoryId}"
                };

                display.Add(new ShopDisplaySequence
                {
                    ProductCategoryId = ProductCategoryGuid(categoryId),
                    ProductCategory = category,
                    Value = value
                });
            }

            return new Shop
            {
                Id = id,
                Name = name,
                DisplaySequence = display
            };
        }

        // ---------- GetAllByUserAsync ----------
        [Test]
        public async Task GetAllByUserAsync_ReturnsOnlyShopsForThatUser()
        {
            // Arrange
            var repo = CreateRepository(out var ctx);

            ctx.Shops.AddRange(
                new Shop { Id = ShopGuid(1), Name = "Shop1", UserId = "user1" },
                new Shop { Id = ShopGuid(2), Name = "Shop2", UserId = "user1" },
                new Shop { Id = ShopGuid(3), Name = "Shop3", UserId = "user2" });
            await ctx.SaveChangesAsync();

            // Act
            var result = await repo.GetAllByUserAsync("user1", CancellationToken.None);

            // Assert
            Assert.That(result, Has.Count.EqualTo(2));
            Assert.That(result.Select(s => s.Name), Is.EquivalentTo(["Shop1", "Shop2"]));
        }

        [Test]
        public async Task GetAllByUserAsync_NoMatches_ReturnsEmptyList()
        {
            // Arrange
            var repo = CreateRepository(out var ctx);

            ctx.Shops.Add(new Shop { Id = ShopGuid(1), Name = "Shop1", UserId = "user2" });
            await ctx.SaveChangesAsync();

            // Act
            var result = await repo.GetAllByUserAsync("user1", CancellationToken.None);

            // Assert
            Assert.That(result, Is.Empty);
        }

        // ---------- GetByIdIncludeDisplaySequenceAsync ----------
        [Test]
        public async Task GetByIdIncludeDisplaySequenceAsync_ReturnsShop_WithDisplaySequenceAndCategories()
        {
            // Arrange
            var repo = CreateRepository(out var ctx);

            var shop = CreateShopGraph(
                id: ShopGuid(1),
                name: "TestShop",
                (1, 10),
                (2, 5));

            ctx.Shops.Add(shop);
            // Ensure related ProductCategory entries are tracked
            ctx.ProductCategories.AddRange(
                shop.DisplaySequence!.Select(ds => ds.ProductCategory!));
            await ctx.SaveChangesAsync();

            // Act
            var found = await repo.GetByIdIncludeDisplaySequenceAsync(ShopGuid(1), CancellationToken.None);

            // Assert
            Assert.That(found, Is.Not.Null);
            Assert.That(found!.Name, Is.EqualTo("TestShop"));
            Assert.That(found.DisplaySequence, Is.Not.Null);
            Assert.That(found.DisplaySequence!, Has.Count.EqualTo(2));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(found.DisplaySequence![0].ProductCategory, Is.Not.Null);
                Assert.That(found.DisplaySequence![1].ProductCategory, Is.Not.Null);
            }
        }

        [Test]
        public async Task GetByIdIncludeDisplaySequenceAsync_UnknownId_ReturnsNull()
        {
            // Arrange
            var repo = CreateRepository(out var ctx);

            var shop = CreateShopGraph(ShopGuid(1), "Existing");
            ctx.Shops.Add(shop);
            await ctx.SaveChangesAsync();

            // Act
            var found = await repo.GetByIdIncludeDisplaySequenceAsync(ShopGuid(999), CancellationToken.None);

            // Assert
            Assert.That(found, Is.Null);
        }

        [Test]
        public async Task GetByIdIncludeDisplaySequenceAsync_NullId_Throws()
        {
            // Arrange
            var repo = CreateRepository(out _);

            // Act / Assert
            await Assert.ThrowsAsync<ArgumentNullException>(async () =>
                await repo.GetByIdIncludeDisplaySequenceAsync(null, CancellationToken.None));
        }

        // ---------- GetAllByUserIncludeDisplaySequenceAsync ----------
        [Test]
        public async Task GetAllByUserIncludeDisplaySequenceAsync_ReturnsOnlyShopsForThatUser_WithDisplaySequenceAndCategories()
        {
            // Arrange
            var repo = CreateRepository(out var ctx);

            var shop1 = CreateShopGraph(ShopGuid(1), "Shop1", (1, 10));
            shop1.UserId = "user1";
            var shop2 = CreateShopGraph(ShopGuid(2), "Shop2", (2, 5));
            shop2.UserId = "user2";

            ctx.Shops.AddRange(shop1, shop2);
            ctx.ProductCategories.AddRange(
                shop1.DisplaySequence!.Select(ds => ds.ProductCategory!)
                    .Concat(shop2.DisplaySequence!.Select(ds => ds.ProductCategory!)));
            await ctx.SaveChangesAsync();

            // Act
            var result = await repo.GetAllByUserIncludeDisplaySequenceAsync("user1", null, CancellationToken.None);

            // Assert
            Assert.That(result, Has.Count.EqualTo(1));
            Assert.That(result[0].Name, Is.EqualTo("Shop1"));
            Assert.That(result[0].DisplaySequence, Has.Count.EqualTo(1));
            Assert.That(result[0].DisplaySequence![0].ProductCategory, Is.Not.Null);
        }

        [Test]
        public async Task GetAllByUserIncludeDisplaySequenceAsync_WithFilters_AppliesThem()
        {
            // Arrange
            var repo = CreateRepository(out var ctx);

            ctx.Shops.AddRange(
                new Shop { Id = ShopGuid(1), Name = "Kaufland", UserId = "user1" },
                new Shop { Id = ShopGuid(2), Name = "Lidl", UserId = "user1" });
            await ctx.SaveChangesAsync();

            var filters = new List<FilterItem> { new("Name", "Kaufland", FilterOperator.Equals) };

            // Act
            var result = await repo.GetAllByUserIncludeDisplaySequenceAsync("user1", filters, CancellationToken.None);

            // Assert
            Assert.That(result, Has.Count.EqualTo(1));
            Assert.That(result[0].Name, Is.EqualTo("Kaufland"));
        }

        [Test]
        public async Task GetAllByUserIncludeDisplaySequenceAsync_NoMatches_ReturnsEmptyList()
        {
            // Arrange
            var repo = CreateRepository(out var ctx);

            ctx.Shops.Add(new Shop { Id = ShopGuid(1), Name = "Shop1", UserId = "user2" });
            await ctx.SaveChangesAsync();

            // Act
            var result = await repo.GetAllByUserIncludeDisplaySequenceAsync("user1", null, CancellationToken.None);

            // Assert
            Assert.That(result, Is.Empty);
        }

        // ---------- SearchByUserAsync ----------
        [Test]
        public async Task SearchByUserAsync_NoMatches_ReturnsEmptyPagedResult()
        {
            // Arrange
            var repo = CreateRepository(out var ctx);
            ctx.Shops.Add(new Shop { Id = ShopGuid(1), Name = "Shop1", UserId = "user2" });
            await ctx.SaveChangesAsync();

            // Act
            var result = await repo.SearchByUserAsync("user1", null, null, 1, 10, CancellationToken.None);

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Items, Is.Empty);
                Assert.That(result.TotalCount, Is.EqualTo(0));
            }
        }

        [Test]
        public async Task SearchByUserAsync_SingleMatch_ReturnsThatShop()
        {
            // Arrange
            var repo = CreateRepository(out var ctx);
            ctx.Shops.AddRange(
                new Shop { Id = ShopGuid(1), Name = "Shop1", UserId = "user1" },
                new Shop { Id = ShopGuid(2), Name = "Shop2", UserId = "user2" });
            await ctx.SaveChangesAsync();

            // Act
            var result = await repo.SearchByUserAsync("user1", null, null, 1, 10, CancellationToken.None);

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Items, Has.Count.EqualTo(1));
                Assert.That(result.TotalCount, Is.EqualTo(1));
            }
            Assert.That(result.Items.Single().Name, Is.EqualTo("Shop1"));
        }

        [Test]
        public async Task SearchByUserAsync_MultipleMatches_ReturnsAllShopsForThatUser()
        {
            // Arrange
            var repo = CreateRepository(out var ctx);
            ctx.Shops.AddRange(
                new Shop { Id = ShopGuid(1), Name = "Shop1", UserId = "user1" },
                new Shop { Id = ShopGuid(2), Name = "Shop2", UserId = "user1" },
                new Shop { Id = ShopGuid(3), Name = "Shop3", UserId = "user1" });
            await ctx.SaveChangesAsync();

            // Act
            var result = await repo.SearchByUserAsync("user1", null, null, 1, 10, CancellationToken.None);

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Items, Has.Count.EqualTo(3));
                Assert.That(result.TotalCount, Is.EqualTo(3));
            }
            Assert.That(result.Items.Select(s => s.Name), Is.EquivalentTo(["Shop1", "Shop2", "Shop3"]));
        }

        [Test]
        public async Task SearchByUserAsync_OtherUsersShopsExist_AreNeverReturned()
        {
            // Arrange
            var repo = CreateRepository(out var ctx);
            ctx.Shops.AddRange(
                new Shop { Id = ShopGuid(1), Name = "Shop1", UserId = "user1" },
                new Shop { Id = ShopGuid(2), Name = "OtherUsersShop", UserId = "user2" });
            await ctx.SaveChangesAsync();

            // Act
            var result = await repo.SearchByUserAsync("user1", null, null, 1, 10, CancellationToken.None);

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Items, Has.Count.EqualTo(1));
                Assert.That(result.Items.Select(s => s.UserId), Is.All.EqualTo("user1"));
                Assert.That(result.Items.Any(s => s.Name == "OtherUsersShop"), Is.False);
            }
        }

        // ---------- UpdateAsync ----------
        [Test]
        public async Task UpdateAsync_AddsNewDisplaySequence()
        {
            // Arrange
            var repo = CreateRepository(out var ctx);
            ctx.ProductCategories.AddRange(
                new ProductCategory { Id = ProductCategoryGuid(1), Name = "Cat1" },
                new ProductCategory { Id = ProductCategoryGuid(2), Name = "Cat2" });
            ctx.Shops.Add(new Shop { Id = ShopGuid(1), Name = "Shop1" });
            ctx.ShopDisplaySequences.Add(new ShopDisplaySequence { ShopId = ShopGuid(1), ProductCategoryId = ProductCategoryGuid(1), Value = 10 });
            await ctx.SaveChangesAsync();

            var entity = await repo.GetByIdIncludeDisplaySequenceAsync(ShopGuid(1), CancellationToken.None);
            entity!.DisplaySequence =
            [
                new ShopDisplaySequence { ShopId = ShopGuid(1), ProductCategoryId = ProductCategoryGuid(1), Value = 10 },
                new ShopDisplaySequence { ShopId = ShopGuid(1), ProductCategoryId = ProductCategoryGuid(2), Value = 20 }
            ];

            // Act
            await repo.UpdateAsync(entity, CancellationToken.None);

            // Assert
            var rows = ctx.ShopDisplaySequences.Where(s => s.ShopId == ShopGuid(1)).ToList();
            Assert.That(rows, Has.Count.EqualTo(2));
            Assert.That(rows.Select(s => s.ProductCategoryId), Is.EquivalentTo(new[] { ProductCategoryGuid(1), ProductCategoryGuid(2) }));
        }

        [Test]
        public async Task UpdateAsync_RemovesDeletedDisplaySequence()
        {
            // Arrange
            var repo = CreateRepository(out var ctx);
            ctx.ProductCategories.AddRange(
                new ProductCategory { Id = ProductCategoryGuid(1), Name = "Cat1" },
                new ProductCategory { Id = ProductCategoryGuid(2), Name = "Cat2" });
            ctx.Shops.Add(new Shop { Id = ShopGuid(1), Name = "Shop1" });
            ctx.ShopDisplaySequences.AddRange(
                new ShopDisplaySequence { ShopId = ShopGuid(1), ProductCategoryId = ProductCategoryGuid(1), Value = 10 },
                new ShopDisplaySequence { ShopId = ShopGuid(1), ProductCategoryId = ProductCategoryGuid(2), Value = 20 });
            await ctx.SaveChangesAsync();

            var entity = await repo.GetByIdIncludeDisplaySequenceAsync(ShopGuid(1), CancellationToken.None);
            entity!.DisplaySequence = [new ShopDisplaySequence { ShopId = ShopGuid(1), ProductCategoryId = ProductCategoryGuid(1), Value = 10 }];

            // Act
            await repo.UpdateAsync(entity, CancellationToken.None);

            // Assert
            var rows = ctx.ShopDisplaySequences.Where(s => s.ShopId == ShopGuid(1)).ToList();
            Assert.That(rows, Has.Count.EqualTo(1));
            Assert.That(rows.Single().ProductCategoryId, Is.EqualTo(ProductCategoryGuid(1)));
        }

        [Test]
        public async Task UpdateAsync_UpdatesValue_ForExistingCategory()
        {
            // Arrange
            var repo = CreateRepository(out var ctx);
            ctx.ProductCategories.Add(new ProductCategory { Id = ProductCategoryGuid(1), Name = "Cat1" });
            ctx.Shops.Add(new Shop { Id = ShopGuid(1), Name = "Shop1" });
            ctx.ShopDisplaySequences.Add(new ShopDisplaySequence { ShopId = ShopGuid(1), ProductCategoryId = ProductCategoryGuid(1), Value = 10 });
            await ctx.SaveChangesAsync();

            var entity = await repo.GetByIdIncludeDisplaySequenceAsync(ShopGuid(1), CancellationToken.None);
            entity!.DisplaySequence = [new ShopDisplaySequence { ShopId = ShopGuid(1), ProductCategoryId = ProductCategoryGuid(1), Value = 99 }];

            // Act
            await repo.UpdateAsync(entity, CancellationToken.None);

            // Assert
            var row = ctx.ShopDisplaySequences.Single(s => s.ShopId == ShopGuid(1) && s.ProductCategoryId == ProductCategoryGuid(1));
            Assert.That(row.Value, Is.EqualTo(99));
        }

        [Test]
        public async Task UpdateAsync_NullEntity_Throws()
        {
            // Arrange
            var repo = CreateRepository(out _);

            // Act / Assert
            await Assert.ThrowsAsync<ArgumentNullException>(async () =>
                await repo.UpdateAsync(null!, CancellationToken.None));
        }
    }
}
