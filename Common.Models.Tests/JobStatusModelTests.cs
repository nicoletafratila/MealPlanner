using Common.Constants.Jobs;

namespace Common.Models.Tests
{
    [TestFixture]
    public class JobStatusModelTests
    {
        [Test]
        public void DefaultCtor_Sets_Default_Values()
        {
            // Act
            var model = new JobStatusModel();

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.JobId, Is.EqualTo(Guid.Empty));
                Assert.That(model.Type, Is.EqualTo(default(JobType)));
                Assert.That(model.Status, Is.EqualTo(default(JobStatus)));
                Assert.That(model.ProcessedCount, Is.EqualTo(0));
                Assert.That(model.TotalCount, Is.EqualTo(0));
                Assert.That(model.PercentComplete, Is.EqualTo(0));
                Assert.That(model.ErrorMessage, Is.Null);
            }
        }

        [Test]
        public void Properties_Can_Be_Set_And_Read()
        {
            // Arrange
            var jobId = Guid.NewGuid();

            // Act
            var model = new JobStatusModel
            {
                JobId = jobId,
                Type = JobType.Product,
                Status = JobStatus.Completed,
                ProcessedCount = 8,
                TotalCount = 8,
                PercentComplete = 100,
                ErrorMessage = null
            };

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.JobId, Is.EqualTo(jobId));
                Assert.That(model.Type, Is.EqualTo(JobType.Product));
                Assert.That(model.Status, Is.EqualTo(JobStatus.Completed));
                Assert.That(model.ProcessedCount, Is.EqualTo(8));
                Assert.That(model.TotalCount, Is.EqualTo(8));
                Assert.That(model.PercentComplete, Is.EqualTo(100));
                Assert.That(model.ErrorMessage, Is.Null);
            }
        }

        [Test]
        public void ErrorMessage_Can_Be_Set_When_Job_Failed()
        {
            // Act
            var model = new JobStatusModel
            {
                Status = JobStatus.Failed,
                ErrorMessage = "Something went wrong"
            };

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.Status, Is.EqualTo(JobStatus.Failed));
                Assert.That(model.ErrorMessage, Is.EqualTo("Something went wrong"));
            }
        }
    }
}
