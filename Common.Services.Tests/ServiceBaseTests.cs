using System.Net;
using System.Text;

namespace Common.Services.Tests
{
    [TestFixture]
    public class ServiceBaseTests
    {
        [Test]
        public async Task Given_EmptyBody_When_ReadErrorMessageAsyncIsCalled_Then_ReturnsNull()
        {
            // Arrange
            using var response = CreateResponse(string.Empty);

            // Act
            var message = await TestServiceBase.ReadErrorMessage(response, CancellationToken.None);

            // Assert
            Assert.That(message, Is.Null);
        }

        [Test]
        public async Task Given_WhitespaceOnlyBody_When_ReadErrorMessageAsyncIsCalled_Then_ReturnsNull()
        {
            // Arrange
            using var response = CreateResponse("   ");

            // Act
            var message = await TestServiceBase.ReadErrorMessage(response, CancellationToken.None);

            // Assert
            Assert.That(message, Is.Null);
        }

        [Test]
        public async Task Given_NonJsonBody_When_ReadErrorMessageAsyncIsCalled_Then_ReturnsRawBody()
        {
            // Arrange
            using var response = CreateResponse("Internal Server Error");

            // Act
            var message = await TestServiceBase.ReadErrorMessage(response, CancellationToken.None);

            // Assert
            Assert.That(message, Is.EqualTo("Internal Server Error"));
        }

        [Test]
        public async Task Given_JsonBodyWithDetailProperty_When_ReadErrorMessageAsyncIsCalled_Then_ReturnsDetail()
        {
            // Arrange
            using var response = CreateResponse("""{"detail":"Something went wrong","title":"Error"}""");

            // Act
            var message = await TestServiceBase.ReadErrorMessage(response, CancellationToken.None);

            // Assert
            Assert.That(message, Is.EqualTo("Something went wrong"));
        }

        [Test]
        public async Task Given_JsonBodyWithErrorsObject_When_ReadErrorMessageAsyncIsCalled_Then_ReturnsJoinedErrorMessages()
        {
            // Arrange
            using var response = CreateResponse("""{"errors":{"Name":["Name is required"],"Age":["Age must be positive"]}}""");

            // Act
            var message = await TestServiceBase.ReadErrorMessage(response, CancellationToken.None);

            // Assert
            Assert.That(message, Is.EqualTo($"Name is required{Environment.NewLine}Age must be positive"));
        }

        [Test]
        public async Task Given_JsonBodyWithEmptyErrorsObject_When_ReadErrorMessageAsyncIsCalled_Then_FallsBackToTitle()
        {
            // Arrange
            using var response = CreateResponse("""{"errors":{},"title":"Validation failed"}""");

            // Act
            var message = await TestServiceBase.ReadErrorMessage(response, CancellationToken.None);

            // Assert
            Assert.That(message, Is.EqualTo("Validation failed"));
        }

        [Test]
        public async Task Given_JsonBodyWithOnlyTitleProperty_When_ReadErrorMessageAsyncIsCalled_Then_ReturnsTitle()
        {
            // Arrange
            using var response = CreateResponse("""{"title":"Not Found","status":404}""");

            // Act
            var message = await TestServiceBase.ReadErrorMessage(response, CancellationToken.None);

            // Assert
            Assert.That(message, Is.EqualTo("Not Found"));
        }

        [Test]
        public async Task Given_JsonBodyWithoutRecognizedProperties_When_ReadErrorMessageAsyncIsCalled_Then_ReturnsRawBody()
        {
            // Arrange
            var body = """{"code":"E123"}""";
            using var response = CreateResponse(body);

            // Act
            var message = await TestServiceBase.ReadErrorMessage(response, CancellationToken.None);

            // Assert
            Assert.That(message, Is.EqualTo(body));
        }

        [Test]
        public async Task Given_MalformedJsonBody_When_ReadErrorMessageAsyncIsCalled_Then_ReturnsRawBody()
        {
            // Arrange
            var body = "{not valid json";
            using var response = CreateResponse(body);

            // Act
            var message = await TestServiceBase.ReadErrorMessage(response, CancellationToken.None);

            // Assert
            Assert.That(message, Is.EqualTo(body));
        }

        private static HttpResponseMessage CreateResponse(string body) =>
            new(HttpStatusCode.BadRequest)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
    }
}
