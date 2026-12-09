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
using MealPlanner.UI.Web.Pages.RecipeBooks;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using RecipeBook.Services.Http;
using RecipeBook.Shared.Models;

namespace MealPlanner.UI.Web.Tests.Pages.RecipeBooks
{
    [TestFixture]
    public class ProductsOverviewTests
    {
        private const string EditBaseUrl = "recipebooks/productedit/";

        private BunitContext _ctx = null!;
        private Mock<IProductService> _productServiceMock = null!;
        private Mock<IProductCategoryService> _productCategoryServiceMock = null!;
        private Mock<ISessionStorageService> _sessionStorageMock = null!;
        private Mock<IMessageComponent> _messageComponentMock = null!;
        private Mock<IJobProgressClient> _shareProgressClientMock = null!;

        [SetUp]
        public void SetUp()
        {
            _ctx = new BunitContext();

            _productServiceMock = new Mock<IProductService>(MockBehavior.Strict);
            _productCategoryServiceMock = new Mock<IProductCategoryService>(MockBehavior.Strict);
            _sessionStorageMock = new Mock<ISessionStorageService>(MockBehavior.Strict);
            _messageComponentMock = new Mock<IMessageComponent>(MockBehavior.Loose);
            _shareProgressClientMock = new Mock<IJobProgressClient>(MockBehavior.Strict);

            _shareProgressClientMock.Setup(c => c.ConnectAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
            _shareProgressClientMock.Setup(c => c.DisposeAsync()).Returns(ValueTask.CompletedTask);

            _ctx.Services.AddSingleton(_productServiceMock.Object);
            _ctx.Services.AddSingleton(_productCategoryServiceMock.Object);
            _ctx.Services.AddSingleton(_sessionStorageMock.Object);
            _ctx.Services.AddTransient(_ => _shareProgressClientMock.Object);

            _ctx.Services.AddScoped<BreadcrumbService>();
            _ctx.Services.AddScoped<BlazorBootstrap.ModalService>();
            _ctx.Services.AddScoped<PreloadService>();
            _ctx.Services.AddBlazoredModal();

            _ctx.JSInterop.SetupVoid("window.blazorBootstrap.dropdown.initialize", _ => true);
            _ctx.JSInterop.SetupVoid("window.blazorBootstrap.confirmDialog.show", _ => true);

            _productServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<ProductModel>>(), CancellationToken.None))
                .ReturnsAsync(new PagedList<ProductModel>([], new Metadata()));

