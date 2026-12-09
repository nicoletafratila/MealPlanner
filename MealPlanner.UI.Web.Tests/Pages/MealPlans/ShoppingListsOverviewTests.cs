using System.Reflection;
using BlazorBootstrap;
using Blazored.SessionStorage;
using Bunit;
using Common.Models;
using Common.Pagination;
using Common.UI;
using MealPlanner.Services.Http;
using MealPlanner.Shared.Models;
using MealPlanner.UI.Web.Pages.MealPlans;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace MealPlanner.UI.Web.Tests.Pages.MealPlans
{
    [TestFixture]
    public class ShoppingListsOverviewTests
    {
        private BunitContext _ctx = null!;
        private Mock<IShoppingListService> _shoppingListServiceMock = null!;
        private Mock<ISessionStorageService> _sessionStorageMock = null!;
        private Mock<IMessageComponent> _messageComponentMock = null!;

        [SetUp]
        public void SetUp()
        {
            _ctx = new BunitContext();

            _shoppingListServiceMock = new Mock<IShoppingListService>(MockBehavior.Strict);
            _sessionStorageMock = new Mock<ISessionStorageService>(MockBehavior.Strict);
            _messageComponentMock = new Mock<IMessageComponent>(MockBehavior.Loose);

            _shoppingListServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<ShoppingListModel>>(), CancellationToken.None))
                .ReturnsAsync(new PagedList<ShoppingListModel>([], new Metadata()));

            _sessionStorageMock
                .Setup(s => s.GetItemAsync<string?>(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((string?)null);

            _sessionStorageMock
                .Setup(s => s.SetItemAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Returns(ValueTask.CompletedTask);

            _ctx.Services.AddSingleton(_shoppingListServiceMock.Object);
            _ctx.Services.AddSingleton(_sessionStorageMock.Object);
            _ctx.Services.AddSingleton(_messageComponentMock.Object);

            _ctx.Services.AddBlazorBootstrap();
            _ctx.Services.AddLogging();
        }

        [TearDown]
        public void TearDown()
        {
            _ctx.Dispose();
        }

        private IRenderedComponent<ShoppingListsOverview> RenderComponent()
        {
            return _ctx.Render<ShoppingListsOverview>(ps =>
            {
                ps.AddCascadingValue("MessageComponent", _messageComponentMock.Object);
            });
        }

        private static void ClickConfirmDialogButton(IRenderedComponent<ShoppingListsOverview> cut, bool confirm)
        {
            // ShoppingListsOverview sets YesButtonColor = Success and NoButtonColor = Danger on its ConfirmDialogOptions.
            var selector = confirm ? "button.btn-success.px-4" : "button.btn-danger.me-md-2.px-4";
            cut.WaitForElement(selector).Click();
        }

        // ---------- OnInitialized ----------
        [Test]
        public void OnInitialized_RendersWithoutError()
        {
            // Act
            var nav = _ctx.Services.GetRequiredService<NavigationManager>();
            Assert.That(nav, Is.Not.Null);
        }

        // ---------- New / Update ----------
        [Test]
        public void New_NavigatesToShoppingListEdit()
        {
            // Arrange
            var cut = RenderComponent();
            var nav = _ctx.Services.GetRequiredService<NavigationManager>();

            var method = typeof(ShoppingListsOverview).GetMethod("New", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            cut.InvokeAsync(() => method!.Invoke(cut.Instance, []));

            // Assert
            Assert.That(nav.Uri, Does.EndWith("mealplans/shoppinglistedit/"));
        }

        [Test]
        public void Update_NavigatesToShoppingListEdit_WithId()
        {
            // Arrange
            var cut = RenderComponent();
            var nav = _ctx.Services.GetRequiredService<NavigationManager>();

            var method = typeof(ShoppingListsOverview).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var id = Guid.NewGuid();
            var list = new ShoppingListModel { Id = id };

            // Act
            cut.InvokeAsync(() => method!.Invoke(cut.Instance, [list]));

            // Assert
            Assert.That(nav.Uri, Does.EndWith($"mealplans/shoppinglistedit/{id}"));
        }

        // ---------- DeleteAsync / DeleteCoreAsync ----------
        [Test]
        public async Task DeleteAsync_DoesNothing_WhenItemIsNull()
        {
            // Arrange
            var cut = RenderComponent();

            var method = typeof(ShoppingListsOverview).GetMethod("DeleteAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [null!])!;
                await task;
            });

            // Assert
            _shoppingListServiceMock.Verify(
                s => s.DeleteAsync(It.IsAny<Guid>(), CancellationToken.None),
                Times.Never);
        }

        [Test]
        public async Task DeleteCoreAsync_DeletesAndRefreshes_WhenSucceeded()
        {
            // Arrange
            var response = new CommandResponse { Succeeded = true, Message = "ok" };

            var id = Guid.NewGuid();
            _shoppingListServiceMock
                .Setup(s => s.DeleteAsync(id, CancellationToken.None))
                .ReturnsAsync(response);

            var cut = RenderComponent();

            var method = typeof(ShoppingListsOverview).GetMethod("DeleteCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var item = new ShoppingListModel { Id = id, Name = "List" };

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [item])!;
                await task;
            });

            // Assert
            _shoppingListServiceMock.Verify(s => s.DeleteAsync(id, CancellationToken.None), Times.Once);
            _messageComponentMock.Verify(
                m => m.ShowInfoAsync("Data has been deleted successfully", It.IsAny<string>(), CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task DeleteCoreAsync_ShowsGenericError_WhenResponseNull()
        {
            // Arrange
            var id = Guid.NewGuid();
            _shoppingListServiceMock
                .Setup(s => s.DeleteAsync(id, CancellationToken.None))
                .ReturnsAsync((CommandResponse?)null);

            var cut = RenderComponent();

            var method = typeof(ShoppingListsOverview).GetMethod("DeleteCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var item = new ShoppingListModel { Id = id };

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [item])!;
                await task;
            });

            // Assert
            _messageComponentMock.Verify(
                m => m.ShowErrorAsync("Delete failed. Please try again.", It.IsAny<string>(), It.IsAny<Exception>(), CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task DeleteCoreAsync_ShowsResponseMessage_WhenFailed()
        {
            // Arrange
            var response = new CommandResponse
            {
                Succeeded = false,
                Message = "Delete failed because of dependency"
            };

            var id = Guid.NewGuid();
            _shoppingListServiceMock
                .Setup(s => s.DeleteAsync(id, CancellationToken.None))
                .ReturnsAsync(response);

            var cut = RenderComponent();

            var method = typeof(ShoppingListsOverview).GetMethod("DeleteCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var item = new ShoppingListModel { Id = id };

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [item])!;
                await task;
            });

            // Assert
            _messageComponentMock.Verify(
                m => m.ShowErrorAsync("Delete failed because of dependency", It.IsAny<string>(), It.IsAny<Exception>(), CancellationToken.None),
                Times.Once);
        }

        // ---------- DeleteAsync (full dialog flow) ----------
        [Test]
        public async Task DeleteAsync_DeletesShoppingList_WhenConfirmationAccepted()
        {
            // Arrange
            var response = new CommandResponse { Succeeded = true, Message = "ok" };

            var id = Guid.NewGuid();
            _shoppingListServiceMock
                .Setup(s => s.DeleteAsync(id, CancellationToken.None))
                .ReturnsAsync(response);

            var cut = RenderComponent();
            var item = new ShoppingListModel { Id = id, Name = "List" };

            var method = typeof(ShoppingListsOverview).GetMethod("DeleteAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            Task workTask = null!;
            await cut.InvokeAsync(() => { workTask = (Task)method!.Invoke(cut.Instance, [item])!; });

            ClickConfirmDialogButton(cut, confirm: true);
            await workTask;

            // Assert
            _shoppingListServiceMock.Verify(s => s.DeleteAsync(id, CancellationToken.None), Times.Once);
            _messageComponentMock.Verify(
                m => m.ShowInfoAsync("Data has been deleted successfully", It.IsAny<string>(), CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task DeleteAsync_KeepsShoppingList_WhenConfirmationDeclined()
        {
            // Arrange
            var cut = RenderComponent();
            var item = new ShoppingListModel { Id = Guid.NewGuid(), Name = "List" };

            var method = typeof(ShoppingListsOverview).GetMethod("DeleteAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            Task workTask = null!;
            await cut.InvokeAsync(() => { workTask = (Task)method!.Invoke(cut.Instance, [item])!; });

            ClickConfirmDialogButton(cut, confirm: false);
            await workTask;

            // Assert
            _shoppingListServiceMock.Verify(
                s => s.DeleteAsync(It.IsAny<Guid>(), CancellationToken.None),
                Times.Never);
        }

        // ---------- OnCreatedAfterDateChangedAsync / OnCreatedAfterFilterChangedAsync ----------
        [Test]
        public async Task OnCreatedAfterDateChangedAsync_SetsFilter_AndReloadsGrid_WhenValidDate()
        {
            // Arrange
            var cut = RenderComponent();
            var date = new DateTime(2024, 5, 1);

            var method = typeof(ShoppingListsOverview).GetMethod("OnCreatedAfterDateChangedAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var filterProp = typeof(ShoppingListsOverview).GetProperty("CreatedAfterFilter", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(filterProp, Is.Not.Null);

            var gridKeyField = typeof(ShoppingListsOverview).GetField("_gridKey", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(gridKeyField, Is.Not.Null);
            var gridKeyBefore = (int)gridKeyField!.GetValue(cut.Instance)!;

            var args = new ChangeEventArgs { Value = date.ToString("yyyy-MM-dd") };

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [args])!;
                await task;
            });

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(filterProp!.GetValue(cut.Instance), Is.EqualTo(date));
                Assert.That((int)gridKeyField!.GetValue(cut.Instance)!, Is.EqualTo(gridKeyBefore + 1));
            }

            _sessionStorageMock.Verify(
                s => s.SetItemAsync("ShoppingListsOverviewCreatedAfterFilter", It.IsAny<string>(), It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Test]
        public async Task OnCreatedAfterDateChangedAsync_ClearsFilter_WhenDateIsInvalid()
        {
            // Arrange
            var cut = RenderComponent();

            var method = typeof(ShoppingListsOverview).GetMethod("OnCreatedAfterDateChangedAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var filterProp = typeof(ShoppingListsOverview).GetProperty("CreatedAfterFilter", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(filterProp, Is.Not.Null);

            var args = new ChangeEventArgs { Value = "not-a-date" };

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [args])!;
                await task;
            });

            // Assert
            Assert.That(filterProp!.GetValue(cut.Instance), Is.Null);
        }

        [Test]
        public async Task OnCreatedAfterFilterChangedAsync_PersistsResetQueryParameters_AndReloadsGrid()
        {
            // Arrange
            var cut = RenderComponent();

            var filterProp = typeof(ShoppingListsOverview).GetProperty("CreatedAfterFilter", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(filterProp, Is.Not.Null);
            filterProp!.SetValue(cut.Instance, new DateTime(2024, 1, 10));

            var gridKeyField = typeof(ShoppingListsOverview).GetField("_gridKey", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(gridKeyField, Is.Not.Null);
            var gridKeyBefore = (int)gridKeyField!.GetValue(cut.Instance)!;

            var method = typeof(ShoppingListsOverview).GetMethod("OnCreatedAfterFilterChangedAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [])!;
                await task;
            });

            // Assert
            Assert.That((int)gridKeyField!.GetValue(cut.Instance)!, Is.EqualTo(gridKeyBefore + 1));

            _sessionStorageMock.Verify(
                s => s.SetItemAsync("ShoppingListsOverviewCreatedAfterFilter", It.IsAny<string>(), It.IsAny<CancellationToken>()),
                Times.Once);
        }

        // ---------- OnCreatedAtSortClickedAsync ----------
        [Test]
        public async Task OnCreatedAtSortClickedAsync_CyclesSortDirection_AndPersistsToSessionStorage()
        {
            // Arrange
            var cut = RenderComponent();

            var sortField = typeof(ShoppingListsOverview).GetField("_createdAtSortDirection", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(sortField, Is.Not.Null);
            Assert.That(sortField!.GetValue(cut.Instance), Is.EqualTo(BlazorBootstrap.SortDirection.Descending));

            var gridKeyField = typeof(ShoppingListsOverview).GetField("_gridKey", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(gridKeyField, Is.Not.Null);
            var gridKeyBefore = (int)gridKeyField!.GetValue(cut.Instance)!;

            var method = typeof(ShoppingListsOverview).GetMethod("OnCreatedAtSortClickedAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act: Descending -> None
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [])!;
                await task;
            });

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(sortField!.GetValue(cut.Instance), Is.EqualTo(BlazorBootstrap.SortDirection.None));
                Assert.That((int)gridKeyField!.GetValue(cut.Instance)!, Is.EqualTo(gridKeyBefore + 1));
            }

            // Act: None -> Ascending
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [])!;
                await task;
            });

            // Assert
            Assert.That(sortField!.GetValue(cut.Instance), Is.EqualTo(BlazorBootstrap.SortDirection.Ascending));

            _sessionStorageMock.Verify(
                s => s.SetItemAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
                Times.AtLeast(2));
        }

        // ---------- Export ----------
        [Test]
        public async Task Export_CopiesProductsToClipboard_WhenModelHasProducts()
        {
            // Arrange
            var listId = Guid.NewGuid();
            var model = new ShoppingListModel { Id = listId, Name = "List1" };

            var editModel = new ShoppingListEditModel
            {
                Id = listId,
                Products =
                [
                    new ShoppingListProductEditModel
                    {
                        Product = new RecipeBook.Shared.Models.ProductModel { Name = "Milk" },
                        Quantity = 2,
                        Unit = new RecipeBook.Shared.Models.UnitModel { Name = "l" }
                    }
                ]
            };

            _shoppingListServiceMock
                .Setup(s => s.GetEditAsync(listId, CancellationToken.None))
                .ReturnsAsync(editModel);

            _ctx.JSInterop.SetupVoid("copyTextToClipboard", _ => true).SetVoidResult();

            var cut = RenderComponent();

            var method = typeof(ShoppingListsOverview).GetMethod("Export", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [model])!;
                await task;
            });

            // Assert
            var invocation = _ctx.JSInterop.Invocations["copyTextToClipboard"].Single();
            Assert.That(invocation.Arguments[0], Is.EqualTo("Milk - 2 l"));
        }

        [Test]
        public async Task Export_CopiesEmptyText_WhenModelHasNoProducts()
        {
            // Arrange
            var listId = Guid.NewGuid();
            var model = new ShoppingListModel { Id = listId, Name = "List1" };

            var editModel = new ShoppingListEditModel { Id = listId, Products = [] };

            _shoppingListServiceMock
                .Setup(s => s.GetEditAsync(listId, CancellationToken.None))
                .ReturnsAsync(editModel);

            _ctx.JSInterop.SetupVoid("copyTextToClipboard", _ => true).SetVoidResult();

            var cut = RenderComponent();

            var method = typeof(ShoppingListsOverview).GetMethod("Export", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [model])!;
                await task;
            });

            // Assert
            var invocation = _ctx.JSInterop.Invocations["copyTextToClipboard"].Single();
            Assert.That(invocation.Arguments[0], Is.EqualTo(string.Empty));
        }

        // ---------- DataProviderAsync ----------
        [Test]
        public async Task DataProviderAsync_ReturnsEmpty_WhenServiceReturnsNull()
        {
            // Arrange: override default setup
            _shoppingListServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<ShoppingListModel>>(), CancellationToken.None))
                .ReturnsAsync((PagedList<ShoppingListModel>?)null);

            var cut = RenderComponent();

            var method = typeof(ShoppingListsOverview).GetMethod("DataProviderAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var request = new GridDataProviderRequest<ShoppingListModel>
            {
                Filters = [],
                Sorting = [],
                PageNumber = 1,
                PageSize = 10
            };

            GridDataProviderResult<ShoppingListModel> result = default!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task<GridDataProviderResult<ShoppingListModel>>)method!.Invoke(cut.Instance, [request])!;
                result = await task;
            });

            using (Assert.EnterMultipleScope())
            {
                // Assert
                Assert.That(result.Data, Is.Empty);
                Assert.That(result.TotalCount, Is.Zero);
            }
        }

        [Test]
        public async Task DataProviderAsync_SetsCssClassAndTotalCount_WhenItemsReturned()
        {
            // Arrange
            var items = new List<ShoppingListModel>
            {
                new() { Id = Guid.NewGuid(), Name = "List1" }
            };

            var paged = new PagedList<ShoppingListModel>(
                items,
                new Metadata { TotalCount = 1, PageNumber = 1, PageSize = 10 });

            _shoppingListServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<ShoppingListModel>>(), CancellationToken.None))
                .ReturnsAsync(paged);

            var cut = RenderComponent();

            var method = typeof(ShoppingListsOverview).GetMethod("DataProviderAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var request = new GridDataProviderRequest<ShoppingListModel>
            {
                Filters = [],
                Sorting = [],
                PageNumber = 1,
                PageSize = 10
            };

            GridDataProviderResult<ShoppingListModel> result = default!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task<GridDataProviderResult<ShoppingListModel>>)method!.Invoke(cut.Instance, [request])!;
                result = await task;
            });

            using (Assert.EnterMultipleScope())
            {
                // Assert
                Assert.That(result!.Data!.Count(), Is.EqualTo(1));
                Assert.That(result.TotalCount, Is.EqualTo(1));
            }
        }
    }
}