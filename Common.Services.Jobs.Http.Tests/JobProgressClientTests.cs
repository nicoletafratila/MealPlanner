using Common.Http;
using Common.Models;
using Microsoft.Extensions.Configuration;
using Moq;

namespace Common.Services.Jobs.Http.Tests
{
    [TestFixture]
    public class JobProgressClientTests
    {
        private static JobProgressClient CreateClient()
        {
            var configuration = new ConfigurationBuilder().Build();
            var tokenProvider = new Mock<ITokenProvider>(MockBehavior.Loose);
            return new JobProgressClient(configuration, tokenProvider.Object);
        }

        [Test]
        public async Task DisposeAsync_NeverConnected_DoesNotThrow()
        {
            var client = CreateClient();

            await Assert.DoesNotThrowAsync(async () => await client.DisposeAsync());
        }

        [Test]
        public void ProgressReceived_CanBeSubscribedAndUnsubscribed()
        {
            var client = CreateClient();
            static void Handler(JobStatusModel status)
            {
            }

            Assert.DoesNotThrow(() =>
            {
                client.ProgressReceived += Handler;
                client.ProgressReceived -= Handler;
            });
        }
    }
}
