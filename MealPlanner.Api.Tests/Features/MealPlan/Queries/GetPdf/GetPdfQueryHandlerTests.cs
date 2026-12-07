using Common.Services.Pdf;
using MealPlanner.Api.Features.MealPlan.Queries.GetPdf;
using MealPlanner.Shared.Models;
using Moq;

namespace MealPlanner.Api.Tests.Features.MealPlan.Queries.GetPdf
{
    [TestFixture]
    public class GetPdfQueryHandlerTests
    {
        private Mock<IPdfBuilder<MealPlanEditModel>> _pdfBuilderMock = null!;
        private GetPdfQueryHandler _handler = null!;

        [SetUp]
        public void SetUp()
        {
            _pdfBuilderMock = new Mock<IPdfBuilder<MealPlanEditModel>>(MockBehavior.Strict);
            _handler = new GetPdfQueryHandler(_pdfBuilderMock.Object);
        }

        [Test]
        public void Ctor_NullPdfBuilder_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _ = new GetPdfQueryHandler(null!));
        }

        [Test]
        public async Task Handle_NullRequest_ThrowsArgumentNullException()
        {
            await Assert.ThrowsAsync<ArgumentNullException>(async () =>
                await _handler.Handle(null!, CancellationToken.None));
        }

        [Test]
        public async Task Handle_NullModel_ThrowsArgumentNullException()
        {
            var query = new GetPdfQuery { Model = null! };

            await Assert.ThrowsAsync<ArgumentNullException>(async () =>
                await _handler.Handle(query, CancellationToken.None));
        }

        [Test]
        public async Task Handle_ValidModel_ReturnsBytesFromBuilder()
        {
            var model = new MealPlanEditModel { Id = Guid.NewGuid(), Name = "Week 1" };
            var query = new GetPdfQuery { Model = model };
            var expectedBytes = new byte[] { 1, 2, 3 };

            _pdfBuilderMock
                .Setup(b => b.Build(model))
                .Returns(expectedBytes);

            var result = await _handler.Handle(query, CancellationToken.None);

            Assert.That(result, Is.SameAs(expectedBytes));
            _pdfBuilderMock.Verify(b => b.Build(model), Times.Once);
        }
    }
}
