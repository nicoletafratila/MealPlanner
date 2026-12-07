using Common.Services.Pdf;
using MealPlanner.Shared.Models;
using MediatR;

namespace MealPlanner.Api.Features.MealPlan.Queries.GetPdf
{
    /// <summary>
    /// Handles rendering a meal plan as a printable PDF.
    /// </summary>
    public class GetPdfQueryHandler(IPdfBuilder<MealPlanEditModel> pdfBuilder) : IRequestHandler<GetPdfQuery, byte[]>
    {
        private readonly IPdfBuilder<MealPlanEditModel> _pdfBuilder = pdfBuilder ?? throw new ArgumentNullException(nameof(pdfBuilder));

        public Task<byte[]> Handle(GetPdfQuery request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            ArgumentNullException.ThrowIfNull(request.Model);

            return Task.FromResult(_pdfBuilder.Build(request.Model));
        }
    }
}
