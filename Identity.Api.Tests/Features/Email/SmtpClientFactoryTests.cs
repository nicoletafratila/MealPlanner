using Identity.Api.Features.Email;

namespace Identity.Api.Tests.Features.Email
{
    [TestFixture]
    public class SmtpClientFactoryTests
    {
        private SmtpClientFactory _factory = null!;

        [SetUp]
        public void SetUp()
        {
            _factory = new SmtpClientFactory();
        }

        [Test]
        public void Create_ValidHostAndPort_ReturnsNonNullClient()
        {
            // Act
            using var client = _factory.Create("smtp.example.com", 587);

            // Assert
            Assert.That(client, Is.Not.Null);
        }

        [Test]
        public void Create_ValidHostAndPort_ReturnsSmtpClientWrapperInstance()
        {
            // Act
            using var client = _factory.Create("smtp.example.com", 587);

            // Assert
            Assert.That(client, Is.InstanceOf<SmtpClientWrapper>());
        }

        [Test]
        public void Create_ValidHostAndPort_ReturnsInstanceImplementingISmtpClient()
        {
            // Act
            using var client = _factory.Create("smtp.example.com", 587);

            // Assert
            Assert.That(client, Is.InstanceOf<ISmtpClient>());
        }

        [Test]
        public void Create_CalledTwice_ReturnsDistinctInstances()
        {
            // Act
            using var client1 = _factory.Create("smtp.example.com", 587);
            using var client2 = _factory.Create("smtp.example.com", 587);

            // Assert
            Assert.That(client1, Is.Not.SameAs(client2));
        }

        [TestCase("smtp.example.com", 25)]
        [TestCase("smtp.example.com", 465)]
        [TestCase("smtp.example.com", 587)]
        public void Create_DifferentPorts_DoesNotThrow(string host, int port)
        {
            // Act
            ISmtpClient? client = null;
            Assert.DoesNotThrow(() => client = _factory.Create(host, port));

            // Assert
            Assert.That(client, Is.Not.Null);
            client?.Dispose();
        }
    }
}
