using Common.Models;
using Common.Pagination;
using Common.Services.Jobs.Http;
using Identity.Services.Http;
using Identity.Shared.Models;
using MealPlanner.Services.Http;
using MealPlanner.Shared.Models;
using MealPlanner.UI.Mobile.Services;
using MealPlanner.UI.Mobile.ViewModels.RecipeBook;
using Moq;
using RecipeBook.Services.Http;
using RecipeBook.Shared.Models;

namespace MealPlanner.UI.Mobile.Tests.ViewModels.RecipeBook
{
    [TestFixture]
    public class ProductsOverviewViewModelTests
    {
        private Mock<IProductService> _productServiceMock = null!;
        private Mock<IRecipeCategoryService> _lookupCategoryServiceMock = null!;
        private Mock<IUnitService> _lookupUnitServiceMock = null!;
        private Mock<IProductCategoryService> _lookupProductCategoryServiceMock = null!;
        private Mock<IShopService> _lookupShopServiceMock = null!;
        private Mock<IRecipeService> _lookupRecipeServiceMock = null!;
        private Mock<IApplicationUserService> _applicationUserServiceMock = null!;
        private Mock<IJobProgressClient> _shareProgressClientMock = null!;
        private Mock<IServiceProvider> _serviceProviderMock = null!;
        private ProductsOverviewViewModel _viewModel = null!;

