using FluentValidation;

namespace MealPlanner.Api.Features.MealPlan.Queries.GetPdf
{
    /// <summary>
    /// Validates GetPdfQuery.
    /// </summary>
    public class GetPdfQueryValidator : AbstractValidator<GetPdfQuery>
    {
        public GetPdfQueryValidator()
        {
            RuleFor(x => x.Model)
                .NotNull()
                .WithMessage(Resources.MealPlanMessages.ModelRequired);
        }
    }
}
