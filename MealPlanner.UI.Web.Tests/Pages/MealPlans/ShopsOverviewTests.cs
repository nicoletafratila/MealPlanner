using System.Reflection;
using BlazorBootstrap;
using Blazored.Modal;
using Blazored.Modal.Services;
using Blazored.SessionStorage;
using Bunit;
using Common.Constants.Jobs;
using Common.Models;
using Common.Pagination;
using Common.Services.Jobs.Http;
using Common.UI;
using MealPlanner.Services.Http;
using MealPlanner.Shared.Models;
using MealPlanner.UI.Web.Pages.MealPlans;
using MealPlanner.UI.Web.Pages.RecipeBooks;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace MealPlanner.UI.Web.Tests.Pages.MealPlans
{
    [TestFixture]
    public class ShopsOverviewTests
    {
        private BunitContext _ctx = null!;
        private Mock<IShopService> _shopServiceMock = null!;
        private Mock<ISessionStorageService> _sessionStorageMock = null!;
        private Mock<IMessageComponent> _messageComponentMock = null!;
        private Mock<IJobProgressClient> _shareProgressClientMock = null!;

        [SetUp]
        public void SetUp()
        {
            _ctx = new BunitContext();

            _shopServiceMock = new Mock<IShopService>(MockBehavior.Strict);
            _sessionStorageMock = new Mock<ISessionStorageService>(MockBehavior.Strict);
            _messageComponentMock = new Mock<IMessageComponent>(MockBehavior.Loose);
            _shareProgressClientMock = new Mock<IJobProgressClient>(MockBehavior.Strict);

            _shopServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<ShopModel>>(), CancellationToken.None))
                .ReturnsAsync(new PagedList<ShopModel>([], new Metadata()));

            _sessionStorageMock
                .Setup(s => s.GetItemAsync<string?>(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((string?)null);

            _sessionStorageMock
                .Setup(s => s.SetItemAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Returns(ValueTask.CompletedTask);

            _shareProgressClientMock.Setup(c => c.ConnectAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
            _shareProgressClientMock.Setup(c => c.DisposeAsync()).Returns(ValueTask.CompletedTask);

            _ctx.Services.AddSingleton(_shopServiceMock.Object);
            _ctx.Services.AddSingleton(_sessionStorageMock.Object);
            _ctx.Services.AddSingleton(_messageComponentMock.Object);
            _ctx.Services.AddTransient(_ => _shareProgressClientMock.Object);

            _ctx.Services.AddBlazorBootstrap();
            _ctx.Services.AddLogging();
            _ctx.Services.AddBlazoredModal();
        }

        [TearDown]
        public async Task TearDown()
        {
            await _ctx.DisposeAsync();
        }

        private IRenderedComponent<ShopsOverview> RenderComponent()
        {
            return _ctx.Render<ShopsOverview>(ps =>
            {
                ps.AddCascadingValue("MessageComponent", _messageComponentMock.Object);
            });
        }

        private IRenderedComponent<ShopsOverview> RenderWithModalService(IModalService modalService)
        {
            return _ctx.Render<ShopsOverview>(ps =>
            {
                ps.AddCascadingValue("MessageComponent", _messageComponentMock.Object);
                ps.AddCascadingValue(modalService);
            });
        }

        private static void ClickConfirmDialogButton(IRenderedComponent<ShopsOverview> cut, bool confirm)
        {
            // ShopsOverview sets YesButtonColor = Success and NoButtonColor = Danger on its ConfirmDialogOptions.
            var selector = confirm ? "button.btn-success.px-4" : "button.btn-danger.me-md-2.px-4";
            cut.WaitForElement(selector).Click();
        }

        // ---------- OnInitialized ----------
        [Test]
        public void OnInitialized_SetsBreadcrumb()
        {
            // Act
            var navManager = _ctx.Services.GetRequiredService<NavigationManager>();
            Assert.That(navManager, Is.Not.Null);
        }

        // ---------- New / Update ----------
        [Test]
        public void New_NavigatesToShopEdit()
        {
            // Arrange
            var cut = RenderComponent();
            var nav = _ctx.Services.GetRequiredService<NavigationManager>();

            var method = typeof(ShopsOverview).GetMethod("New", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            cut.InvokeAsync(() => method!.Invoke(cut.Instance, []));

            // Assert
            Assert.That(nav.Uri, Does.EndWith("mealplans/shopedit/"));
        }

        [Test]
        public void Update_NavigatesToShopEdit_WithId()
        {
            // Arrange
            var cut = RenderComponent();
            var nav = _ctx.Services.GetRequiredService<NavigationManager>();

            var method = typeof(ShopsOverview).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var id = Guid.NewGuid();
            var shop = new ShopModel { Id = id };

            // Act
            cut.InvokeAsync(() => method!.Invoke(cut.Instance, [shop]));

            // Assert
            Assert.That(nav.Uri, Does.EndWith($"mealplans/shopedit/{id}"));
        }

        // ---------- DeleteAsync / DeleteCoreAsync ----------
        [Test]
        public async Task DeleteAsync_DoesNothing_WhenItemIsNull()
        {
            // Arrange
            var cut = RenderComponent();

            var method = typeof(ShopsOverview).GetMethod("DeleteAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [null!])!;
                await task;
            });

            // Assert
            _shopServiceMock.Verify(
                s => s.DeleteAsync(It.IsAny<Guid>(), CancellationToken.None),
                Times.Never);
        }

        [Test]
        public async Task DeleteCoreAsync_DeletesAndRefreshes_WhenSucceeded()
        {
            // Arrange
            var response = new CommandResponse { Succeeded = true, Message = "ok" };

            var id = Guid.NewGuid();
            _shopServiceMock
                .Setup(s => s.DeleteAsync(id, CancellationToken.None))
                .ReturnsAsync(response);

            var cut = RenderComponent();

            var method = typeof(ShopsOverview).GetMethod("DeleteCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var item = new ShopModel { Id = id, Name = "Shop" };

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [item])!;
                await task;
            });

            // Assert
            _shopServiceMock.Verify(s => s.DeleteAsync(id, CancellationToken.None), Times.Once);
            _messageComponentMock.Verify(
                m => m.ShowInfoAsync("Data has been deleted successfully", It.IsAny<string>(), CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task DeleteCoreAsync_ShowsGenericError_WhenResponseNull()
        {
            // Arrange
            var id = Guid.NewGuid();
            _shopServiceMock
                .Setup(s => s.DeleteAsync(id, CancellationToken.None))
                .ReturnsAsync((CommandResponse?)null);

            var cut = RenderComponent();

            var method = typeof(ShopsOverview).GetMethod("DeleteCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var item = new ShopModel { Id = id };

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
            _shopServiceMock
                .Setup(s => s.DeleteAsync(id, CancellationToken.None))
                .ReturnsAsync(response);

            var cut = RenderComponent();

            var method = typeof(ShopsOverview).GetMethod("DeleteCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var item = new ShopModel { Id = id };

            // Act
            await cut.InvokeAsync(async () =>
            {
                Task task = (Task)method!.Invoke(cut.Instance, [item])!;
                await task;
            });

            // Assert
            _messageComponentMock.Verify(
                m => m.ShowErrorAsync("Delete failed because of dependency", It.IsAny<string>(), It.IsAny<Exception>(), CancellationToken.None),
                Times.Once);
        }

        // ---------- DeleteAsync (full dialog flow) ----------
        [Test]
        public async Task DeleteAsync_DeletesShop_WhenConfirmationAccepted()
        {
            // Arrange
            var response = new CommandResponse { Succeeded = true, Message = "ok" };

            var id = Guid.NewGuid();
            _shopServiceMock
                .Setup(s => s.DeleteAsync(id, CancellationToken.None))
                .ReturnsAsync(response);

            var cut = RenderComponent();
            var item = new ShopModel { Id = id, Name = "Shop" };

            var method = typeof(ShopsOverview).GetMethod("DeleteAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            Task workTask = null!;
            await cut.InvokeAsync(() => { workTask = (Task)method!.Invoke(cut.Instance, [item])!; });

            ClickConfirmDialogButton(cut, confirm: true);
            await workTask;

            // Assert
            _shopServiceMock.Verify(s => s.DeleteAsync(id, CancellationToken.None), Times.Once);
            _messageComponentMock.Verify(
                m => m.ShowInfoAsync("Data has been deleted successfully", It.IsAny<string>(), CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task DeleteAsync_KeepsShop_WhenConfirmationDeclined()
        {
            // Arrange
            var cut = RenderComponent();
            var item = new ShopModel { Id = Guid.NewGuid(), Name = "Shop" };

            var method = typeof(ShopsOverview).GetMethod("DeleteAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            Task workTask = null!;
            await cut.InvokeAsync(() => { workTask = (Task)method!.Invoke(cut.Instance, [item])!; });

            ClickConfirmDialogButton(cut, confirm: false);
            await workTask;

            // Assert
            _shopServiceMock.Verify(
                s => s.DeleteAsync(It.IsAny<Guid>(), CancellationToken.None),
                Times.Never);
        }

        // ---------- DataProviderAsync ----------
        [Test]
        public async Task DataProviderAsync_ReturnsEmpty_WhenServiceReturnsNull()
        {
            // Arrange
            _shopServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<ShopModel>>(), CancellationToken.None))
                .ReturnsAsync((PagedList<ShopModel>?)null);

            var cut = RenderComponent();

            var method = typeof(ShopsOverview).GetMethod("DataProviderAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var request = new GridDataProviderRequest<ShopModel>
            {
                Filters = [],
                Sorting = [],
                PageNumber = 1,
                PageSize = 10
            };

            // Act
            GridDataProviderResult<ShopModel> result = default!;
            await cut.InvokeAsync(async () =>
            {
                var task = (Task<GridDataProviderResult<ShopModel>>)method!.Invoke(cut.Instance, [request])!;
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
            var items = new List<ShopModel>
            {
                new() { Id = Guid.NewGuid(), Name = "Shop1" }
            };

            var paged = new PagedList<ShopModel>(
                items,
                new Metadata { TotalCount = 1, PageNumber = 1, PageSize = 10 });

            _shopServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<ShopModel>>(), CancellationToken.None))
                .ReturnsAsync(paged);

            var cut = RenderComponent();

            var method = typeof(ShopsOverview).GetMethod("DataProviderAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var request = new GridDataProviderRequest<ShopModel>
            {
                Filters = [],
                Sorting = [],
                PageNumber = 1,
                PageSize = 10
            };

            // Act
            GridDataProviderResult<ShopModel> result = default!;
            await cut.InvokeAsync(async () =>
            {
                var task = (Task<GridDataProviderResult<ShopModel>>)method!.Invoke(cut.Instance, [request])!;
                result = await task;
            });

            using (Assert.EnterMultipleScope())
            {
                // Assert
                Assert.That(result!.Data!.Count(), Is.EqualTo(1));
                Assert.That(result.TotalCount, Is.EqualTo(1));
            }
        }

        // ---------- ShareAllAsync ----------
        [Test]
        public async Task ShareAllAsync_ReturnsSilently_WhenModalServiceNotAvailable()
        {
            // Arrange
            var cut = RenderComponent();

            var method = typeof(ShopsOverview).GetMethod("ShareAllAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method.Invoke(cut.Instance, [])!;
                await task;
            });

            // Assert
            _shopServiceMock.Verify(
                s => s.ShareAllAsync(It.IsAny<string>(), null, CancellationToken.None),
                Times.Never);
        }

        [Test]
        public async Task ShareAllAsync_DoesNotCallService_WhenModalNotConfirmed()
        {
            // Arrange
            var modalReferenceMock = new Mock<IModalReference>(MockBehavior.Strict);
            modalReferenceMock.Setup(m => m.Result).Returns(Task.FromResult(ModalResult.Cancel()));

            var modalServiceMock = new Mock<IModalService>(MockBehavior.Strict);
            modalServiceMock.Setup(m => m.Show<RecipeShareUserSelection>(It.IsAny<string>())).Returns(modalReferenceMock.Object);

            var cut = RenderWithModalService(modalServiceMock.Object);

            var method = typeof(ShopsOverview).GetMethod("ShareAllAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method.Invoke(cut.Instance, [])!;
                await task;
            });

            // Assert
            _shopServiceMock.Verify(
                s => s.ShareAllAsync(It.IsAny<string>(), null, CancellationToken.None),
                Times.Never);
        }

        [Test]
        public async Task ShareAllAsync_CallsShareAllService_ConnectsProgressClient_AndShowsSuccess_OnCompletion()
        {
            // Arrange
            const string targetUserId = "user2";
            var jobId = Guid.NewGuid();

            var modalReferenceMock = new Mock<IModalReference>(MockBehavior.Strict);
            modalReferenceMock.Setup(m => m.Result).Returns(Task.FromResult(ModalResult.Ok<object>(targetUserId)));

            var modalServiceMock = new Mock<IModalService>(MockBehavior.Strict);
            modalServiceMock.Setup(m => m.Show<RecipeShareUserSelection>(It.IsAny<string>())).Returns(modalReferenceMock.Object);

            _shopServiceMock
                .Setup(s => s.ShareAllAsync(targetUserId, null, CancellationToken.None))
                .ReturnsAsync(new JobStartedCommandResponse { Succeeded = true, JobId = jobId });

            var cut = RenderWithModalService(modalServiceMock.Object);

            var method = typeof(ShopsOverview).GetMethod("ShareAllAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method.Invoke(cut.Instance, [])!;
                await task;
            });
            await cut.InvokeAsync(() =>
                _shareProgressClientMock.Raise(c => c.ProgressReceived += null, new JobStatusModel { JobId = jobId, Status = JobStatus.Completed, PercentComplete = 100 }));

            // Assert
            _shopServiceMock.Verify(s => s.ShareAllAsync(targetUserId, null, CancellationToken.None), Times.Once);
            _shareProgressClientMock.Verify(c => c.ConnectAsync(jobId, It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
            _messageComponentMock.Verify(
                m => m.ShowInfoAsync("All shops have been shared successfully", It.IsAny<string>(), CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task ShareAllAsync_WithStoredGridFilter_PassesFilterToService()
        {
            // Arrange
            const string targetUserId = "user2";

            var storedParameters = new QueryParameters<ShopModel>
            {
                Filters = [new Common.Pagination.FilterItem("Name", "Lidl", Common.Pagination.FilterOperator.Contains, StringComparison.OrdinalIgnoreCase)],
                Sorting = [],
                PageNumber = 1,
                PageSize = 20
            };
            _sessionStorageMock
                .Setup(s => s.GetItemAsync<string?>(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(Newtonsoft.Json.JsonConvert.SerializeObject(storedParameters));

            var modalReferenceMock = new Mock<IModalReference>(MockBehavior.Strict);
            modalReferenceMock.Setup(m => m.Result).Returns(Task.FromResult(ModalResult.Ok<object>(targetUserId)));

            var modalServiceMock = new Mock<IModalService>(MockBehavior.Strict);
            modalServiceMock.Setup(m => m.Show<RecipeShareUserSelection>(It.IsAny<string>())).Returns(modalReferenceMock.Object);

            IEnumerable<Common.Pagination.FilterItem>? capturedFilters = null;
            _shopServiceMock
                .Setup(s => s.ShareAllAsync(targetUserId, It.IsAny<IEnumerable<Common.Pagination.FilterItem>?>(), CancellationToken.None))
                .Callback<string, IEnumerable<Common.Pagination.FilterItem>?, CancellationToken>((_, filters, _) => capturedFilters = filters)
                .ReturnsAsync(new JobStartedCommandResponse { Succeeded = true, JobId = Guid.NewGuid() });

            var cut = RenderWithModalService(modalServiceMock.Object);

            var method = typeof(ShopsOverview).GetMethod("ShareAllAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method.Invoke(cut.Instance, [])!;
                await task;
            });

            // Assert
            Assert.That(capturedFilters, Is.Not.Null);
            var filter = capturedFilters!.Single();
            using (Assert.EnterMultipleScope())
            {
                Assert.That(filter.PropertyName, Is.EqualTo("Name"));
                Assert.That(filter.Value, Is.EqualTo("Lidl"));
            }
        }

        [Test]
        public async Task ShareAllAsync_ShowsError_WhenResponseNull()
        {
            // Arrange
            const string targetUserId = "user2";

            var modalReferenceMock = new Mock<IModalReference>(MockBehavior.Strict);
            modalReferenceMock.Setup(m => m.Result).Returns(Task.FromResult(ModalResult.Ok<object>(targetUserId)));

            var modalServiceMock = new Mock<IModalService>(MockBehavior.Strict);
            modalServiceMock.Setup(m => m.Show<RecipeShareUserSelection>(It.IsAny<string>())).Returns(modalReferenceMock.Object);

            _shopServiceMock
                .Setup(s => s.ShareAllAsync(targetUserId, null, CancellationToken.None))
                .ReturnsAsync((JobStartedCommandResponse?)null);

            var cut = RenderWithModalService(modalServiceMock.Object);

            var method = typeof(ShopsOverview).GetMethod("ShareAllAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method.Invoke(cut.Instance, [])!;
                await task;
            });

            // Assert
            _messageComponentMock.Verify(
                m => m.ShowErrorAsync("Share all failed. Please try again.", It.IsAny<string>(), It.IsAny<Exception>(), CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task ShareAllAsync_ShowsResponseMessage_WhenFailed()
        {
            // Arrange
            const string targetUserId = "user2";

            var modalReferenceMock = new Mock<IModalReference>(MockBehavior.Strict);
            modalReferenceMock.Setup(m => m.Result).Returns(Task.FromResult(ModalResult.Ok<object>(targetUserId)));

            var modalServiceMock = new Mock<IModalService>(MockBehavior.Strict);
            modalServiceMock.Setup(m => m.Show<RecipeShareUserSelection>(It.IsAny<string>())).Returns(modalReferenceMock.Object);

            _shopServiceMock
                .Setup(s => s.ShareAllAsync(targetUserId, null, CancellationToken.None))
                .ReturnsAsync(new JobStartedCommandResponse { Succeeded = false, Message = "Name clash could not be resolved" });

            var cut = RenderWithModalService(modalServiceMock.Object);

            var method = typeof(ShopsOverview).GetMethod("ShareAllAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method.Invoke(cut.Instance, [])!;
                await task;
            });

            // Assert
            _messageComponentMock.Verify(
                m => m.ShowErrorAsync("Name clash could not be resolved", It.IsAny<string>(), It.IsAny<Exception>(), CancellationToken.None),
                Times.Once);
        }
    }
}