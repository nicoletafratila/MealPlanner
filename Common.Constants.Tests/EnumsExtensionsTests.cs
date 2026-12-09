using Common.Constants.Jobs;
using Common.Constants.Units;

namespace Common.Constants.Tests
{
    [TestFixture]
    public class EnumsExtensionsTests
    {
        [TestCase("Pending", JobStatus.Pending)]
        [TestCase("Running", JobStatus.Running)]
        [TestCase("Completed", JobStatus.Completed)]
        [TestCase("Failed", JobStatus.Failed)]
        public void Given_ValidEnumName_When_ToEnumIsCalled_Then_ReturnsMatchingJobStatus(string value, JobStatus expected)
        {
            // Act
            var result = value.ToEnum<JobStatus>();

            // Assert
            Assert.That(result, Is.EqualTo(expected));
        }

        [TestCase("pending")]
        [TestCase("PENDING")]
        [TestCase("PeNdInG")]
        public void Given_DifferentlyCasedEnumName_When_ToEnumIsCalled_Then_IsCaseInsensitive(string value)
        {
            // Act
            var result = value.ToEnum<JobStatus>();

            // Assert
            Assert.That(result, Is.EqualTo(JobStatus.Pending));
        }

        [TestCase("Weight", UnitType.Weight)]
        [TestCase("Liquid", UnitType.Liquid)]
        [TestCase("Volume", UnitType.Volume)]
        [TestCase("Piece", UnitType.Piece)]
        public void Given_ValidEnumName_When_ToEnumIsCalled_Then_ReturnsMatchingUnitType(string value, UnitType expected)
        {
            // Act
            var result = value.ToEnum<UnitType>();

            // Assert
            Assert.That(result, Is.EqualTo(expected));
        }

        [Test]
        public void Given_UndefinedEnumName_When_ToEnumIsCalled_Then_ThrowsArgumentException()
        {
            // Act & Assert
            Assert.That(
                () => "NotARealStatus".ToEnum<JobStatus>(),
                Throws.ArgumentException);
        }

        [Test]
        public void Given_EmptyString_When_ToEnumIsCalled_Then_ThrowsArgumentException()
        {
            // Act & Assert
            Assert.That(
                () => string.Empty.ToEnum<JobStatus>(),
                Throws.ArgumentException);
        }

        [Test]
        public void Given_WhitespaceString_When_ToEnumIsCalled_Then_ThrowsArgumentException()
        {
            // Act & Assert
            Assert.That(
                () => "   ".ToEnum<JobStatus>(),
                Throws.ArgumentException);
        }

        [Test]
        public void Given_NullString_When_ToEnumIsCalled_Then_ThrowsArgumentNullException()
        {
            // Arrange
            string? value = null;

            // Act & Assert
            Assert.That(
                () => value!.ToEnum<JobStatus>(),
                Throws.TypeOf<ArgumentNullException>());
        }

        [Test]
        public void Given_NumericStringMatchingUnderlyingValue_When_ToEnumIsCalled_Then_ReturnsEnumValue()
        {
            // Act
            var result = "2".ToEnum<UnitType>();

            // Assert
            Assert.That(result, Is.EqualTo(UnitType.Volume));
        }
    }
}
