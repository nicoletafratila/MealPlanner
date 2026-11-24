using FluentValidation.TestHelper;
using MealPlanner.Api.Features.Shop.Commands.ShareAll;

namespace MealPlanner.Api.Tests.Features.Shop.Commands.ShareAll
{
    [TestFixture]
    public class StartShareAllCommandValidatorTests
    {
        private StartShareAllCommandValidator _validator = null!;

        [SetUp]
        public void SetUp()
        {
            _validator = new StartShareAllCommandValidator();
        }

        [Test]
        public void TargetUserId_Empty_HasValidationError()
        {
            var command = new StartShareAllCommand { TargetUserId = string.Empty };

            var result = _validator.TestValidate(command);

            result.ShouldHaveValidationErrorFor(x => x.TargetUserId);
        }

        [Test]
        public void ValidCommand_HasNoValidationErrors()
        {
            var command = new StartShareAllCommand { TargetUserId = "user2" };

            var result = _validator.TestValidate(command);

            result.ShouldNotHaveAnyValidationErrors();
        }
    }
}
