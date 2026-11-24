namespace Common.Models.Tests
{
    [TestFixture]
    public class JobStartedModelTests
    {
        [Test]
        public void DefaultCtor_Sets_Default_Values()
        {
            // Act
            var model = new JobStartedCommandResponse();

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.JobId, Is.Null);
                Assert.That(model.Succeeded, Is.False);
                Assert.That(model.IsSuccess, Is.False);
                Assert.That(model.Message, Is.Null);
                Assert.That(model.ErrorCode, Is.Null);
            }
        }

        [Test]
        public void Properties_Can_Be_Set_And_Read()
        {
            // Arrange
            var jobId = Guid.NewGuid();

            // Act
            var model = new JobStartedCommandResponse
            {
                JobId = jobId,
                Succeeded = true,
                Message = "Job queued",
                ErrorCode = "0"
            };

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(model.JobId, Is.EqualTo(jobId));
                Assert.That(model.Succeeded, Is.True);
                Assert.That(model.IsSuccess, Is.True);
                Assert.That(model.Message, Is.EqualTo("Job queued"));
                Assert.That(model.ErrorCode, Is.EqualTo("0"));
            }
        }
    }
}
