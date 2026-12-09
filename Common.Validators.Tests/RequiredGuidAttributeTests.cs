namespace Common.Validators.Tests
{
    [TestFixture]
    public class RequiredGuidAttributeTests
    {
        [Test]
        public void Given_NonEmptyGuid_When_IsValidIsCalled_Then_ReturnsTrue()
        {
            // Arrange
            var attribute = new RequiredGuidAttribute();
            var value = Guid.NewGuid();

            // Act
            var isValid = attribute.IsValid(value);

            // Assert
            Assert.That(isValid, Is.True);
        }

        [Test]
        public void Given_EmptyGuid_When_IsValidIsCalled_Then_ReturnsFalse()
        {
            // Arrange
            var attribute = new RequiredGuidAttribute();

            // Act
            var isValid = attribute.IsValid(Guid.Empty);

            // Assert
            Assert.That(isValid, Is.False);
        }

        [Test]
        public void Given_NullValue_When_IsValidIsCalled_Then_ReturnsFalse()
        {
            // Arrange
            var attribute = new RequiredGuidAttribute();

            // Act
            var isValid = attribute.IsValid(null);

            // Assert
            Assert.That(isValid, Is.False);
        }

        [Test]
        public void Given_NonGuidType_When_IsValidIsCalled_Then_ReturnsFalse()
        {
            // Arrange
            var attribute = new RequiredGuidAttribute();

            // Act
            var isValid = attribute.IsValid("not-a-guid");

            // Assert
            Assert.That(isValid, Is.False);
        }

        [Test]
        public void Given_IntegerValue_When_IsValidIsCalled_Then_ReturnsFalse()
        {
            // Arrange
            var attribute = new RequiredGuidAttribute();

            // Act
            var isValid = attribute.IsValid(42);

            // Assert
            Assert.That(isValid, Is.False);
        }

        [Test]
        public void Given_NoCustomErrorMessageConfigured_When_FormatErrorMessageIsCalled_Then_UsesDefaultResourceMessage()
        {
            // Arrange
            var attribute = new RequiredGuidAttribute();

            // Act
            var message = attribute.FormatErrorMessage("RecipeId");

            // Assert
            Assert.That(message, Is.EqualTo("RecipeId must be selected."));
        }

        [Test]
        public void Given_CustomErrorMessageConfigured_When_FormatErrorMessageIsCalled_Then_UsesCustomMessage()
        {
            // Arrange
            var attribute = new RequiredGuidAttribute
            {
                ErrorMessage = "Custom required guid error"
            };

            // Act
            var message = attribute.FormatErrorMessage("RecipeId");

            // Assert
            Assert.That(message, Is.EqualTo("Custom required guid error"));
        }
    }
}