            _productCategoryServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<ProductCategoryModel>>(), CancellationToken.None))
                .ReturnsAsync(new PagedList<ProductCategoryModel>([], new Metadata()));

            _sessionStorageMock
                .Setup(s => s.GetItemAsync<string?>(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((string?)null);

            _sessionStorageMock
                .Setup(s => s.SetItemAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Returns(ValueTask.CompletedTask);
        }

        [TearDown]
        public async Task TearDown()
        {
            await _ctx.DisposeAsync();
            _productServiceMock.Reset();
            _productCategoryServiceMock.Reset();
            _sessionStorageMock.Reset();
            _messageComponentMock.Reset();
            _shareProgressClientMock.Reset();
        }

        private IRenderedComponent<ProductsOverview> RenderWithMessageComponent()
        {
            return _ctx.Render<ProductsOverview>(parameters =>
            {
                parameters.AddCascadingValue("MessageComponent", _messageComponentMock.Object);
            });
        }

        private IRenderedComponent<ProductsOverview> RenderWithModalService(IModalService modalService)
        {
            return _ctx.Render<ProductsOverview>(parameters =>
            {
                parameters.AddCascadingValue("MessageComponent", _messageComponentMock.Object);
                parameters.AddCascadingValue(modalService);
            });
        }

        private static void ClickConfirmDialogButton(IRenderedComponent<ProductsOverview> cut, bool confirm)
        {
            // ProductsOverview sets YesButtonColor = Success and NoButtonColor = Danger on its ConfirmDialogOptions.
            var selector = confirm ? "button.btn-success.px-4" : "button.btn-danger.me-md-2.px-4";
            cut.WaitForElement(selector).Click();
        }

        // ---------- Navigation ----------
        [Test]
        public void New_NavigatesToCreatePage()
        {
            var navManager = _ctx.Services.GetRequiredService<NavigationManager>();
            var cut = RenderWithMessageComponent();

            cut.InvokeAsync(() =>
            {
                var m = typeof(ProductsOverview).GetMethod("New", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(m, Is.Not.Null);
                m!.Invoke(cut.Instance, []);
            });

            Assert.That(navManager.Uri, Does.EndWith(EditBaseUrl));
        }

        [Test]
        public void Update_NavigatesToEditPage_ForGivenItem()
        {
            var navManager = _ctx.Services.GetRequiredService<NavigationManager>();
            var cut = RenderWithMessageComponent();

            var method = typeof(ProductsOverview).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var productId = Guid.NewGuid();
            var model = new ProductModel { Id = productId };

            cut.InvokeAsync(() => method!.Invoke(cut.Instance, [model]));

            Assert.That(navManager.Uri, Does.EndWith($"{EditBaseUrl}{productId}"));
        }

        // ---------- DeleteAsync (dialog confirmation) ----------
        [Test]
        public async Task Given_NullItem_When_DeleteAsyncInvoked_Then_DoesNothing()
        {
            // Arrange
            var cut = RenderWithMessageComponent();

            var method = typeof(ProductsOverview).GetMethod("DeleteAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [null])!;
                await task;
            });

            // Assert
            _productServiceMock.Verify(s => s.DeleteAsync(It.IsAny<Guid>(), CancellationToken.None), Times.Never);
        }

        [Test]
        public async Task Given_ConfirmationDeclined_When_DeleteAsyncInvoked_Then_DoesNotDelete()
        {
            // Arrange
            var product = new ProductModel { Id = Guid.NewGuid() };
            var cut = RenderWithMessageComponent();

            var method = typeof(ProductsOverview).GetMethod("DeleteAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            Task workTask = null!;
            await cut.InvokeAsync(() => { workTask = (Task)method!.Invoke(cut.Instance, [product])!; });

            // Act
            ClickConfirmDialogButton(cut, confirm: false);
            await workTask;

            // Assert
            _productServiceMock.Verify(s => s.DeleteAsync(It.IsAny<Guid>(), CancellationToken.None), Times.Never);
        }

        [Test]
        public async Task Given_ConfirmationAccepted_When_DeleteAsyncInvoked_Then_DeletesAndShowsInfo()
        {
            // Arrange
            var product = new ProductModel { Id = Guid.NewGuid() };

            _productServiceMock
                .Setup(s => s.DeleteAsync(product.Id, CancellationToken.None))
                .ReturnsAsync(new CommandResponse { Succeeded = true });

            var cut = RenderWithMessageComponent();

            var method = typeof(ProductsOverview).GetMethod("DeleteAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            Task workTask = null!;
            await cut.InvokeAsync(() => { workTask = (Task)method!.Invoke(cut.Instance, [product])!; });

            // Act
            ClickConfirmDialogButton(cut, confirm: true);
            await workTask;

            // Assert
            _productServiceMock.Verify(s => s.DeleteAsync(product.Id, CancellationToken.None), Times.Once);
            _messageComponentMock.Verify(m => m.ShowInfoAsync("Data has been deleted successfully", It.IsAny<string>(), CancellationToken.None), Times.Once);
        }

        [Test]
        public async Task Given_ConfirmationAccepted_When_DeleteAsyncInvoked_AndDeleteFails_Then_ShowsError()
        {
            // Arrange
            var product = new ProductModel { Id = Guid.NewGuid() };
            var response = new CommandResponse { Succeeded = false, Message = "delete failed" };

            _productServiceMock
                .Setup(s => s.DeleteAsync(product.Id, CancellationToken.None))
                .ReturnsAsync(response);

            var cut = RenderWithMessageComponent();

            var method = typeof(ProductsOverview).GetMethod("DeleteAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            Task workTask = null!;
            await cut.InvokeAsync(() => { workTask = (Task)method!.Invoke(cut.Instance, [product])!; });

            // Act
            ClickConfirmDialogButton(cut, confirm: true);
            await workTask;

            // Assert
            _messageComponentMock.Verify(m => m.ShowErrorAsync("delete failed", It.IsAny<string>(), It.IsAny<Exception>(), CancellationToken.None), Times.Once);
        }

        // ---------- DeleteCoreAsync ----------
        [Test]
        public async Task DeleteCoreAsync_WhenDeleteSucceeds_ShowsInfo_AndRefreshesGrid()
        {
            var product = new ProductModel { Id = Guid.NewGuid() };

            _productServiceMock
                .Setup(s => s.DeleteAsync(product.Id, CancellationToken.None))
                .ReturnsAsync(new CommandResponse { Succeeded = true });

            var cut = RenderWithMessageComponent();

            var method = typeof(ProductsOverview).GetMethod("DeleteCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [product])!;
                await task;
            });

            _messageComponentMock.Verify(m => m.ShowInfoAsync("Data has been deleted successfully", It.IsAny<string>(), CancellationToken.None), Times.Once);
            _productServiceMock.Verify(s => s.DeleteAsync(product.Id, CancellationToken.None), Times.Once);
        }

        [Test]
        public async Task DeleteCoreAsync_WhenDeleteFails_ShowsError()
        {
            var product = new ProductModel { Id = Guid.NewGuid() };
            var response = new CommandResponse { Succeeded = false, Message = "delete failed" };

            _productServiceMock.Setup(s => s.DeleteAsync(product.Id, CancellationToken.None)).ReturnsAsync(response);

            var cut = RenderWithMessageComponent();

            var method = typeof(ProductsOverview).GetMethod("DeleteCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [product])!;
                await task;
            });

            _messageComponentMock.Verify(m => m.ShowErrorAsync("delete failed", It.IsAny<string>(), It.IsAny<Exception>(), CancellationToken.None), Times.Once);
            _productServiceMock.Verify(s => s.DeleteAsync(product.Id, CancellationToken.None), Times.Once);
        }

        [Test]
        public async Task DeleteCoreAsync_WhenResponseIsNull_ShowsGenericError()
        {
            var product = new ProductModel { Id = Guid.NewGuid() };

            _productServiceMock.Setup(s => s.DeleteAsync(product.Id, CancellationToken.None)).ReturnsAsync((CommandResponse?)null);

            var cut = RenderWithMessageComponent();

            var method = typeof(ProductsOverview).GetMethod("DeleteCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [product])!;
                await task;
            });

            _messageComponentMock.Verify(m => m.ShowErrorAsync("Delete failed. Please try again.", It.IsAny<string>(), It.IsAny<Exception>(), CancellationToken.None), Times.Once);
        }

        // ---------- DataProviderAsync ----------
        [Test]
        public async Task DataProviderAsync_CallsService_SavesQuery_InSessionStorage_AndReturnsData()
        {
            var items = new List<ProductModel> { new() { Id = Guid.NewGuid() }, new() { Id = Guid.NewGuid() } };
            var paged = new PagedList<ProductModel>(items, new Metadata { PageNumber = 1, PageSize = 20, TotalCount = 2 });

            _productServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<ProductModel>>(), CancellationToken.None))
                .ReturnsAsync(paged);

            var cut = RenderWithMessageComponent();

            var method = typeof(ProductsOverview).GetMethod("DataProviderAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var request = new GridDataProviderRequest<ProductModel> { PageNumber = 1, PageSize = 20 };

            var result = await cut.InvokeAsync(async () =>
            {
                var task = (Task<GridDataProviderResult<ProductModel>>)method!.Invoke(cut.Instance, [request])!;
                return await task;
            });

            _productServiceMock.Verify(
                s => s.SearchAsync(It.Is<QueryParameters<ProductModel>>(q => q.PageNumber == 1 && q.PageSize == 20), CancellationToken.None),
                Times.Exactly(2));

            _sessionStorageMock.Verify(s => s.SetItemAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Data!.Count(), Is.EqualTo(2));
                Assert.That(result.TotalCount, Is.EqualTo(2));
            }
        }

        // ---------- OnProductCategoryChangedAsync ----------
        [Test]
        public async Task Given_CategorySelected_When_OnProductCategoryChangedAsyncInvoked_Then_PersistsFilter_AndResetsGridKey()
        {
            // Arrange
            var cut = RenderWithMessageComponent();
            var categoryId = Guid.NewGuid();
            cut.Instance.ProductCategoryFilterId = categoryId.ToString();

            var method = typeof(ProductsOverview).GetMethod("OnProductCategoryChangedAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var setItemCallsBefore = _sessionStorageMock.Invocations.Count(i => i.Method.Name == nameof(ISessionStorageService.SetItemAsync));

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [new ChangeEventArgs()])!;
                await task;
            });

            // Assert
            var setItemCallsAfter = _sessionStorageMock.Invocations.Count(i => i.Method.Name == nameof(ISessionStorageService.SetItemAsync));
            Assert.That(setItemCallsAfter, Is.GreaterThanOrEqualTo(setItemCallsBefore + 2));

            _sessionStorageMock.Verify(
                s => s.SetItemAsync("ProductCategoryFilterId", It.IsAny<string>(), It.IsAny<CancellationToken>()),
                Times.Once);
        }

        // ---------- OnNameFilterChangedAsync ----------
        [Test]
        public async Task Given_NameFilterChanged_When_OnNameFilterChangedAsyncInvoked_Then_UpdatesState_AndPersistsToSessionStorage()
        {
            // Arrange
            var cut = RenderWithMessageComponent();

            var method = typeof(ProductsOverview).GetMethod("OnNameFilterChangedAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [new FilterEventArgs("chicken", BlazorBootstrap.FilterOperator.Contains)])!;
                await task;
            });

            // Assert
            Assert.That(cut.Instance.NameFilter, Is.EqualTo("chicken"));

            _sessionStorageMock.Verify(
                s => s.SetItemAsync("ProductNameFilter", It.IsAny<string>(), It.IsAny<CancellationToken>()),
                Times.Once);

            _sessionStorageMock.Verify(
                s => s.SetItemAsync("ProductNameFilterOperator", It.IsAny<string>(), It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Test]
        public async Task Given_NameFilterAndOperatorUnchanged_When_OnNameFilterChangedAsyncInvoked_Then_SkipsGridReset()
        {
            // Arrange
            var cut = RenderWithMessageComponent();
            cut.Instance.NameFilter = "chicken";

            var method = typeof(ProductsOverview).GetMethod("OnNameFilterChangedAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var searchCallsBefore = _productServiceMock.Invocations.Count(i => i.Method.Name == nameof(IProductService.SearchAsync));

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [new FilterEventArgs("chicken", BlazorBootstrap.FilterOperator.Contains)])!;
                await task;
            });

            // Assert: unchanged filter returns early, without awaiting the debounce/grid-reset path
            var searchCallsAfter = _productServiceMock.Invocations.Count(i => i.Method.Name == nameof(IProductService.SearchAsync));
            Assert.That(searchCallsAfter, Is.EqualTo(searchCallsBefore));

            _sessionStorageMock.Verify(
                s => s.SetItemAsync("ProductNameFilter", It.IsAny<string>(), It.IsAny<CancellationToken>()),
                Times.Once);
        }

        // ---------- GetCurrentFiltersAsync ----------
        [Test]
        public async Task Given_NoStoredOrCustomFilters_When_GetCurrentFiltersAsyncInvoked_Then_ReturnsNull()
        {
            // Arrange
            var cut = RenderWithMessageComponent();

            var method = typeof(ProductsOverview).GetMethod("GetCurrentFiltersAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            var result = await cut.InvokeAsync(async () =>
            {
                var task = (Task<List<Common.Pagination.FilterItem>?>)method!.Invoke(cut.Instance, [])!;
                return await task;
            });

            // Assert
            Assert.That(result, Is.Null);
        }

        [Test]
        public async Task Given_CategoryAndNameFilterSet_When_GetCurrentFiltersAsyncInvoked_Then_ReturnsCustomFilters()
        {
            // Arrange
            var cut = RenderWithMessageComponent();
            var categoryId = Guid.NewGuid();
            cut.Instance.ProductCategoryFilterId = categoryId.ToString();
            cut.Instance.NameFilter = "chicken";

            var method = typeof(ProductsOverview).GetMethod("GetCurrentFiltersAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            var result = await cut.InvokeAsync(async () =>
            {
                var task = (Task<List<Common.Pagination.FilterItem>?>)method!.Invoke(cut.Instance, [])!;
                return await task;
            });

            // Assert
            Assert.That(result, Is.Not.Null);
            Assert.That(result!.Select(f => f.PropertyName), Is.EquivalentTo(new[] { "ProductCategoryId", "Name" }));
            Assert.That(result!.Single(f => f.PropertyName == "ProductCategoryId").Value, Is.EqualTo(categoryId.ToString()));
            Assert.That(result!.Single(f => f.PropertyName == "Name").Value, Is.EqualTo("chicken"));
        }

        // ---------- ShareAllAsync ----------
        [Test]
        public async Task Given_ModalServiceNotAvailable_When_ShareAllAsyncInvoked_Then_ReturnsSilently()
        {
            // Arrange
            var cut = RenderWithMessageComponent();

            var method = typeof(ProductsOverview).GetMethod("ShareAllAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method.Invoke(cut.Instance, [])!;
                await task;
            });

            // Assert
            _productServiceMock.Verify(
                s => s.ShareAllAsync(It.IsAny<string>(), null, CancellationToken.None),
                Times.Never);
        }

        [Test]
        public async Task Given_ModalNotConfirmed_When_ShareAllAsyncInvoked_Then_DoesNotCallService()
        {
            // Arrange
            var modalReferenceMock = new Mock<IModalReference>(MockBehavior.Strict);
            modalReferenceMock.Setup(m => m.Result).Returns(Task.FromResult(ModalResult.Cancel()));

            var modalServiceMock = new Mock<IModalService>(MockBehavior.Strict);
            modalServiceMock.Setup(m => m.Show<ProductShareUserSelection>(It.IsAny<string>())).Returns(modalReferenceMock.Object);

            var cut = RenderWithModalService(modalServiceMock.Object);

            var method = typeof(ProductsOverview).GetMethod("ShareAllAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method.Invoke(cut.Instance, [])!;
                await task;
            });

            // Assert
            _productServiceMock.Verify(
                s => s.ShareAllAsync(It.IsAny<string>(), null, CancellationToken.None),
                Times.Never);
        }

        [Test]
        public async Task Given_ConfirmedShare_When_ShareAllAsyncInvoked_Then_StartsTrackingJob_AndShowsSuccessOnCompletion()
        {
            // Arrange
            const string targetUserId = "user2";
            var jobId = Guid.NewGuid();

            var modalReferenceMock = new Mock<IModalReference>(MockBehavior.Strict);
            modalReferenceMock.Setup(m => m.Result).Returns(Task.FromResult(ModalResult.Ok<object>(targetUserId)));

            var modalServiceMock = new Mock<IModalService>(MockBehavior.Strict);
            modalServiceMock.Setup(m => m.Show<ProductShareUserSelection>(It.IsAny<string>())).Returns(modalReferenceMock.Object);

            _productServiceMock
                .Setup(s => s.ShareAllAsync(targetUserId, null, CancellationToken.None))
                .ReturnsAsync(new JobStartedCommandResponse { Succeeded = true, JobId = jobId });

            var cut = RenderWithModalService(modalServiceMock.Object);

            var method = typeof(ProductsOverview).GetMethod("ShareAllAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method.Invoke(cut.Instance, [])!;
                await task;
            });
            await cut.InvokeAsync(() =>
                _shareProgressClientMock.Raise(c => c.ProgressReceived += null, new JobStatusModel { JobId = jobId, Status = JobStatus.Completed, PercentComplete = 100 }));

            // Assert
            _productServiceMock.Verify(s => s.ShareAllAsync(targetUserId, null, CancellationToken.None), Times.Once);
            _shareProgressClientMock.Verify(c => c.ConnectAsync(jobId, It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
            _messageComponentMock.Verify(
                m => m.ShowInfoAsync("All products have been shared successfully", It.IsAny<string>(), CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task Given_ResponseNull_When_ShareAllAsyncInvoked_Then_ShowsGenericError()
        {
            // Arrange
            const string targetUserId = "user2";

            var modalReferenceMock = new Mock<IModalReference>(MockBehavior.Strict);
            modalReferenceMock.Setup(m => m.Result).Returns(Task.FromResult(ModalResult.Ok<object>(targetUserId)));

            var modalServiceMock = new Mock<IModalService>(MockBehavior.Strict);
            modalServiceMock.Setup(m => m.Show<ProductShareUserSelection>(It.IsAny<string>())).Returns(modalReferenceMock.Object);

            _productServiceMock
                .Setup(s => s.ShareAllAsync(targetUserId, null, CancellationToken.None))
                .ReturnsAsync((JobStartedCommandResponse?)null);

            var cut = RenderWithModalService(modalServiceMock.Object);

            var method = typeof(ProductsOverview).GetMethod("ShareAllAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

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
        public async Task Given_ResponseFailedWithoutJobId_When_ShareAllAsyncInvoked_Then_ShowsResponseMessage()
        {
            // Arrange
            const string targetUserId = "user2";

            var modalReferenceMock = new Mock<IModalReference>(MockBehavior.Strict);
            modalReferenceMock.Setup(m => m.Result).Returns(Task.FromResult(ModalResult.Ok<object>(targetUserId)));

            var modalServiceMock = new Mock<IModalService>(MockBehavior.Strict);
            modalServiceMock.Setup(m => m.Show<ProductShareUserSelection>(It.IsAny<string>())).Returns(modalReferenceMock.Object);

            _productServiceMock
                .Setup(s => s.ShareAllAsync(targetUserId, null, CancellationToken.None))
                .ReturnsAsync(new JobStartedCommandResponse { Succeeded = false, Message = "Name clash could not be resolved" });

            var cut = RenderWithModalService(modalServiceMock.Object);

            var method = typeof(ProductsOverview).GetMethod("ShareAllAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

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

        [Test]
        public async Task Given_ProgressReportsFailure_When_TrackingShareAllJob_Then_ShowsJobErrorMessage_AndDisposesClient()
        {
            // Arrange
            const string targetUserId = "user2";
            var jobId = Guid.NewGuid();

            var modalReferenceMock = new Mock<IModalReference>(MockBehavior.Strict);
            modalReferenceMock.Setup(m => m.Result).Returns(Task.FromResult(ModalResult.Ok<object>(targetUserId)));

            var modalServiceMock = new Mock<IModalService>(MockBehavior.Strict);
            modalServiceMock.Setup(m => m.Show<ProductShareUserSelection>(It.IsAny<string>())).Returns(modalReferenceMock.Object);

            _productServiceMock
                .Setup(s => s.ShareAllAsync(targetUserId, null, CancellationToken.None))
                .ReturnsAsync(new JobStartedCommandResponse { Succeeded = true, JobId = jobId });

            var cut = RenderWithModalService(modalServiceMock.Object);

            var method = typeof(ProductsOverview).GetMethod("ShareAllAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method.Invoke(cut.Instance, [])!;
                await task;
            });
            await cut.InvokeAsync(() =>
                _shareProgressClientMock.Raise(c => c.ProgressReceived += null, new JobStatusModel { JobId = jobId, Status = JobStatus.Failed, ErrorMessage = "Sharing was interrupted." }));

            // Assert
            _messageComponentMock.Verify(
                m => m.ShowErrorAsync("Sharing was interrupted.", It.IsAny<string>(), It.IsAny<Exception>(), CancellationToken.None),
                Times.Once);
            _shareProgressClientMock.Verify(c => c.DisposeAsync(), Times.Once);
        }
    }
}
