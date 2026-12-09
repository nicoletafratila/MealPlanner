using System.Reflection;
using BlazorBootstrap;
using Bunit;
using Common.Pagination;
using Common.UI;
using MealPlanner.UI.Web.Pages.RecipeBooks;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using RecipeBook.Services.Http;
using RecipeBook.Shared.Models;

namespace MealPlanner.UI.Web.Tests.Pages.RecipeBooks
{
    [TestFixture]
    public class RecipeCategoriesOverviewTests
    {
        private const string EditBaseUrl = "recipebooks/recipecategoryedit/";

        private BunitContext _ctx = null!;
        private Mock<IRecipeCategoryService> _serviceMock = null!;
        private Mock<IMessageComponent> _messageMock = null!;

        [SetUp]
        public void SetUp()
        {
            _ctx = new BunitContext();

            _serviceMock = new Mock<IRecipeCategoryService>(MockBehavior.Strict);
            _messageMock = new Mock<IMessageComponent>(MockBehavior.Loose);

            _ctx.Services.AddSingleton(_serviceMock.Object);

            _ctx.Services.AddScoped<BreadcrumbService>();
            _ctx.Services.AddScoped<ModalService>();
            _ctx.Services.AddScoped<PreloadService>();

            _ctx.JSInterop.SetupVoid("window.blazorBootstrap.dropdown.initialize", _ => true);
            _ctx.JSInterop.SetupVoid("window.blazorBootstrap.confirmDialog.show", _ => true);

            _serviceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<RecipeCategoryModel>>(), CancellationToken.None))
                .ReturnsAsync(new PagedList<RecipeCategoryModel>([], new Metadata()));
        }

        [TearDown]
        public void TearDown()
        {
            _ctx.Dispose();
            _serviceMock.Reset();
            _messageMock.Reset();
        }

        private IRenderedComponent<RecipeCategoriesOverview> RenderWithMessageComponent()
        {
            return _ctx.Render<RecipeCategoriesOverview>(parameters =>
            {
                parameters.AddCascadingValue("MessageComponent", _messageMock.Object);
            });
        }

        private static void ClickConfirmDialogButton(IRenderedComponent<RecipeCategoriesOverview> cut, bool confirm)
        {
            // RecipeCategoriesOverview sets YesButtonColor = Success and NoButtonColor = Danger on its ConfirmDialogOptions.
            var selector = confirm ? "button.btn-success.px-4" : "button.btn-danger.me-md-2.px-4";
            cut.WaitForElement(selector).Click();
        }

        // ---------- Navigation ----------
        [Test]
        public void New_NavigatesToEditPage_WithNoId()
        {
            var navManager = _ctx.Services.GetRequiredService<NavigationManager>();
            var cut = RenderWithMessageComponent();

            cut.InvokeAsync(() =>
            {
                var m = typeof(RecipeCategoriesOverview).GetMethod("New", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(m, Is.Not.Null);
                m!.Invoke(cut.Instance, []);
            });

            Assert.That(navManager.Uri, Does.EndWith(EditBaseUrl));
        }

        [Test]
        public void Update_NavigatesToEditPage_WithId()
        {
            var navManager = _ctx.Services.GetRequiredService<NavigationManager>();
            var cut = RenderWithMessageComponent();

            var method = typeof(RecipeCategoriesOverview).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var id = Guid.NewGuid();
            var model = new RecipeCategoryModel { Id = id };

            cut.InvokeAsync(() => method!.Invoke(cut.Instance, [model]));

            Assert.That(navManager.Uri, Does.EndWith($"{EditBaseUrl}{id}"));
        }

        // ---------- DeleteCoreAsync ----------
        [Test]
        public async Task DeleteCoreAsync_WhenDeleteSucceeds_ShowsInfo_AndRefreshes()
        {
            var category = new RecipeCategoryModel { Id = Guid.NewGuid() };

            _serviceMock
                .Setup(s => s.DeleteAsync(category.Id, CancellationToken.None))
                .ReturnsAsync(new Common.Models.CommandResponse { Succeeded = true });

            var cut = RenderWithMessageComponent();

            var method = typeof(RecipeCategoriesOverview).GetMethod("DeleteCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [category])!;
                await task;
            });

            _messageMock.Verify(m => m.ShowInfoAsync("Data has been deleted successfully", It.IsAny<string>(), CancellationToken.None), Times.Once);
            _serviceMock.Verify(s => s.DeleteAsync(category.Id, CancellationToken.None), Times.Once);
        }

        [Test]
        public async Task DeleteCoreAsync_WhenDeleteFails_ShowsError()
        {
            var category = new RecipeCategoryModel { Id = Guid.NewGuid() };
            var response = new Common.Models.CommandResponse
            {
                Succeeded = false,
                Message = "delete failed"
            };

            _serviceMock
                .Setup(s => s.DeleteAsync(category.Id, CancellationToken.None))
                .ReturnsAsync(response);

            var cut = RenderWithMessageComponent();

            var method = typeof(RecipeCategoriesOverview).GetMethod("DeleteCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [category])!;
                await task;
            });

            _messageMock.Verify(m => m.ShowErrorAsync("delete failed", It.IsAny<string>(), It.IsAny<Exception>(), CancellationToken.None), Times.Once);
        }

        // ---------- DeleteAsync ----------
        [Test]
        public async Task DeleteAsync_DoesNothing_WhenItemIsNull()
        {
            var cut = RenderWithMessageComponent();

            var method = typeof(RecipeCategoriesOverview).GetMethod("DeleteAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [null!])!;
                await task;
            });

            _serviceMock.Verify(s => s.DeleteAsync(It.IsAny<Guid>(), CancellationToken.None), Times.Never);
        }

        [Test]
        public async Task DeleteAsync_WhenConfirmed_DeletesCategory_AndShowsInfo()
        {
            var category = new RecipeCategoryModel { Id = Guid.NewGuid() };

            _serviceMock
                .Setup(s => s.DeleteAsync(category.Id, CancellationToken.None))
                .ReturnsAsync(new Common.Models.CommandResponse { Succeeded = true });

            var cut = RenderWithMessageComponent();

            var method = typeof(RecipeCategoriesOverview).GetMethod("DeleteAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            Task workTask = null!;
            await cut.InvokeAsync(() => { workTask = (Task)method!.Invoke(cut.Instance, [category])!; });
            ClickConfirmDialogButton(cut, confirm: true);
            await workTask;

            _serviceMock.Verify(s => s.DeleteAsync(category.Id, CancellationToken.None), Times.Once);
            _messageMock.Verify(m => m.ShowInfoAsync("Data has been deleted successfully", It.IsAny<string>(), CancellationToken.None), Times.Once);
        }

        [Test]
        public async Task DeleteAsync_WhenCancelled_DoesNotDeleteCategory()
        {
            var category = new RecipeCategoryModel { Id = Guid.NewGuid() };

            var cut = RenderWithMessageComponent();

            var method = typeof(RecipeCategoriesOverview).GetMethod("DeleteAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            Task workTask = null!;
            await cut.InvokeAsync(() => { workTask = (Task)method!.Invoke(cut.Instance, [category])!; });
            ClickConfirmDialogButton(cut, confirm: false);
            await workTask;

            _serviceMock.Verify(s => s.DeleteAsync(It.IsAny<Guid>(), CancellationToken.None), Times.Never);
        }

        // ---------- SaveAsync ----------
        [Test]
        public async Task SaveAsync_WhenSaveSucceeds_ShowsInfo_AndRefreshes()
        {
            var categories = new List<RecipeCategoryModel>
            {
                new() { Id = Guid.NewGuid() },
                new() { Id = Guid.NewGuid() }
            };

            _serviceMock
              .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<RecipeCategoryModel>>(), CancellationToken.None))
              .ReturnsAsync(new PagedList<RecipeCategoryModel>(
                  categories, new Metadata()));

            _serviceMock
                .Setup(s => s.UpdateAsync(It.IsAny<IList<RecipeCategoryModel>>(), CancellationToken.None))
                .ReturnsAsync(new Common.Models.CommandResponse { Succeeded = true });

            var cut = RenderWithMessageComponent();

            var saveMethod = typeof(RecipeCategoriesOverview).GetMethod("SaveAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(saveMethod, Is.Not.Null);

            await cut.InvokeAsync(async () =>
            {
                var task = (Task)saveMethod!.Invoke(cut.Instance, [])!;
                await task;
            });

            _messageMock.Verify(m => m.ShowInfoAsync("Data has been saved successfully", It.IsAny<string>(), CancellationToken.None), Times.Once);
            _serviceMock.Verify(s => s.UpdateAsync(It.IsAny<IList<RecipeCategoryModel>>(), CancellationToken.None), Times.Once);
        }

        // ---------- MoveUp / MoveDown ----------
        [Test]
        public void MoveUp_MovesItemUpAndUpdatesIndexes()
        {
            var categories = new List<RecipeCategoryModel>
            {
                new() { Id = Guid.NewGuid() },
                new() { Id = Guid.NewGuid() },
                new() { Id = Guid.NewGuid() }
            };

            _serviceMock
              .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<RecipeCategoryModel>>(), CancellationToken.None))
              .ReturnsAsync(new PagedList<RecipeCategoryModel>(
                  categories, new Metadata()));

            var cut = RenderWithMessageComponent();

            var moveUp = typeof(RecipeCategoriesOverview).GetMethod(
                "MoveUp", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(moveUp, Is.Not.Null);

            var secondItem = categories[1];

            cut.InvokeAsync(() => moveUp!.Invoke(cut.Instance, [secondItem]));

            // After move up, secondItem should be at index 0
            var instanceCategories = cut.Instance.Categories;
            Assert.That(instanceCategories[0].Id, Is.EqualTo(secondItem.Id));
        }

        [Test]
        public void MoveDown_MovesItemDownAndUpdatesIndexes()
        {
            var categories = new List<RecipeCategoryModel>
            {
                new() { Id = Guid.NewGuid() },
                new() { Id = Guid.NewGuid() },
                new() { Id = Guid.NewGuid() }
            };

            _serviceMock
              .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<RecipeCategoryModel>>(), CancellationToken.None))
              .ReturnsAsync(new PagedList<RecipeCategoryModel>(
                  categories, new Metadata()));

            var cut = RenderWithMessageComponent();

            var moveDown = typeof(RecipeCategoriesOverview).GetMethod("MoveDown", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(moveDown, Is.Not.Null);

            var firstItem = categories[0];

            cut.InvokeAsync(() => moveDown!.Invoke(cut.Instance, [firstItem]));

            var instanceCategories = cut.Instance.Categories;
            Assert.That(instanceCategories[1].Id, Is.EqualTo(firstItem.Id));
        }

        // ---------- MoveToTop / MoveToBottom ----------
        [Test]
        public void MoveToTop_MovesItemToStart()
        {
            var categories = new List<RecipeCategoryModel>
            {
                new() { Id = Guid.NewGuid() },
                new() { Id = Guid.NewGuid() },
                new() { Id = Guid.NewGuid() }
            };

            _serviceMock
              .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<RecipeCategoryModel>>(), CancellationToken.None))
              .ReturnsAsync(new PagedList<RecipeCategoryModel>(
                  categories, new Metadata()));

            var cut = RenderWithMessageComponent();

            var moveToTop = typeof(RecipeCategoriesOverview).GetMethod("MoveToTop", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(moveToTop, Is.Not.Null);

            var lastItem = categories[2];

            cut.InvokeAsync(() => moveToTop!.Invoke(cut.Instance, [lastItem]));

            var instanceCategories = cut.Instance.Categories;
            Assert.That(instanceCategories[0].Id, Is.EqualTo(lastItem.Id));
        }

        [Test]
        public void MoveToBottom_MovesItemToEnd()
        {
            var categories = new List<RecipeCategoryModel>
            {
                new() { Id = Guid.NewGuid() },
                new() { Id = Guid.NewGuid() },
                new() { Id = Guid.NewGuid() }
            };

            _serviceMock
              .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<RecipeCategoryModel>>(), CancellationToken.None))
              .ReturnsAsync(new PagedList<RecipeCategoryModel>(
                  categories, new Metadata()));

            var cut = RenderWithMessageComponent();

            var moveToBottom = typeof(RecipeCategoriesOverview).GetMethod("MoveToBottom", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(moveToBottom, Is.Not.Null);

            var firstItem = categories[0];

            cut.InvokeAsync(() => moveToBottom!.Invoke(cut.Instance, [firstItem]));

            var instanceCategories = cut.Instance.Categories;
            Assert.That(instanceCategories[2].Id, Is.EqualTo(firstItem.Id));
        }

        // ---------- OnReorderAsync (drag-and-drop) ----------
        [Test]
        public void OnReorderAsync_MovesDraggedItemBeforeTarget()
        {
            var categories = new List<RecipeCategoryModel>
            {
                new() { Id = Guid.NewGuid() },
                new() { Id = Guid.NewGuid() },
                new() { Id = Guid.NewGuid() }
            };

            _serviceMock
              .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<RecipeCategoryModel>>(), CancellationToken.None))
              .ReturnsAsync(new PagedList<RecipeCategoryModel>(
                  categories, new Metadata()));

            var cut = RenderWithMessageComponent();

            var onReorder = typeof(RecipeCategoriesOverview).GetMethod("OnReorderAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(onReorder, Is.Not.Null);

            var draggedItem = categories[0];
            var targetItem = categories[2];

            cut.InvokeAsync(() => onReorder!.Invoke(cut.Instance, [(draggedItem, targetItem)]));

            var instanceCategories = cut.Instance.Categories;
            Assert.That(instanceCategories[1].Id, Is.EqualTo(draggedItem.Id));
        }
    }
}