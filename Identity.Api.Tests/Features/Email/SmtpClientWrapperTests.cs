using System.Net;
using System.Net.Mail;
using Identity.Api.Features.Email;

namespace Identity.Api.Tests.Features.Email
{
    [TestFixture]
    public class SmtpClientWrapperTests
    {
        private SmtpClientWrapper _wrapper = null!;

        [SetUp]
        public void SetUp()
        {
            _wrapper = new SmtpClientWrapper("smtp.example.com", 587);
        }

        [TearDown]
        public void TearDown() => _wrapper.Dispose();

        [Test]
        public void EnableSsl_SetTrue_GetReturnsTrue()
        {
            // Act
            _wrapper.EnableSsl = true;

            // Assert
            Assert.That(_wrapper.EnableSsl, Is.True);
        }

        [Test]
        public void EnableSsl_SetFalse_GetReturnsFalse()
        {
            // Act
            _wrapper.EnableSsl = false;

            // Assert
            Assert.That(_wrapper.EnableSsl, Is.False);
        }

        [Test]
        public void Credentials_SetNetworkCredential_GetReturnsSameCredential()
        {
            // Arrange
            var credentials = new NetworkCredential("smtp-user", "smtp-pass");

            // Act
            _wrapper.Credentials = credentials;

            // Assert
            var actual = _wrapper.Credentials as NetworkCredential;
            using (Assert.EnterMultipleScope())
            {
                Assert.That(actual, Is.Not.Null);
                Assert.That(actual!.UserName, Is.EqualTo("smtp-user"));
                Assert.That(actual.Password, Is.EqualTo("smtp-pass"));
            }
        }

        [Test]
        public void Credentials_SetNull_GetReturnsNull()
        {
            // Act
            _wrapper.Credentials = null;

            // Assert
            Assert.That(_wrapper.Credentials, Is.Null);
        }

        [Test]
        public void Dispose_CalledMultipleTimes_DoesNotThrow()
        {
            // Act & Assert
            Assert.DoesNotThrow(() =>
            {
                _wrapper.Dispose();
                _wrapper.Dispose();
            });
        }
    }
}
