using System.Text.Json;
using Common.Constants.Jobs;
using Common.Data.Repository;
using Common.Pagination;
using Common.Services;
using Common.Services.Jobs;
using MealPlanner.Api.Abstractions;
using MealPlanner.Api.Features.Shop.Commands.ShareAll;
using MealPlanner.Api.Repositories;
using Microsoft.Extensions.Logging;
using Moq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MealPlanner.Api.Tests.Features.Shop.Commands.ShareAll
{
    [TestFixture]
    public class StartShareAllCommandHandlerTests
    {
        private Mock<IShopRepository> _shopRepoMock = null!;
        private Mock<IJobRepository> _jobRepoMock = null!;
        private Mock<IJobQueue> _jobQueueMock = null!;
        private Mock<IRecipeBookClient> _recipeBookClientMock = null!;
        private Mock<ICurrentUserService> _currentUserMock = null!;
        private Mock<ILogger<StartShareAllCommandHandler>> _loggerMock = null!;
        private StartShareAllCommandHandler _handler = null!;

        [SetUp]
        public void SetUp()
        {
            _shopRepoMock = new Mock<IShopRepository>(MockBehavior.Strict);
            _jobRepoMock = new Mock<IJobRepository>(MockBehavior.Strict);
            _jobQueueMock = new Mock<IJobQueue>(MockBehavior.Strict);
            _recipeBookClientMock = new Mock<IRecipeBookClient>(MockBehavior.Strict);
            _currentUserMock = new Mock<ICurrentUserService>(MockBehavior.Loose);
            _loggerMock = new Mock<ILogger<StartShareAllCommandHandler>>(MockBehavior.Loose);

            _currentUserMock.Setup(s => s.UserId).Returns("user1");

            _handler = new StartShareAllCommandHandler(
                _shopRepoMock.Object,
                _jobRepoMock.Object,
                _jobQueueMock.Object,
                _recipeBookClientMock.Object,
                _currentUserMock.Object,
                _loggerMock.Object);
        }

        [Test]
        public void Ctor_NullShopRepository_Throws()
        {
            Assert.Throws<ArgumentNullException>(() =>
                _ = new StartShareAllCommandHandler(null!, _jobRepoMock.Object, _jobQueueMock.Object, _recipeBookClientMock.Object, _currentUserMock.Object, _loggerMock.Object));
        }

        [Test]
        public void Ctor_NullJobRepository_Throws()
        {
            Assert.Throws<ArgumentNullException>(() =>
                _ = new StartShareAllCommandHandler(_shopRepoMock.Object, null!, _jobQueueMock.Object, _recipeBookClientMock.Object, _currentUserMock.Object, _loggerMock.Object));
        }

        [Test]
        public void Ctor_NullJobQueue_Throws()
        {
            Assert.Throws<ArgumentNullException>(() =>
                _ = new StartShareAllCommandHandler(_shopRepoMock.Object, _jobRepoMock.Object, null!, _recipeBookClientMock.Object, _currentUserMock.Object, _loggerMock.Object));
        }

        [Test]
        public void Ctor_NullRecipeBookClient_Throws()
        {
            Assert.Throws<ArgumentNullException>(() =>
                _ = new StartShareAllCommandHandler(_shopRepoMock.Object, _jobRepoMock.Object, _jobQueueMock.Object, null!, _currentUserMock.Object, _loggerMock.Object));
        }

        [Test]
        public void Ctor_NullCurrentUserService_Throws()
        {
            Assert.Throws<ArgumentNullException>(() =>
                _ = new StartShareAllCommandHandler(_shopRepoMock.Object, _jobRepoMock.Object, _jobQueueMock.Object, _recipeBookClientMock.Object, null!, _loggerMock.Object));
        }

        [Test]
        public void Ctor_NullLogger_Throws()
        {
            Assert.Throws<ArgumentNullException>(() =>
                _ = new StartShareAllCommandHandler(_shopRepoMock.Object, _jobRepoMock.Object, _jobQueueMock.Object, _recipeBookClientMock.Object, _currentUserMock.Object, null!));
        }

        [Test]
        public async Task Handle_NullRequest_ThrowsArgumentNullException()
        {
            await Assert.ThrowsAsync<ArgumentNullException>(async () =>
                await _handler.Handle(null!, CancellationToken.None));
        }

        [Test]
        public async Task Handle_NoCurrentUser_ReturnsFailedResponse_AndDoesNotPersistOrEnqueue()
        {
            _currentUserMock.Setup(s => s.UserId).Returns((string?)null);
            var command = new StartShareAllCommand { TargetUserId = "user2" };

            var result = await _handler.Handle(command, CancellationToken.None);

            Assert.That(result, Is.Not.Null);
            Assert.That(result!.Succeeded, Is.False);

            _jobRepoMock.Verify(r => r.AddAsync(It.IsAny<Common.Data.Entities.Job>(), It.IsAny<CancellationToken>()), Times.Never);
            _jobQueueMock.Verify(q => q.Enqueue(It.IsAny<Guid>()), Times.Never);
        }

        [Test]
        public async Task Handle_NoShops_PersistsJobWithEmptyPayload_DoesNotResolveCategories_AndEnqueues()
        {
            var command = new StartShareAllCommand { TargetUserId = "user2" };

            _shopRepoMock
                .Setup(r => r.GetAllByUserIncludeDisplaySequenceAsync("user1", command.Filters, It.IsAny<CancellationToken>()))
                .ReturnsAsync([]);

            var jobId = Guid.NewGuid();
            Common.Data.Entities.Job? savedJob = null;
            _jobRepoMock
                .Setup(r => r.AddAsync(It.IsAny<Common.Data.Entities.Job>(), It.IsAny<CancellationToken>()))
                .Callback<Common.Data.Entities.Job, CancellationToken>((job, _) => savedJob = job)
                .ReturnsAsync((Common.Data.Entities.Job job, CancellationToken _) =>
                {
                    job.Id = jobId;
                    return job;
                });
            _jobQueueMock.Setup(q => q.Enqueue(jobId));

            var result = await _handler.Handle(command, CancellationToken.None);

            Assert.That(result, Is.Not.Null);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(result!.Succeeded, Is.True);
                Assert.That(result.JobId, Is.EqualTo(jobId));
                Assert.That(savedJob, Is.Not.Null);
                Assert.That(savedJob!.Type, Is.EqualTo(JobType.Shop));
                Assert.That(savedJob.Status, Is.EqualTo(JobStatus.Pending));
            }

            var payload = JsonConvert.DeserializeObject<Dictionary<Guid, Guid>>(savedJob!.PayloadJson!);
            Assert.That(payload, Is.Empty);

            _recipeBookClientMock.Verify(
                c => c.ResolveShareProductCategoriesAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()),
                Times.Never);
            _jobQueueMock.Verify(q => q.Enqueue(jobId), Times.Once);
        }

        [Test]
        public async Task Handle_MultipleShops_ResolvesCategoriesOnce_PersistsPayloadJson_AndEnqueues()
        {
            var command = new StartShareAllCommand { TargetUserId = "user2", AuthToken = "token123" };

            var categoryId1 = Guid.NewGuid();
            var categoryId2 = Guid.NewGuid();
            var resolvedCategoryId1 = Guid.NewGuid();
            var resolvedCategoryId2 = Guid.NewGuid();

            var shop1 = new Data.Entities.Shop
            {
                Id = Guid.NewGuid(),
                Name = "Kaufland",
                UserId = "user1",
                DisplaySequence = [new Data.Entities.ShopDisplaySequence { Value = 1, ProductCategoryId = categoryId1 }]
            };
            var shop2 = new Data.Entities.Shop
            {
                Id = Guid.NewGuid(),
                Name = "Lidl",
                UserId = "user1",
                DisplaySequence = [new Data.Entities.ShopDisplaySequence { Value = 1, ProductCategoryId = categoryId2 }]
            };

            _shopRepoMock
                .Setup(r => r.GetAllByUserIncludeDisplaySequenceAsync("user1", command.Filters, It.IsAny<CancellationToken>()))
                .ReturnsAsync([shop1, shop2]);

            _recipeBookClientMock
                .Setup(c => c.ResolveShareProductCategoriesAsync(
                    It.Is<IEnumerable<Guid>>(ids => ids.OrderBy(x => x).SequenceEqual(new[] { categoryId1, categoryId2 }.OrderBy(x => x))),
                    "user2",
                    "token123",
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(new Dictionary<Guid, Guid> { [categoryId1] = resolvedCategoryId1, [categoryId2] = resolvedCategoryId2 });

            Common.Data.Entities.Job? savedJob = null;
            _jobRepoMock
                .Setup(r => r.AddAsync(It.IsAny<Common.Data.Entities.Job>(), It.IsAny<CancellationToken>()))
                .Callback<Common.Data.Entities.Job, CancellationToken>((job, _) => savedJob = job)
                .ReturnsAsync((Common.Data.Entities.Job job, CancellationToken _) =>
                {
                    job.Id = Guid.NewGuid();
                    return job;
                });
            _jobQueueMock.Setup(q => q.Enqueue(It.IsAny<Guid>()));

            var result = await _handler.Handle(command, CancellationToken.None);

            Assert.That(result!.Succeeded, Is.True);
            Assert.That(savedJob, Is.Not.Null);

            var payload = JsonConvert.DeserializeObject<Dictionary<Guid, Guid>>(savedJob!.PayloadJson!)!;
            using (Assert.EnterMultipleScope())
            {
                Assert.That(payload[categoryId1], Is.EqualTo(resolvedCategoryId1));
                Assert.That(payload[categoryId2], Is.EqualTo(resolvedCategoryId2));
            }

            _recipeBookClientMock.Verify(
                c => c.ResolveShareProductCategoriesAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Test]
        public async Task Handle_ExceptionDuringProcessing_LogsError_AndReturnsFailedResponse()
        {
            var command = new StartShareAllCommand { TargetUserId = "user2" };

            _shopRepoMock
                .Setup(r => r.GetAllByUserIncludeDisplaySequenceAsync("user1", command.Filters, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("DB error"));

            var result = await _handler.Handle(command, CancellationToken.None);

            Assert.That(result, Is.Not.Null);
            Assert.That(result!.Succeeded, Is.False);

            _jobQueueMock.Verify(q => q.Enqueue(It.IsAny<Guid>()), Times.Never);
            _loggerMock.Verify(
                l => l.Log(
                    It.Is<LogLevel>(ll => ll == LogLevel.Error),
                    It.IsAny<EventId>(),
                    It.IsAny<It.IsAnyType>(),
                    It.IsAny<Exception>(),
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
                Times.Once);
        }

        [Test]
        public async Task Given_CurrentUserIdIsEmptyString_When_Handle_Then_ReturnsFailedResponse_AndDoesNotPersistOrEnqueue()
        {
            // Arrange
            _currentUserMock.Setup(s => s.UserId).Returns(string.Empty);
            var command = new StartShareAllCommand { TargetUserId = "user2" };

            // Act
            var result = await _handler.Handle(command, CancellationToken.None);

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(result, Is.Not.Null);
                Assert.That(result!.Succeeded, Is.False);
            }

            _jobRepoMock.Verify(r => r.AddAsync(It.IsAny<Common.Data.Entities.Job>(), It.IsAny<CancellationToken>()), Times.Never);
            _jobQueueMock.Verify(q => q.Enqueue(It.IsAny<Guid>()), Times.Never);
        }

        [Test]
        public async Task Given_CategoryResolutionReturnsNull_When_Handle_Then_PersistsEmptyPayloadJson_AndSucceeds()
        {
            // Arrange
            var command = new StartShareAllCommand { TargetUserId = "user2", AuthToken = "token123" };
            var categoryId = Guid.NewGuid();

            var shop = new Data.Entities.Shop
            {
                Id = Guid.NewGuid(),
                Name = "Kaufland",
                UserId = "user1",
                DisplaySequence = [new Data.Entities.ShopDisplaySequence { Value = 1, ProductCategoryId = categoryId }]
            };

            _shopRepoMock
                .Setup(r => r.GetAllByUserIncludeDisplaySequenceAsync("user1", command.Filters, It.IsAny<CancellationToken>()))
                .ReturnsAsync([shop]);

            _recipeBookClientMock
                .Setup(c => c.ResolveShareProductCategoriesAsync(
                    It.Is<IEnumerable<Guid>>(ids => ids.SequenceEqual(new[] { categoryId })),
                    "user2",
                    "token123",
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync((Dictionary<Guid, Guid>?)null);

            Common.Data.Entities.Job? savedJob = null;
            var jobId = Guid.NewGuid();
            _jobRepoMock
                .Setup(r => r.AddAsync(It.IsAny<Common.Data.Entities.Job>(), It.IsAny<CancellationToken>()))
                .Callback<Common.Data.Entities.Job, CancellationToken>((job, _) => savedJob = job)
                .ReturnsAsync((Common.Data.Entities.Job job, CancellationToken _) =>
                {
                    job.Id = jobId;
                    return job;
                });
            _jobQueueMock.Setup(q => q.Enqueue(jobId));

            // Act
            var result = await _handler.Handle(command, CancellationToken.None);

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(result, Is.Not.Null);
                Assert.That(result!.Succeeded, Is.True);
                Assert.That(result.JobId, Is.EqualTo(jobId));
                Assert.That(savedJob, Is.Not.Null);
            }

            var payload = JsonConvert.DeserializeObject<Dictionary<Guid, Guid>>(savedJob!.PayloadJson!);
            Assert.That(payload, Is.Empty);

            _jobQueueMock.Verify(q => q.Enqueue(jobId), Times.Once);
        }

        [Test]
        public async Task Given_ShopWithNullDisplaySequence_When_Handle_Then_SkipsItAndResolvesCategoriesFromRemainingShops()
        {
            // Arrange
            var command = new StartShareAllCommand { TargetUserId = "user2", AuthToken = "token123" };
            var categoryId = Guid.NewGuid();
            var resolvedCategoryId = Guid.NewGuid();

            var shopWithNullDisplaySequence = new Data.Entities.Shop
            {
                Id = Guid.NewGuid(),
                Name = "EmptyShop",
                UserId = "user1",
                DisplaySequence = null
            };
            var shopWithCategory = new Data.Entities.Shop
            {
                Id = Guid.NewGuid(),
                Name = "Kaufland",
                UserId = "user1",
                DisplaySequence = [new Data.Entities.ShopDisplaySequence { Value = 1, ProductCategoryId = categoryId }]
            };

            _shopRepoMock
                .Setup(r => r.GetAllByUserIncludeDisplaySequenceAsync("user1", command.Filters, It.IsAny<CancellationToken>()))
                .ReturnsAsync([shopWithNullDisplaySequence, shopWithCategory]);

            _recipeBookClientMock
                .Setup(c => c.ResolveShareProductCategoriesAsync(
                    It.Is<IEnumerable<Guid>>(ids => ids.SequenceEqual(new[] { categoryId })),
                    "user2",
                    "token123",
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(new Dictionary<Guid, Guid> { [categoryId] = resolvedCategoryId });

            Common.Data.Entities.Job? savedJob = null;
            _jobRepoMock
                .Setup(r => r.AddAsync(It.IsAny<Common.Data.Entities.Job>(), It.IsAny<CancellationToken>()))
                .Callback<Common.Data.Entities.Job, CancellationToken>((job, _) => savedJob = job)
                .ReturnsAsync((Common.Data.Entities.Job job, CancellationToken _) =>
                {
                    job.Id = Guid.NewGuid();
                    return job;
                });
            _jobQueueMock.Setup(q => q.Enqueue(It.IsAny<Guid>()));

            // Act
            var result = await _handler.Handle(command, CancellationToken.None);

            // Assert
            Assert.That(result!.Succeeded, Is.True);

            var payload = JsonConvert.DeserializeObject<Dictionary<Guid, Guid>>(savedJob!.PayloadJson!)!;
            Assert.That(payload[categoryId], Is.EqualTo(resolvedCategoryId));
        }

        [Test]
        public async Task Given_FiltersWithVariousJsonElementValueKinds_When_Handle_Then_NormalizesEachValueAndPersistsFiltersJson()
        {
            // Arrange
            var filters = new List<FilterItem>
            {
                new("Name", System.Text.Json.JsonSerializer.SerializeToElement("Kaufland"), FilterOperator.Equals),
                new("Count", System.Text.Json.JsonSerializer.SerializeToElement(42), FilterOperator.Equals),
                new("Price", System.Text.Json.JsonSerializer.SerializeToElement(3.14), FilterOperator.Equals),
                new("IsActive", System.Text.Json.JsonSerializer.SerializeToElement(true), FilterOperator.Equals),
                new("IsDeleted", System.Text.Json.JsonSerializer.SerializeToElement(false), FilterOperator.Equals),
                new("Notes", JsonDocument.Parse("null").RootElement, FilterOperator.Equals)
            };
            var command = new StartShareAllCommand { TargetUserId = "user2", Filters = filters };

            _shopRepoMock
                .Setup(r => r.GetAllByUserIncludeDisplaySequenceAsync("user1", command.Filters, It.IsAny<CancellationToken>()))
                .ReturnsAsync([]);

            Common.Data.Entities.Job? savedJob = null;
            _jobRepoMock
                .Setup(r => r.AddAsync(It.IsAny<Common.Data.Entities.Job>(), It.IsAny<CancellationToken>()))
                .Callback<Common.Data.Entities.Job, CancellationToken>((job, _) => savedJob = job)
                .ReturnsAsync((Common.Data.Entities.Job job, CancellationToken _) =>
                {
                    job.Id = Guid.NewGuid();
                    return job;
                });
            _jobQueueMock.Setup(q => q.Enqueue(It.IsAny<Guid>()));

            // Act
            var result = await _handler.Handle(command, CancellationToken.None);

            // Assert
            Assert.That(result!.Succeeded, Is.True);
            Assert.That(savedJob, Is.Not.Null);
            Assert.That(savedJob!.FiltersJson, Is.Not.Null);

            var normalized = JArray.Parse(savedJob.FiltersJson!);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(normalized[0]["Value"]!.Value<string>(), Is.EqualTo("Kaufland"));
                Assert.That(normalized[1]["Value"]!.Value<long>(), Is.EqualTo(42L));
                Assert.That(normalized[2]["Value"]!.Value<double>(), Is.EqualTo(3.14));
                Assert.That(normalized[3]["Value"]!.Value<bool>(), Is.True);
                Assert.That(normalized[4]["Value"]!.Value<bool>(), Is.False);
                Assert.That(normalized[5]["Value"]!.Type, Is.EqualTo(JTokenType.Null));
            }
        }

        [Test]
        public async Task Given_FilterValueIsNotJsonElement_When_Handle_Then_PassesValueThroughUnchanged()
        {
            // Arrange
            var filters = new List<FilterItem>
            {
                new("Name", "PlainString", FilterOperator.Equals)
            };
            var command = new StartShareAllCommand { TargetUserId = "user2", Filters = filters };

            _shopRepoMock
                .Setup(r => r.GetAllByUserIncludeDisplaySequenceAsync("user1", command.Filters, It.IsAny<CancellationToken>()))
                .ReturnsAsync([]);

            Common.Data.Entities.Job? savedJob = null;
            _jobRepoMock
                .Setup(r => r.AddAsync(It.IsAny<Common.Data.Entities.Job>(), It.IsAny<CancellationToken>()))
                .Callback<Common.Data.Entities.Job, CancellationToken>((job, _) => savedJob = job)
                .ReturnsAsync((Common.Data.Entities.Job job, CancellationToken _) =>
                {
                    job.Id = Guid.NewGuid();
                    return job;
                });
            _jobQueueMock.Setup(q => q.Enqueue(It.IsAny<Guid>()));

            // Act
            var result = await _handler.Handle(command, CancellationToken.None);

            // Assert
            Assert.That(result!.Succeeded, Is.True);

            var normalized = JArray.Parse(savedJob!.FiltersJson!);
            Assert.That(normalized[0]["Value"]!.Value<string>(), Is.EqualTo("PlainString"));
        }

        [Test]
        public async Task Given_FilterValueIsUnsupportedJsonElementKind_When_Handle_Then_CatchesExceptionAndReturnsFailedResponse()
        {
            // Arrange
            var filters = new List<FilterItem>
            {
                new("Tags", JsonDocument.Parse("[1,2,3]").RootElement, FilterOperator.Equals)
            };
            var command = new StartShareAllCommand { TargetUserId = "user2", Filters = filters };

            _shopRepoMock
                .Setup(r => r.GetAllByUserIncludeDisplaySequenceAsync("user1", command.Filters, It.IsAny<CancellationToken>()))
                .ReturnsAsync([]);

            // Act
            var result = await _handler.Handle(command, CancellationToken.None);

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(result, Is.Not.Null);
                Assert.That(result!.Succeeded, Is.False);
            }

            _jobRepoMock.Verify(r => r.AddAsync(It.IsAny<Common.Data.Entities.Job>(), It.IsAny<CancellationToken>()), Times.Never);
            _jobQueueMock.Verify(q => q.Enqueue(It.IsAny<Guid>()), Times.Never);
            _loggerMock.Verify(
                l => l.Log(
                    It.Is<LogLevel>(ll => ll == LogLevel.Error),
                    It.IsAny<EventId>(),
                    It.IsAny<It.IsAnyType>(),
                    It.IsAny<Exception>(),
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
                Times.Once);
        }
    }
}
