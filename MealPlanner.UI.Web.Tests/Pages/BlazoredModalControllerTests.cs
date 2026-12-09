using System.Reflection;
using Blazored.Modal;
using Blazored.Modal.Services;
using Bunit;
using Common.Pagination;
using MealPlanner.UI.Web.Pages;
using MealPlanner.UI.Web.Shared;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using RecipeBook.Services.Http;
using RecipeBook.Shared.Models;

namespace MealPlanner.UI.Web.Tests.Pages
{
    [TestFixture]
    public class BlazoredModalControllerTests
    {
        private BunitContext _ctx = null!;
        private Mock<IRecipeCategoryService> _categoryServiceMock = null!;
        private Mock<IRecipeService> _recipeServiceMock = null!;

        [SetUp]
        public void SetUp()
        {
            _ctx = new BunitContext();
            _ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            _ctx.JSInterop.SetupModule("./_content/Blazored.Modal/BlazoredModal.razor.js");

            _categoryServiceMock = new Mock<IRecipeCategoryService>(MockBehavior.Strict);
            _recipeServiceMock = new Mock<IRecipeService>(MockBehavior.Strict);

            _categoryServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<RecipeCategoryModel>>()))
                .ReturnsAsync(new PagedList<RecipeCategoryModel>([], new Metadata()));

            _recipeServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<RecipeModel>>(), CancellationToken.None))
                .ReturnsAsync(new PagedList<RecipeModel>([], new Metadata()));

            _ctx.Services.AddSingleton(_categoryServiceMock.Object);
            _ctx.Services.AddSingleton(_recipeServiceMock.Object);
            _ctx.Services.AddBlazoredModal();
        }

        [TearDown]
        public void TearDown()
        {
            _ctx.Dispose();
            _categoryServiceMock.Reset();
            _recipeServiceMock.Reset();
        }

        private (IRenderedComponent<CascadingBlazoredModal> Host, IModalReference ModalRef) ShowModal()
        {
            var cut = _ctx.Render<CascadingBlazoredModal>(parameters =>
                parameters.AddChildContent("<p>host</p>"));

            var modalService = _ctx.Services.GetRequiredService<IModalService>();
            var modalRef = modalService.Show<BlazoredModalInstanceWrapper>("Test");
            cut.Render();

            return (cut, modalRef);
        }

        private static IModalController GetController(IRenderedComponent<CascadingBlazoredModal> host)
        {
            var wrapper = host.FindComponent<BlazoredModalInstanceWrapper>();
            var field = typeof(BlazoredModalInstanceWrapper).GetField("_controller", BindingFlags.Instance | BindingFlags.NonPublic)!;
            return (IModalController)field.GetValue(wrapper.Instance)!;
        }

        [Test]
        public async Task CloseAsync_DismissesModal_WithConfirmedResultAndData()
        {
            // Arrange
            var (host, modalRef) = ShowModal();
            var controller = GetController(host);

            // Act
            await host.InvokeAsync(() => controller.CloseAsync("done"));

            // Assert
            var result = await modalRef.Result;
            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Cancelled, Is.False);
                Assert.That(result.Data, Is.EqualTo("done"));
            }
        }

        [Test]
        public async Task CancelAsync_DismissesModal_WithCancelledResult()
        {
            // Arrange
            var (host, modalRef) = ShowModal();
            var controller = GetController(host);

            // Act
            await host.InvokeAsync(() => controller.CancelAsync());

            // Assert
            var result = await modalRef.Result;
            Assert.That(result.Cancelled, Is.True);
        }
    }
}
