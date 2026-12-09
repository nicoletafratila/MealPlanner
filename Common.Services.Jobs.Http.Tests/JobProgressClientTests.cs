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

        [Test]
        public async Task Given_AlreadyCancelledToken_When_ConnectAsyncIsCalled_Then_ThrowsTaskCanceledException()
        {
            // Arrange
            var client = CreateClient("TestApi", "http://127.0.0.1:1");
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            // Act & Assert
            await Assert.ThrowsAsync<TaskCanceledException>(
                async () => await client.ConnectAsync(Guid.NewGuid(), "TestApi", cts.Token));
        }

        [Test]
        public async Task Given_UnreachableApiBaseUrl_When_ConnectAsyncIsCalled_Then_ThrowsAndConnectionCanStillBeDisposed()
        {
            // Arrange - port 1 is a reserved port nothing listens on, so the connection attempt fails fast
            // instead of timing out, letting this test exercise ConnectAsync's URL-building and
            // HubConnection setup without needing a real job-progress hub.
            var client = CreateClient("TestApi", "http://127.0.0.1:1");
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));

            // Act
            Exception? thrown = null;
            try
            {
                await client.ConnectAsync(Guid.NewGuid(), "TestApi", cts.Token);
            }
            catch (Exception ex)
            {
                thrown = ex;
            }

            // Assert
            Assert.That(thrown, Is.Not.Null);
            await Assert.DoesNotThrowAsync(async () => await client.DisposeAsync());
        }

        [Test]
        public async Task Given_NoBaseUrlConfigured_When_ConnectAsyncIsCalled_Then_Throws()
        {
            // Arrange - no "UnknownApi:BaseUrl" entry means the hub URL is built from a null base,
            // producing a relative URL that the SignalR client cannot connect with.
            var client = CreateClient();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));

            // Act & Assert
            Assert.That(
                async () => await client.ConnectAsync(Guid.NewGuid(), "UnknownApi", cts.Token),
                Throws.Exception);
        }

        private static JobProgressClient CreateClient(string apiConfigName, string baseUrl)
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    [$"{apiConfigName}:BaseUrl"] = baseUrl
                })
                .Build();
            var tokenProvider = new Mock<ITokenProvider>(MockBehavior.Loose);
            tokenProvider.Setup(t => t.GetTokenAsync(It.IsAny<CancellationToken>())).ReturnsAsync("test-token");
            return new JobProgressClient(configuration, tokenProvider.Object);
        }
    }
}
