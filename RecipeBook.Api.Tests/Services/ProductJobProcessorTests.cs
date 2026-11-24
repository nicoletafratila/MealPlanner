using Common.Constants.Jobs;
using Common.Data.Entities;
using Common.Data.Repository;
using Common.Pagination;
using Common.Services.Jobs;
using Microsoft.Extensions.Logging;
using Moq;
using RecipeBook.Api.Repositories;
using RecipeBook.Api.Services;
using RecipeBook.Data.Entities;

namespace RecipeBook.Api.Tests.Services
{
    [TestFixture]
    public class ProductJobProcessorTests
    {
        private Mock<IJobRepository> _jobRepoMock = null!;
        private Mock<IProductRepository> _productRepoMock = null!;
        private Mock<IProductCategoryShareResolver> _productCategoryResolverMock = null!;
        private Mock<IJobProgressNotifier> _notifierMock = null!;
        private Mock<ILogger<ProductJobProcessor>> _loggerMock = null!;
        private ProductJobProcessor _processor = null!;

        [SetUp]
        public void SetUp()
        {
            _jobRepoMock = new Mock<IJobRepository>(MockBehavior.Strict);
            _productRepoMock = new Mock<IProductRepository>(MockBehavior.Strict);
            _productCategoryResolverMock = new Mock<IProductCategoryShareResolver>(MockBehavior.Strict);
            _notifierMock = new Mock<IJobProgressNotifier>(MockBehavior.Strict);
            _loggerMock = new Mock<ILogger<ProductJobProcessor>>(MockBehavior.Loose);

            _jobRepoMock.Setup(r => r.UpdateAsync(It.IsAny<Job>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
            _notifierMock.Setup(n => n.NotifyAsync(It.IsAny<Job>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

            _productCategoryResolverMock
                .Setup(r => r.ResolveAsync(It.IsAny<IEnumerable<ProductCategory?>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((IEnumerable<ProductCategory?> categories, string _, CancellationToken _) =>
                    categories.Where(c => c is not null).Select(c => c!.Id).Distinct().ToDictionary(id => id, id => id));

            _processor = new ProductJobProcessor(
                _jobRepoMock.Object,
                _productRepoMock.Object,
                _productCategoryResolverMock.Object,
                _notifierMock.Object,
                _loggerMock.Object);
        }

        private static Product CreateProduct(Guid id, string name, string userId = "user1", Guid? categoryId = null)
        {
            var catId = categoryId ?? Guid.NewGuid();
            return new()
            {
                Id = id,
                Name = name,
                BaseUnitId = Guid.NewGuid(),
                ProductCategoryId = catId,
                ProductCategory = new ProductCategory { Id = catId, Name = "Category", UserId = userId },
                UserId = userId
            };
        }

        private static Job CreateJob(Guid jobId, string ownerUserId = "user1", string targetUserId = "user2", string? filtersJson = null) => new()
        {
            Id = jobId,
            OwnerUserId = ownerUserId,
            TargetUserId = targetUserId,
            FiltersJson = filtersJson,
            Type = JobType.Product,
            Status = JobStatus.Pending
        };

        [Test]
        public void Ctor_NullJobRepository_Throws()
        {
            Assert.Throws<ArgumentNullException>(() =>
                _ = new ProductJobProcessor(null!, _productRepoMock.Object, _productCategoryResolverMock.Object, _notifierMock.Object, _loggerMock.Object));
        }

        [Test]
        public void Ctor_NullProductRepository_Throws()
        {
            Assert.Throws<ArgumentNullException>(() =>
                _ = new ProductJobProcessor(_jobRepoMock.Object, null!, _productCategoryResolverMock.Object, _notifierMock.Object, _loggerMock.Object));
        }

        [Test]
        public void Ctor_NullProductCategoryResolver_Throws()
        {
            Assert.Throws<ArgumentNullException>(() =>
                _ = new ProductJobProcessor(_jobRepoMock.Object, _productRepoMock.Object, null!, _notifierMock.Object, _loggerMock.Object));
        }

        [Test]
        public void Ctor_NullNotifier_Throws()
        {
            Assert.Throws<ArgumentNullException>(() =>
                _ = new ProductJobProcessor(_jobRepoMock.Object, _productRepoMock.Object, _productCategoryResolverMock.Object, null!, _loggerMock.Object));
        }

        [Test]
        public void Ctor_NullLogger_Throws()
        {
            Assert.Throws<ArgumentNullException>(() =>
                _ = new ProductJobProcessor(_jobRepoMock.Object, _productRepoMock.Object, _productCategoryResolverMock.Object, _notifierMock.Object, null!));
        }

        [Test]
        public void SupportedType_IsProduct()
        {
            Assert.That(_processor.SupportedType, Is.EqualTo(JobType.Product));
        }

        [Test]
        public async Task ProcessAsync_JobNotFound_ReturnsWithoutThrowing()
        {
            var jobId = Guid.NewGuid();
            _jobRepoMock.Setup(r => r.GetByIdAsync(jobId, It.IsAny<CancellationToken>())).ReturnsAsync((Job?)null);

            await _processor.ProcessAsync(jobId, CancellationToken.None);

            _jobRepoMock.Verify(r => r.UpdateAsync(It.IsAny<Job>(), It.IsAny<CancellationToken>()), Times.Never);
            _notifierMock.Verify(n => n.NotifyAsync(It.IsAny<Job>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Test]
        public async Task ProcessAsync_NoSourceProducts_MarksCompleted_WithZeroTotalCount()
        {
            var jobId = Guid.NewGuid();
            var job = CreateJob(jobId);
            _jobRepoMock.Setup(r => r.GetByIdAsync(jobId, It.IsAny<CancellationToken>())).ReturnsAsync(job);

            _productRepoMock
                .Setup(r => r.GetAllByUserAsync("user1", null, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<Product>());

            await _processor.ProcessAsync(jobId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(job.Status, Is.EqualTo(JobStatus.Completed));
                Assert.That(job.TotalCount, Is.Zero);
                Assert.That(job.CompletedAt, Is.Not.Null);
            }

            _productRepoMock.Verify(r => r.GetAllByUserAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
            _productRepoMock.Verify(r => r.AddRangeAsync(It.IsAny<IEnumerable<Product>>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Test]
        public async Task ProcessAsync_MultipleProducts_ClonesProducts_MarksCompleted()
        {
            var jobId = Guid.NewGuid();
            var job = CreateJob(jobId);
            _jobRepoMock.Setup(r => r.GetByIdAsync(jobId, It.IsAny<CancellationToken>())).ReturnsAsync(job);

            var p1 = CreateProduct(Guid.NewGuid(), "P1");
            var p2 = CreateProduct(Guid.NewGuid(), "P2");

            _productRepoMock
                .Setup(r => r.GetAllByUserAsync("user1", null, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<Product> { p1, p2 });

            _productRepoMock
                .Setup(r => r.GetAllByUserAsync("user2", It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<Product>());

            List<Product>? addedProducts = null;
            _productRepoMock
                .Setup(r => r.AddRangeAsync(It.IsAny<IEnumerable<Product>>(), It.IsAny<CancellationToken>()))
                .Callback<IEnumerable<Product>, CancellationToken>((products, _) => addedProducts = products.ToList())
                .ReturnsAsync((IEnumerable<Product> products, CancellationToken _) => products.ToList());

            await _processor.ProcessAsync(jobId, CancellationToken.None);

            Assert.That(job.Status, Is.EqualTo(JobStatus.Completed));
            Assert.That(addedProducts, Is.Not.Null);
            Assert.That(addedProducts, Has.Count.EqualTo(2));
            using (Assert.EnterMultipleScope())
            {
                Assert.That(addedProducts!.Select(p => p.Name), Is.EquivalentTo(["P1", "P2"]));
                Assert.That(addedProducts!.All(p => p.UserId == "user2"), Is.True);
                Assert.That(job.ProcessedCount, Is.EqualTo(2));
                Assert.That(job.TotalCount, Is.EqualTo(2));
            }
        }

        [Test]
        public async Task ProcessAsync_NameCollisionWithExistingTargetProduct_AppendsCopySuffix()
        {
            var jobId = Guid.NewGuid();
            var job = CreateJob(jobId);
            _jobRepoMock.Setup(r => r.GetByIdAsync(jobId, It.IsAny<CancellationToken>())).ReturnsAsync(job);

            var categoryId = Guid.NewGuid();
            var product = CreateProduct(Guid.NewGuid(), "My Product", categoryId: categoryId);

            _productRepoMock
                .Setup(r => r.GetAllByUserAsync("user1", null, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<Product> { product });

            _productRepoMock
                .Setup(r => r.GetAllByUserAsync("user2", It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<Product> { CreateProduct(Guid.NewGuid(), "My Product", "user2", categoryId) });

            List<Product>? addedProducts = null;
            _productRepoMock
                .Setup(r => r.AddRangeAsync(It.IsAny<IEnumerable<Product>>(), It.IsAny<CancellationToken>()))
                .Callback<IEnumerable<Product>, CancellationToken>((products, _) => addedProducts = products.ToList())
                .ReturnsAsync((IEnumerable<Product> products, CancellationToken _) => products.ToList());

            await _processor.ProcessAsync(jobId, CancellationToken.None);

            Assert.That(addedProducts![0].Name, Is.EqualTo("My Product (Copy)"));
        }

        [Test]
        public async Task ProcessAsync_TwoSourceProductsWithSameName_SecondGetsCopySuffix_WithoutQueryingBetween()
        {
            var jobId = Guid.NewGuid();
            var job = CreateJob(jobId);
            _jobRepoMock.Setup(r => r.GetByIdAsync(jobId, It.IsAny<CancellationToken>())).ReturnsAsync(job);

            var categoryId = Guid.NewGuid();
            var p1 = CreateProduct(Guid.NewGuid(), "My Product", categoryId: categoryId);
            var p2 = CreateProduct(Guid.NewGuid(), "My Product", categoryId: categoryId);

            _productRepoMock
                .Setup(r => r.GetAllByUserAsync("user1", null, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<Product> { p1, p2 });

            _productRepoMock
                .Setup(r => r.GetAllByUserAsync("user2", It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<Product>());

            List<Product>? addedProducts = null;
            _productRepoMock
                .Setup(r => r.AddRangeAsync(It.IsAny<IEnumerable<Product>>(), It.IsAny<CancellationToken>()))
                .Callback<IEnumerable<Product>, CancellationToken>((products, _) => addedProducts = products.ToList())
                .ReturnsAsync((IEnumerable<Product> products, CancellationToken _) => products.ToList());

            await _processor.ProcessAsync(jobId, CancellationToken.None);

            Assert.That(addedProducts!.Select(p => p.Name), Is.EqualTo(["My Product", "My Product (Copy)"]));

            // Only one lookup of the target's existing products - name collisions within the batch are
            // resolved in memory, not via a DB round trip per product.
            _productRepoMock.Verify(r => r.GetAllByUserAsync("user2", It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task ProcessAsync_WithFilters_DeserializesAndPassesThemToTheRepositoryQuery()
        {
            var jobId = Guid.NewGuid();
            var filters = new List<FilterItem> { new("Name", "Soup", FilterOperator.Contains, StringComparison.OrdinalIgnoreCase) };
            var job = CreateJob(jobId, filtersJson: Newtonsoft.Json.JsonConvert.SerializeObject(filters));
            _jobRepoMock.Setup(r => r.GetByIdAsync(jobId, It.IsAny<CancellationToken>())).ReturnsAsync(job);

            IEnumerable<FilterItem>? capturedFilters = null;
            _productRepoMock
                .Setup(r => r.GetAllByUserAsync("user1", It.IsAny<IEnumerable<FilterItem>?>(), It.IsAny<CancellationToken>()))
                .Callback<string, IEnumerable<FilterItem>?, CancellationToken>((_, f, _) => capturedFilters = f)
                .ReturnsAsync(new List<Product>());

            await _processor.ProcessAsync(jobId, CancellationToken.None);

            Assert.That(job.Status, Is.EqualTo(JobStatus.Completed));
            Assert.That(capturedFilters, Is.Not.Null);
            Assert.That(capturedFilters!.Single().Value, Is.EqualTo("Soup"));
        }

        [Test]
        public async Task ProcessAsync_ExceptionDuringProcessing_MarksFailed_WithErrorMessage_AndNotifies()
        {
            var jobId = Guid.NewGuid();
            var job = CreateJob(jobId);
            _jobRepoMock.Setup(r => r.GetByIdAsync(jobId, It.IsAny<CancellationToken>())).ReturnsAsync(job);

            _productRepoMock
                .Setup(r => r.GetAllByUserAsync("user1", null, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("DB error"));

            await _processor.ProcessAsync(jobId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(job.Status, Is.EqualTo(JobStatus.Failed));
                Assert.That(job.ErrorMessage, Is.EqualTo("An error occurred when saving the product."));
                Assert.That(job.CompletedAt, Is.Not.Null);
            }

            _notifierMock.Verify(n => n.NotifyAsync(It.IsAny<Job>(), It.IsAny<CancellationToken>()), Times.AtLeastOnce);
        }
    }
}
