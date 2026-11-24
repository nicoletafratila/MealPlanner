using Common.Constants.Jobs;

namespace Common.Models.Tests
{
    [TestFixture]
    public class JobModelTests
    {
        [Test]
        public void DefaultCtor_Sets_Default_Values()
        {
            // Act
            var model = new JobModel();

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Id, Is.EqualTo(Guid.Empty));
                Assert.That(model.OwnerUserId, Is.Null);
                Assert.That(model.TargetUserId, Is.Null);
                Assert.That(model.Type, Is.EqualTo(default(JobType)));
                Assert.That(model.Status, Is.EqualTo(default(JobStatus)));
                Assert.That(model.TotalCount, Is.EqualTo(0));
                Assert.That(model.ProcessedCount, Is.EqualTo(0));
                Assert.That(model.PercentComplete, Is.EqualTo(0));
                Assert.That(model.ErrorMessage, Is.Null);
                Assert.That(model.CreatedAt, Is.EqualTo(default(DateTime)));
                Assert.That(model.CompletedAt, Is.Null);
                Assert.That(model.Index, Is.EqualTo(0));
                Assert.That(model.IsSelected, Is.False);
            }
        }

        [Test]
        public void Properties_Can_Be_Set_And_Read()
        {
            // Arrange
            var id = Guid.NewGuid();
            var createdAt = new DateTime(2025, 1, 2, 3, 4, 5, DateTimeKind.Utc);
            var completedAt = new DateTime(2025, 1, 2, 4, 0, 0, DateTimeKind.Utc);

            // Act
            var model = new JobModel
            {
                Id = id,
                OwnerUserId = "owner-1",
                TargetUserId = "target-1",
                Type = JobType.Shop,
                Status = JobStatus.Running,
                TotalCount = 10,
                ProcessedCount = 4,
                PercentComplete = 40,
                ErrorMessage = "boom",
                CreatedAt = createdAt,
                CompletedAt = completedAt,
                Index = 2,
                IsSelected = true
            };

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Id, Is.EqualTo(id));
                Assert.That(model.OwnerUserId, Is.EqualTo("owner-1"));
                Assert.That(model.TargetUserId, Is.EqualTo("target-1"));
                Assert.That(model.Type, Is.EqualTo(JobType.Shop));
                Assert.That(model.Status, Is.EqualTo(JobStatus.Running));
                Assert.That(model.TotalCount, Is.EqualTo(10));
                Assert.That(model.ProcessedCount, Is.EqualTo(4));
                Assert.That(model.PercentComplete, Is.EqualTo(40));
                Assert.That(model.ErrorMessage, Is.EqualTo("boom"));
                Assert.That(model.CreatedAt, Is.EqualTo(createdAt));
                Assert.That(model.CompletedAt, Is.EqualTo(completedAt));
                Assert.That(model.Index, Is.EqualTo(2));
                Assert.That(model.IsSelected, Is.True);
            }
        }
    }
}
