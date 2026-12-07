using MealPlanner.Shared.Models;
using MediatR;

namespace MealPlanner.Api.Features.MealPlan.Queries.GetPdf
{
    /// <summary>
    /// Query to render a meal plan as a printable PDF.
    /// </summary>
    public class GetPdfQuery : IRequest<byte[]>
    {
        /// <summary>
        /// The meal plan edit model to render, as currently held by the caller (may be unsaved).
        /// </summary>
        public MealPlanEditModel? Model { get; set; }

        public GetPdfQuery()
        {
        }

        public GetPdfQuery(MealPlanEditModel model)
        {
            Model = model ?? throw new ArgumentNullException(nameof(model));
        }
    }
}
