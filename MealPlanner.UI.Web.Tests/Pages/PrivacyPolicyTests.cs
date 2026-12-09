using Bunit;
using MealPlanner.UI.Web.Pages;

namespace MealPlanner.UI.Web.Tests.Pages
{
    [TestFixture]
    public class PrivacyPolicyTests
    {
        private BunitContext _ctx = null!;

        [SetUp]
        public void SetUp()
        {
            _ctx = new BunitContext();
        }

        [TearDown]
        public void TearDown() => _ctx.Dispose();

        [Test]
        public void Render_DoesNotThrow_AndDisplaysPageTitle()
        {
            // Arrange & Act
            IRenderedComponent<PrivacyPolicy>? cut = null;
            Assert.DoesNotThrow(() => cut = _ctx.Render<PrivacyPolicy>());

            // Assert
            Assert.That(cut!.Find("h3"), Is.Not.Null);
        }

        [Test]
        public void Render_DisplaysAllContentSections()
        {
            // Arrange & Act
            var cut = _ctx.Render<PrivacyPolicy>();

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(cut.Markup, Does.Contain("privacy-content"));
                Assert.That(cut.FindAll("h5"), Has.Count.EqualTo(8));
                Assert.That(cut.FindAll("p"), Has.Count.GreaterThanOrEqualTo(9));
            }
        }
    }
}
