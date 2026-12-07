using FluentValidation.TestHelper;
using MealPlanner.Api.Features.MealPlan.Queries.GetPdf;
using MealPlanner.Shared.Models;

namespace MealPlanner.Api.Tests.Features.MealPlan.Queries.GetPdf
{
    [TestFixture]
    public class GetPdfQueryValidatorTests
    {
        private GetPdfQueryValidator _validator = null!;

        [SetUp]
        public void SetUp()
        {
            _validator = new GetPdfQueryValidator();
        }

        [Test]
        public void Model_Null_HasValidationError()
        {
            var query = new GetPdfQuery { Model = null! };

            var result = _validator.TestValidate(query);

            result.ShouldHaveValidationErrorFor(x => x.Model);
        }

        [Test]
        public void Model_NotNull_HasNoValidationError()
        {
            var query = new GetPdfQuery
            {
                Model = new MealPlanEditModel { Id = Guid.NewGuid(), Name = "Week 1" }
            };

            var result = _validator.TestValidate(query);

            result.ShouldNotHaveValidationErrorFor(x => x.Model);
        }
    }
}