        [SetUp]
        public void SetUp()
        {
            _productServiceMock = new Mock<IProductService>(MockBehavior.Strict);
            _lookupCategoryServiceMock = new Mock<IRecipeCategoryService>(MockBehavior.Strict);
            _lookupUnitServiceMock = new Mock<IUnitService>(MockBehavior.Strict);
            _lookupProductCategoryServiceMock = new Mock<IProductCategoryService>(MockBehavior.Strict);
            _lookupShopServiceMock = new Mock<IShopService>(MockBehavior.Strict);
            _lookupRecipeServiceMock = new Mock<IRecipeService>(MockBehavior.Strict);
            _applicationUserServiceMock = new Mock<IApplicationUserService>(MockBehavior.Strict);
            _shareProgressClientMock = new Mock<IJobProgressClient>(MockBehavior.Strict);
            _serviceProviderMock = new Mock<IServiceProvider>(MockBehavior.Strict);

            _shareProgressClientMock.Setup(c => c.ConnectAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
            _shareProgressClientMock.Setup(c => c.DisposeAsync()).Returns(ValueTask.CompletedTask);
            _serviceProviderMock.Setup(sp => sp.GetService(typeof(IJobProgressClient))).Returns(_shareProgressClientMock.Object);

            var lookupDataService = new ReferenceDataCacheService(
                _lookupCategoryServiceMock.Object,
                _lookupUnitServiceMock.Object,
                _productServiceMock.Object,
                _lookupProductCategoryServiceMock.Object,
                _lookupShopServiceMock.Object,
                _lookupRecipeServiceMock.Object);

            _viewModel = new ProductsOverviewViewModel(
                _productServiceMock.Object,
                lookupDataService,
                _applicationUserServiceMock.Object,
                _serviceProviderMock.Object);
        }

        private void SetupDummyLookups()
        {
            _lookupCategoryServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<RecipeCategoryModel>>(), CancellationToken.None))
                .ReturnsAsync(new PagedList<RecipeCategoryModel>([], Metadata.Create(1, 100, 0)));
            _lookupUnitServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<UnitModel>>(), CancellationToken.None))
                .ReturnsAsync(new PagedList<UnitModel>([], Metadata.Create(1, 100, 0)));
            _lookupProductCategoryServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<ProductCategoryModel>>(), CancellationToken.None))
                .ReturnsAsync(new PagedList<ProductCategoryModel>([], Metadata.Create(1, 200, 0)));
            _lookupShopServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<ShopModel>>(), CancellationToken.None))
                .ReturnsAsync(new PagedList<ShopModel>([], Metadata.Create(1, 200, 0)));
        }

        [Test]
        public async Task LoadAsync_NoSearchText_PopulatesProductsAndHasNextPage()
        {
            SetupDummyLookups();
            var items = new List<ProductModel>
            {
                new(Guid.NewGuid(), "Milk"),
                new(Guid.NewGuid(), "Bread")
            };
            var metadata = Metadata.Create(1, 20, 40);

            _productServiceMock
                .Setup(s => s.SearchAsync(It.Is<QueryParameters<ProductModel>>(p => p.Filters == null && p.PageNumber == 1), CancellationToken.None))
                .ReturnsAsync(new PagedList<ProductModel>(items, metadata));

            await _viewModel.LoadCommand.ExecuteAsync(null);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(_viewModel.Products, Has.Count.EqualTo(2));
                Assert.That(_viewModel.HasNextPage, Is.True);
                Assert.That(_viewModel.IsBusy, Is.False);
            }
        }

        [Test]
        public async Task LoadAsync_WithSearchText_PassesNameContainsFilter()
        {
            _viewModel.SearchText = "mil";
            var metadata = Metadata.Create(1, 20, 1);

            QueryParameters<ProductModel>? captured = null;
            _productServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<ProductModel>>(), CancellationToken.None))
                .Callback<QueryParameters<ProductModel>, CancellationToken>((p, _) => captured = p)
                .ReturnsAsync(new PagedList<ProductModel>(new[] { new ProductModel(Guid.NewGuid(), "Milk") }, metadata));

            await _viewModel.LoadCommand.ExecuteAsync(null);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(captured, Is.Not.Null);
                Assert.That(captured!.Filters, Is.Not.Null);
                var filter = captured.Filters!.Single();
                Assert.That(filter.PropertyName, Is.EqualTo("Name"));
                Assert.That(filter.Value, Is.EqualTo("mil"));
                Assert.That(filter.Operator, Is.EqualTo(FilterOperator.Contains));
                Assert.That(filter.StringComparison, Is.EqualTo(StringComparison.OrdinalIgnoreCase));
            }
        }

        [Test]
        public async Task LoadAsync_ServiceThrows_SetsErrorMessage()
        {
            SetupDummyLookups();
            _productServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<ProductModel>>(), CancellationToken.None))
                .ThrowsAsync(new InvalidOperationException("boom"));

            await _viewModel.LoadCommand.ExecuteAsync(null);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(_viewModel.ErrorMessage, Is.EqualTo("boom"));
                Assert.That(_viewModel.IsBusy, Is.False);
            }
        }

        [Test]
        public async Task NextPageAsync_WhenHasNextPage_AppendsItemsAndIncrementsPage()
        {
            SetupDummyLookups();
            var firstMetadata = Metadata.Create(1, 20, 40);
            _productServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<ProductModel>>(), CancellationToken.None))
                .ReturnsAsync(new PagedList<ProductModel>(new[] { new ProductModel(Guid.NewGuid(), "Milk") }, firstMetadata));

            await _viewModel.LoadCommand.ExecuteAsync(null);

            var secondMetadata = Metadata.Create(2, 20, 40);
            _productServiceMock
                .Setup(s => s.SearchAsync(It.Is<QueryParameters<ProductModel>>(p => p.PageNumber == 2), CancellationToken.None))
                .ReturnsAsync(new PagedList<ProductModel>(new[] { new ProductModel(Guid.NewGuid(), "Bread") }, secondMetadata));

            await _viewModel.NextPageCommand.ExecuteAsync(null);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(_viewModel.Products, Has.Count.EqualTo(2));
                Assert.That(_viewModel.CurrentPage, Is.EqualTo(2));
                Assert.That(_viewModel.IsLoadingMore, Is.False);
            }
        }

        [Test]
        public async Task NextPageAsync_WhenNoNextPage_DoesNotCallService()
        {
            _viewModel.HasNextPage = false;

            await _viewModel.NextPageCommand.ExecuteAsync(null);

            _productServiceMock.Verify(
                s => s.SearchAsync(It.IsAny<QueryParameters<ProductModel>>(), CancellationToken.None),
                Times.Never);
        }

        [Test]
        public async Task NextPageAsync_WhenIsBusy_DoesNotCallService()
        {
            _viewModel.HasNextPage = true;
            _viewModel.IsBusy = true;

            await _viewModel.NextPageCommand.ExecuteAsync(null);

            _productServiceMock.Verify(
                s => s.SearchAsync(It.IsAny<QueryParameters<ProductModel>>(), CancellationToken.None),
                Times.Never);
        }

        [Test]
        public async Task SearchText_ClearedAfterSearch_ReloadsAllProducts()
        {
            SetupDummyLookups();
            var metadata = Metadata.Create(1, 20, 2);
            _productServiceMock
                .Setup(s => s.SearchAsync(It.Is<QueryParameters<ProductModel>>(p => p.Filters == null), CancellationToken.None))
                .ReturnsAsync(new PagedList<ProductModel>(
                    new[] { new ProductModel(Guid.NewGuid(), "Milk"), new ProductModel(Guid.NewGuid(), "Bread") }, metadata));

            _viewModel.SearchText = string.Empty;
            if (_viewModel.SearchCommand.ExecutionTask is { } task)
            {
                await task;
            }

            Assert.That(_viewModel.Products, Has.Count.EqualTo(2));
        }

        [Test]
        public async Task DeleteAsync_Success_RemovesProductFromCollection()
        {
            var product = new ProductModel(Guid.NewGuid(), "Milk");
            _viewModel.Products.Add(product);

            _productServiceMock
                .Setup(s => s.DeleteAsync(product.Id, CancellationToken.None))
                .ReturnsAsync(CommandResponse.Success());

            await _viewModel.DeleteCommand.ExecuteAsync(product);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(_viewModel.Products, Does.Not.Contain(product));
                Assert.That(_viewModel.ErrorMessage, Is.Null);
            }
        }

        [Test]
        public async Task DeleteAsync_Failure_SetsErrorMessageAndKeepsProduct()
        {
            var product = new ProductModel(Guid.NewGuid(), "Milk");
            _viewModel.Products.Add(product);

            _productServiceMock
                .Setup(s => s.DeleteAsync(product.Id, CancellationToken.None))
                .ReturnsAsync(CommandResponse.Failed("cannot delete"));

            await _viewModel.DeleteCommand.ExecuteAsync(product);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(_viewModel.Products, Contains.Item(product));
                Assert.That(_viewModel.ErrorMessage, Is.EqualTo("cannot delete"));
            }
        }

        [Test]
        public async Task DeleteAsync_ServiceThrows_SetsErrorMessage()
        {
            var product = new ProductModel(Guid.NewGuid(), "Milk");
            _viewModel.Products.Add(product);

            _productServiceMock
                .Setup(s => s.DeleteAsync(product.Id, CancellationToken.None))
                .ThrowsAsync(new InvalidOperationException("boom"));

            await _viewModel.DeleteCommand.ExecuteAsync(product);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(_viewModel.Products, Contains.Item(product));
                Assert.That(_viewModel.ErrorMessage, Is.EqualTo("boom"));
                Assert.That(_viewModel.IsBusy, Is.False);
            }
        }

        // ---------- GetShareUsersAsync ----------
        [Test]
        public async Task GetShareUsersAsync_ReturnsUsersFromService()
        {
            var users = new List<ApplicationUserListModel> { new() { UserId = "2", Username = "bob" } };

            _applicationUserServiceMock
                .Setup(s => s.ListAsync(CancellationToken.None))
                .ReturnsAsync(users);

            var result = await _viewModel.GetShareUsersAsync();

            Assert.That(result, Is.EquivalentTo(users));
        }

        [Test]
        public async Task GetShareUsersAsync_NullFromService_ReturnsEmptyList()
        {
            _applicationUserServiceMock
                .Setup(s => s.ListAsync(CancellationToken.None))
                .ReturnsAsync((IList<ApplicationUserListModel>?)null);

            var result = await _viewModel.GetShareUsersAsync();

            Assert.That(result, Is.Empty);
        }

        // ---------- ShareAllToUserAsync ----------
        [Test]
        public async Task ShareAllToUserAsync_EmptyTargetUserId_DoesNotCallService()
        {
            await _viewModel.ShareAllToUserAsync(string.Empty);

            _productServiceMock.Verify(s => s.ShareAllAsync(It.IsAny<string>(), It.IsAny<IEnumerable<FilterItem>?>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Test]
        public async Task ShareAllToUserAsync_WhenBusy_DoesNotCallService()
        {
            _viewModel.IsBusy = true;

            await _viewModel.ShareAllToUserAsync("user2");

            _productServiceMock.Verify(s => s.ShareAllAsync(It.IsAny<string>(), It.IsAny<IEnumerable<FilterItem>?>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Test]
        public async Task ShareAllToUserAsync_ServiceSucceeds_ConnectsProgressClient_AndClearsBusy()
        {
            var jobId = Guid.NewGuid();
            _productServiceMock
                .Setup(s => s.ShareAllAsync("user2", null, CancellationToken.None))
                .ReturnsAsync(new JobStartedCommandResponse { Succeeded = true, JobId = jobId });

            await _viewModel.ShareAllToUserAsync("user2");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(_viewModel.IsSharingAll, Is.True);
                Assert.That(_viewModel.IsBusy, Is.False);
            }
            _shareProgressClientMock.Verify(c => c.ConnectAsync(jobId, It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task ShareAllToUserAsync_WithActiveSearchFilter_PassesFilterToService()
        {
            _viewModel.SearchText = "Soup";

            IEnumerable<FilterItem>? capturedFilters = null;
            _productServiceMock
                .Setup(s => s.ShareAllAsync("user2", It.IsAny<IEnumerable<FilterItem>?>(), CancellationToken.None))
                .Callback<string, IEnumerable<FilterItem>?, CancellationToken>((_, filters, _) => capturedFilters = filters)
                .ReturnsAsync(new JobStartedCommandResponse { Succeeded = true, JobId = Guid.NewGuid() });

            await _viewModel.ShareAllToUserAsync("user2");

            Assert.That(capturedFilters, Is.Not.Null);
            var filter = capturedFilters!.Single();
            using (Assert.EnterMultipleScope())
            {
                Assert.That(filter.PropertyName, Is.EqualTo("Name"));
                Assert.That(filter.Value, Is.EqualTo("Soup"));
            }
        }

        [Test]
        public async Task ShareAllToUserAsync_ServiceReturnsFailure_SetsErrorFromResponseMessage()
        {
            _productServiceMock
                .Setup(s => s.ShareAllAsync("user2", null, CancellationToken.None))
                .ReturnsAsync(new JobStartedCommandResponse { Succeeded = false, Message = "share rejected" });

            await _viewModel.ShareAllToUserAsync("user2");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(_viewModel.ErrorMessage, Is.EqualTo("share rejected"));
                Assert.That(_viewModel.IsBusy, Is.False);
                Assert.That(_viewModel.IsSharingAll, Is.False);
            }
        }

        [Test]
        public async Task ShareAllToUserAsync_ServiceThrows_SetsErrorMessage()
        {
            _productServiceMock
                .Setup(s => s.ShareAllAsync("user2", null, CancellationToken.None))
                .ThrowsAsync(new InvalidOperationException("boom"));

            await _viewModel.ShareAllToUserAsync("user2");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(_viewModel.ErrorMessage, Is.EqualTo("boom"));
                Assert.That(_viewModel.IsBusy, Is.False);
            }
        }
    }
}
