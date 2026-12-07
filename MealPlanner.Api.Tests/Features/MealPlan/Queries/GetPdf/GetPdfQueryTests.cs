using MealPlanner.Api.Features.MealPlan.Queries.GetPdf;
using MealPlanner.Shared.Models;

namespace MealPlanner.Api.Tests.Features.MealPlan.Queries.GetPdf
{
    [TestFixture]
    public class GetPdfQueryTests
    {
        [Test]
        public void DefaultCtor_InitializesModelToNull()
        {
            var query = new GetPdfQuery();
            Assert.That(query.Model, Is.Null);
        }

        [Test]
        public void Ctor_SetsModel()
        {
            var model = new MealPlanEditModel { Id = Guid.NewGuid(), Name = "Week 1" };

            var query = new GetPdfQuery(model);

            Assert.That(query.Model, Is.SameAs(model));
        }

        [Test]
        public void Ctor_NullModel_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() =>
            {
                _ = new GetPdfQuery(null!);
            });
        }

        [Test]
        public void Can_Set_And_Get_Model()
        {
            var query = new GetPdfQuery();
            var model = new MealPlanEditModel { Id = Guid.NewGuid(), Name = "Week 2" };

            query.Model = model;

            Assert.That(query.Model, Is.SameAs(model));
        }
    }
}
