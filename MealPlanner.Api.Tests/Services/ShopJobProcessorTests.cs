using Common.Constants.Jobs;
using Common.Data.Entities;
using Common.Data.Repository;
using Common.Pagination;
using Common.Services.Jobs;
using MealPlanner.Api.Repositories;
using MealPlanner.Api.Services;
using Microsoft.Extensions.Logging;
using Moq;
using Newtonsoft.Json;

namespace MealPlanner.Api.Tests.Services
{
    [TestFixture]
    public class ShopJobProcessorTests
    {
        private Mock<IJobRepository> _jobRepoMock = null!;
        private Mock<IShopRepository> _shopRepoMock = null!;
        private Mock<IJobProgressNotifier> _notifierMock = null!;
        private Mock<ILogger<ShopJobProcessor>> _loggerMock = null!;
        private ShopJobProcessor _processor = null!;

        [SetUp]
        public void SetUp()
        {
            _jobRepoMock = new Mock<IJobRepository>(MockBehavior.Strict);
            _shopRepoMock = new Mock<IShopRepository>(MockBehavior.Strict);
            _notifierMock = new Mock<IJobProgressNotifier>(MockBehavior.Strict);
            _loggerMock = new Mock<ILogger<ShopJobProcessor>>(MockBehavior.Loose);

            _jobRepoMock.Setup(r => r.UpdateAsync(It.IsAny<Job>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
            _notifierMock.Setup(n => n.NotifyAsync(It.IsAny<Job>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

            _processor = new ShopJobProcessor(_jobRepoMock.Object, _shopRepoMock.Object, _notifierMock.Object, _loggerMock.Object);
        }

        private static Job CreateJob(Guid jobId, string? payloadJson = null, string? filtersJson = null) => new()
        {
            Id = jobId,
            OwnerUserId = "user1",
            TargetUserId = "user2",
            FiltersJson = filtersJson,
            PayloadJson = payloadJson,
            Type = JobType.Shop,
            Status = JobStatus.Pending
        };

        [Test]
        public void Ctor_NullJobRepository_Throws()
        {
            Assert.Throws<ArgumentNullException>(() =>
                _ = new ShopJobProcessor(null!, _shopRepoMock.Object, _notifierMock.Object, _loggerMock.Object));
        }

        [Test]
        public void Ctor_NullShopRepository_Throws()
        {
            Assert.Throws<ArgumentNullException>(() =>
                _ = new ShopJobProcessor(_jobRepoMock.Object, null!, _notifierMock.Object, _loggerMock.Object));
        }

        [Test]
        public void Ctor_NullNotifier_Throws()
        {
            Assert.Throws<ArgumentNullException>(() =>
                _ = new ShopJobProcessor(_jobRepoMock.Object, _shopRepoMock.Object, null!, _loggerMock.Object));
        }

        [Test]
        public void Ctor_NullLogger_Throws()
        {
            Assert.Throws<ArgumentNullException>(() =>
                _ = new ShopJobProcessor(_jobRepoMock.Object, _shopRepoMock.Object, _notifierMock.Object, null!));
        }

        [Test]
        public void SupportedType_IsShop()
        {
            Assert.That(_processor.SupportedType, Is.EqualTo(JobType.Shop));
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
        public async Task ProcessAsync_NoSourceShops_MarksCompleted_WithZeroTotalCount()
        {
            var jobId = Guid.NewGuid();
            var job = CreateJob(jobId, payloadJson: "{}");
            _jobRepoMock.Setup(r => r.GetByIdAsync(jobId, It.IsAny<CancellationToken>())).ReturnsAsync(job);

            _shopRepoMock
                .Setup(r => r.GetAllByUserIncludeDisplaySequenceAsync("user1", null, It.IsAny<CancellationToken>()))
                .ReturnsAsync([]);

            await _processor.ProcessAsync(jobId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(job.Status, Is.EqualTo(JobStatus.Completed));
                Assert.That(job.TotalCount, Is.Zero);
                Assert.That(job.CompletedAt, Is.Not.Null);
            }

            _shopRepoMock.Verify(r => r.AddRangeAsync(It.IsAny<IEnumerable<Data.Entities.Shop>>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Test]
        public async Task ProcessAsync_MultipleShops_ClonesUsingPayloadCategoryMap_DedupsNames_MarksCompleted()
        {
            var jobId = Guid.NewGuid();

            var categoryId1 = Guid.NewGuid();
            var categoryId2 = Guid.NewGuid();
            var resolvedCategoryId1 = Guid.NewGuid();
            var resolvedCategoryId2 = Guid.NewGuid();

            var payloadJson = JsonConvert.SerializeObject(new Dictionary<Guid, Guid>
            {
                [categoryId1] = resolvedCategoryId1,
                [categoryId2] = resolvedCategoryId2
            });
            var job = CreateJob(jobId, payloadJson: payloadJson);
            _jobRepoMock.Setup(r => r.GetByIdAsync(jobId, It.IsAny<CancellationToken>())).ReturnsAsync(job);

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
                .Setup(r => r.GetAllByUserIncludeDisplaySequenceAsync("user1", null, It.IsAny<CancellationToken>()))
                .ReturnsAsync([shop1, shop2]);

            _shopRepoMock
                .Setup(r => r.GetAllByUserAsync("user2", It.IsAny<CancellationToken>()))
                .ReturnsAsync([new Data.Entities.Shop { Id = Guid.NewGuid(), Name = "Kaufland", UserId = "user2" }]);

            IEnumerable<Data.Entities.Shop>? added = null;
            _shopRepoMock
                .Setup(r => r.AddRangeAsync(It.IsAny<IEnumerable<Data.Entities.Shop>>(), It.IsAny<CancellationToken>()))
                .Callback<IEnumerable<Data.Entities.Shop>, CancellationToken>((s, _) => added = s)
                .ReturnsAsync((IEnumerable<Data.Entities.Shop> s, CancellationToken _) => s.ToList());

            await _processor.ProcessAsync(jobId, CancellationToken.None);

            Assert.That(job.Status, Is.EqualTo(JobStatus.Completed));
            Assert.That(added, Is.Not.Null);

            var addedList = added!.ToList();
            Assert.That(addedList, Has.Count.EqualTo(2));
            using (Assert.EnterMultipleScope())
            {
                Assert.That(addedList.Single(s => s.Name == "Kaufland (Copy)").DisplaySequence!.Single().ProductCategoryId, Is.EqualTo(resolvedCategoryId1));
                Assert.That(addedList.Single(s => s.Name == "Lidl").DisplaySequence!.Single().ProductCategoryId, Is.EqualTo(resolvedCategoryId2));
                Assert.That(job.ProcessedCount, Is.EqualTo(2));
                Assert.That(job.TotalCount, Is.EqualTo(2));
            }
        }

        [Test]
        public async Task ProcessAsync_WithFilters_DeserializesAndPassesThemToTheRepositoryQuery()
        {
            var jobId = Guid.NewGuid();
            var filters = new List<FilterItem> { new("Name", "Kaufland", FilterOperator.Contains, StringComparison.OrdinalIgnoreCase) };
            var job = CreateJob(jobId, payloadJson: "{}", filtersJson: JsonConvert.SerializeObject(filters));
            _jobRepoMock.Setup(r => r.GetByIdAsync(jobId, It.IsAny<CancellationToken>())).ReturnsAsync(job);

            IEnumerable<FilterItem>? capturedFilters = null;
            _shopRepoMock
                .Setup(r => r.GetAllByUserIncludeDisplaySequenceAsync("user1", It.IsAny<IEnumerable<FilterItem>?>(), It.IsAny<CancellationToken>()))
                .Callback<string, IEnumerable<FilterItem>?, CancellationToken>((_, f, _) => capturedFilters = f)
                .ReturnsAsync([]);

            await _processor.ProcessAsync(jobId, CancellationToken.None);

            Assert.That(job.Status, Is.EqualTo(JobStatus.Completed));
            Assert.That(capturedFilters, Is.Not.Null);
            Assert.That(capturedFilters!.Single().Value, Is.EqualTo("Kaufland"));
        }

        [Test]
        public async Task ProcessAsync_ExceptionDuringProcessing_MarksFailed_WithErrorMessage_AndNotifies()
        {
            var jobId = Guid.NewGuid();
            var job = CreateJob(jobId);
            _jobRepoMock.Setup(r => r.GetByIdAsync(jobId, It.IsAny<CancellationToken>())).ReturnsAsync(job);

            _shopRepoMock
                .Setup(r => r.GetAllByUserIncludeDisplaySequenceAsync("user1", null, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("DB error"));

            await _processor.ProcessAsync(jobId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(job.Status, Is.EqualTo(JobStatus.Failed));
                Assert.That(job.ErrorMessage, Is.EqualTo("An error occurred when saving the shop."));
                Assert.That(job.CompletedAt, Is.Not.Null);
            }

            _notifierMock.Verify(n => n.NotifyAsync(It.IsAny<Job>(), It.IsAny<CancellationToken>()), Times.AtLeastOnce);
        }
    }
}
