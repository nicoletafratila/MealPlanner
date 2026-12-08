using System.Collections.ObjectModel;
using Common.Models;
using Common.Pagination;
using Identity.Services.Http;
using Identity.Shared.Models;
using MealPlanner.Services.Http;
using MealPlanner.Shared.Models;
using MealPlanner.Shared.Resources;
using MealPlanner.UI.Mobile.Services;
using MealPlanner.UI.Mobile.ViewModels.MealPlans;
using Moq;
using RecipeBook.Services.Http;
using RecipeBook.Shared.Models;

namespace MealPlanner.UI.Mobile.Tests.ViewModels.MealPlans
{
    [TestFixture]
    public class ShopEditViewModelTests
    {
        private Mock<IShopService> _shopServiceMock = null!;
        private Mock<IApplicationUserService> _applicationUserServiceMock = null!;
        private Mock<IProductCategoryService> _categoryServiceMock = null!;
        private Mock<IRecipeCategoryService> _lookupRecipeCategoryServiceMock = null!;
        private Mock<IUnitService> _lookupUnitServiceMock = null!;
        private Mock<IShopService> _lookupShopServiceMock = null!;
        private Mock<IProductService> _lookupProductServiceMock = null!;
        private Mock<IRecipeService> _lookupRecipeServiceMock = null!;
        private ShopEditViewModel _viewModel = null!;

        [SetUp]
        public void SetUp()
        {
            _shopServiceMock = new Mock<IShopService>(MockBehavior.Strict);
            _applicationUserServiceMock = new Mock<IApplicationUserService>(MockBehavior.Strict);
            _categoryServiceMock = new Mock<IProductCategoryService>(MockBehavior.Strict);
            _lookupRecipeCategoryServiceMock = new Mock<IRecipeCategoryService>(MockBehavior.Strict);
            _lookupUnitServiceMock = new Mock<IUnitService>(MockBehavior.Strict);
            _lookupShopServiceMock = new Mock<IShopService>(MockBehavior.Strict);
            _lookupProductServiceMock = new Mock<IProductService>(MockBehavior.Strict);
            _lookupRecipeServiceMock = new Mock<IRecipeService>(MockBehavior.Strict);

            var lookupDataService = new ReferenceDataCacheService(
                _lookupRecipeCategoryServiceMock.Object,
                _lookupUnitServiceMock.Object,
                _lookupProductServiceMock.Object,
                _categoryServiceMock.Object,
                _lookupShopServiceMock.Object,
                _lookupRecipeServiceMock.Object);

            _viewModel = new ShopEditViewModel(_shopServiceMock.Object, _applicationUserServiceMock.Object, lookupDataService);
        }

        private void ArrangeExistingShop(Guid id, string name = "Lidl")
        {
            _shopServiceMock
                .Setup(s => s.GetEditAsync(id, CancellationToken.None))
                .ReturnsAsync(new ShopEditModel { Id = id, Name = name, DisplaySequence = [] });

            _viewModel.ShopId = id.ToString();
        }

        private void SetupDummyLookups()
        {
            _lookupRecipeCategoryServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<RecipeCategoryModel>>(), CancellationToken.None))
                .ReturnsAsync(new PagedList<RecipeCategoryModel>([], Metadata.Create(1, 100, 0)));
            _lookupUnitServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<UnitModel>>(), CancellationToken.None))
                .ReturnsAsync(new PagedList<UnitModel>([], Metadata.Create(1, 100, 0)));
            _lookupShopServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<ShopModel>>(), CancellationToken.None))
                .ReturnsAsync(new PagedList<ShopModel>([], Metadata.Create(1, 200, 0)));
        }

        [Test]
        public void OnShopIdChanged_NewShop_BuildsDisplaySequenceFromCategories()
        {
            var categories = new List<ProductCategoryModel>
            {
                new(Guid.NewGuid(), "Dairy"),
                new(Guid.NewGuid(), "Bakery")
            };
            SetupDummyLookups();
            _categoryServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<ProductCategoryModel>>(), CancellationToken.None))
                .ReturnsAsync(new PagedList<ProductCategoryModel>(categories, Metadata.Create(1, 200, categories.Count)));

            _viewModel.ShopId = Guid.Empty.ToString();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(_viewModel.IsNew, Is.True);
                Assert.That(_viewModel.DisplaySequence, Has.Count.EqualTo(2));
                Assert.That(_viewModel.DisplaySequence[0].Value, Is.EqualTo(1));
                Assert.That(_viewModel.DisplaySequence[0].ProductCategory, Is.EqualTo(categories[0]));
                Assert.That(_viewModel.DisplaySequence[1].Value, Is.EqualTo(2));
                Assert.That(_viewModel.DisplaySequence[1].ProductCategory, Is.EqualTo(categories[1]));
                Assert.That(_viewModel.IsBusy, Is.False);
            }

            _shopServiceMock.Verify(
                s => s.GetEditAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Test]
        public void OnShopIdChanged_ExistingShop_LoadsModelFromService()
        {
            var id = Guid.NewGuid();
            var category = new ProductCategoryModel(Guid.NewGuid(), "Dairy");
            var existing = new ShopEditModel
            {
                Id = id,
                Name = "Lidl",
                DisplaySequence = [new ShopDisplaySequenceEditModel(id, 1, category)]
            };
            _shopServiceMock
                .Setup(s => s.GetEditAsync(id, CancellationToken.None))
                .ReturnsAsync(existing);

            _viewModel.ShopId = id.ToString();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(_viewModel.IsNew, Is.False);
                Assert.That(_viewModel.Model.Name, Is.EqualTo("Lidl"));
                Assert.That(_viewModel.DisplaySequence, Has.Count.EqualTo(1));
                Assert.That(_viewModel.DisplaySequence[0].ProductCategory, Is.EqualTo(category));
            }

            _categoryServiceMock.Verify(
                s => s.SearchAsync(It.IsAny<QueryParameters<ProductCategoryModel>>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Test]
        public void OnShopIdChanged_ExistingShopWithImage_SetsShopImageUrlFromModel()
        {
            var id = Guid.NewGuid();
            var existing = new ShopEditModel
            {
                Id = id,
                Name = "Lidl",
                ImageUrl = "data:image/jpg;base64,AAA",
                DisplaySequence = []
            };
            _shopServiceMock
                .Setup(s => s.GetEditAsync(id, CancellationToken.None))
                .ReturnsAsync(existing);

            _viewModel.ShopId = id.ToString();

            Assert.That(_viewModel.ShopImageUrl, Is.EqualTo("data:image/jpg;base64,AAA"));
        }

        [Test]
        public void OnShopIdChanged_ExistingShopWithoutImage_LeavesShopImageUrlNull()
        {
            var id = Guid.NewGuid();
            var existing = new ShopEditModel
            {
                Id = id,
                Name = "Lidl",
                ImageUrl = null,
                DisplaySequence = []
            };
            _shopServiceMock
                .Setup(s => s.GetEditAsync(id, CancellationToken.None))
                .ReturnsAsync(existing);

            _viewModel.ShopId = id.ToString();

            Assert.That(_viewModel.ShopImageUrl, Is.Null);
        }

        [Test]
        public void OnShopIdChanged_NewShop_LeavesShopImageUrlNull()
        {
            SetupDummyLookups();
            _categoryServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<ProductCategoryModel>>(), CancellationToken.None))
                .ReturnsAsync(new PagedList<ProductCategoryModel>([], Metadata.Create(1, 200, 0)));

            _viewModel.ShopId = Guid.Empty.ToString();

            Assert.That(_viewModel.ShopImageUrl, Is.Null);
        }

        [Test]
        public void MoveUp_MovesItemUpAndResequencesValues()
        {
            var categoryA = new ProductCategoryModel(Guid.NewGuid(), "Dairy");
            var categoryB = new ProductCategoryModel(Guid.NewGuid(), "Bakery");
            var categoryC = new ProductCategoryModel(Guid.NewGuid(), "Produce");
            var itemA = new ShopDisplaySequenceEditModel(Guid.Empty, 1, categoryA);
            var itemB = new ShopDisplaySequenceEditModel(Guid.Empty, 2, categoryB);
            var itemC = new ShopDisplaySequenceEditModel(Guid.Empty, 3, categoryC);
            _viewModel.DisplaySequence = new ObservableCollection<ShopDisplaySequenceEditModel> { itemA, itemB, itemC };

            _viewModel.MoveUpCommand.Execute(itemB);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(_viewModel.DisplaySequence.Select(i => i.ProductCategory), Is.EqualTo(new[] { categoryB, categoryA, categoryC }));
                Assert.That(itemB.Value, Is.EqualTo(1));
                Assert.That(itemA.Value, Is.EqualTo(2));
                Assert.That(itemC.Value, Is.EqualTo(3));
            }
        }

        [Test]
        public void MoveUp_ItemAlreadyFirst_DoesNotChangeOrder()
        {
            var categoryA = new ProductCategoryModel(Guid.NewGuid(), "Dairy");
            var categoryB = new ProductCategoryModel(Guid.NewGuid(), "Bakery");
            var itemA = new ShopDisplaySequenceEditModel(Guid.Empty, 1, categoryA);
            var itemB = new ShopDisplaySequenceEditModel(Guid.Empty, 2, categoryB);
            _viewModel.DisplaySequence = new ObservableCollection<ShopDisplaySequenceEditModel> { itemA, itemB };

            _viewModel.MoveUpCommand.Execute(itemA);

            Assert.That(_viewModel.DisplaySequence.Select(i => i.ProductCategory), Is.EqualTo(new[] { categoryA, categoryB }));
        }

        [Test]
        public void MoveDown_MovesItemDownAndResequencesValues()
        {
            var categoryA = new ProductCategoryModel(Guid.NewGuid(), "Dairy");
            var categoryB = new ProductCategoryModel(Guid.NewGuid(), "Bakery");
            var categoryC = new ProductCategoryModel(Guid.NewGuid(), "Produce");
            var itemA = new ShopDisplaySequenceEditModel(Guid.Empty, 1, categoryA);
            var itemB = new ShopDisplaySequenceEditModel(Guid.Empty, 2, categoryB);
            var itemC = new ShopDisplaySequenceEditModel(Guid.Empty, 3, categoryC);
            _viewModel.DisplaySequence = new ObservableCollection<ShopDisplaySequenceEditModel> { itemA, itemB, itemC };

            _viewModel.MoveDownCommand.Execute(itemB);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(_viewModel.DisplaySequence.Select(i => i.ProductCategory), Is.EqualTo(new[] { categoryA, categoryC, categoryB }));
                Assert.That(itemA.Value, Is.EqualTo(1));
                Assert.That(itemC.Value, Is.EqualTo(2));
                Assert.That(itemB.Value, Is.EqualTo(3));
            }
        }

        [Test]
        public void MoveDown_ItemAlreadyLast_DoesNotChangeOrder()
        {
            var categoryA = new ProductCategoryModel(Guid.NewGuid(), "Dairy");
            var categoryB = new ProductCategoryModel(Guid.NewGuid(), "Bakery");
            var itemA = new ShopDisplaySequenceEditModel(Guid.Empty, 1, categoryA);
            var itemB = new ShopDisplaySequenceEditModel(Guid.Empty, 2, categoryB);
            _viewModel.DisplaySequence = new ObservableCollection<ShopDisplaySequenceEditModel> { itemA, itemB };

            _viewModel.MoveDownCommand.Execute(itemB);

            Assert.That(_viewModel.DisplaySequence.Select(i => i.ProductCategory), Is.EqualTo(new[] { categoryA, categoryB }));
        }

        [Test]
        public void MoveToTop_MovesItemToTopAndResequencesValues()
        {
            var categoryA = new ProductCategoryModel(Guid.NewGuid(), "Dairy");
            var categoryB = new ProductCategoryModel(Guid.NewGuid(), "Bakery");
            var categoryC = new ProductCategoryModel(Guid.NewGuid(), "Produce");
            var itemA = new ShopDisplaySequenceEditModel(Guid.Empty, 1, categoryA);
            var itemB = new ShopDisplaySequenceEditModel(Guid.Empty, 2, categoryB);
            var itemC = new ShopDisplaySequenceEditModel(Guid.Empty, 3, categoryC);
            _viewModel.DisplaySequence = new ObservableCollection<ShopDisplaySequenceEditModel> { itemA, itemB, itemC };

            _viewModel.MoveToTopCommand.Execute(itemC);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(_viewModel.DisplaySequence.Select(i => i.ProductCategory), Is.EqualTo(new[] { categoryC, categoryA, categoryB }));
                Assert.That(itemC.Value, Is.EqualTo(1));
                Assert.That(itemA.Value, Is.EqualTo(2));
                Assert.That(itemB.Value, Is.EqualTo(3));
            }
        }

        [Test]
        public void MoveToTop_ItemAlreadyFirst_DoesNotChangeOrder()
        {
            var categoryA = new ProductCategoryModel(Guid.NewGuid(), "Dairy");
            var categoryB = new ProductCategoryModel(Guid.NewGuid(), "Bakery");
            var itemA = new ShopDisplaySequenceEditModel(Guid.Empty, 1, categoryA);
            var itemB = new ShopDisplaySequenceEditModel(Guid.Empty, 2, categoryB);
            _viewModel.DisplaySequence = new ObservableCollection<ShopDisplaySequenceEditModel> { itemA, itemB };

            _viewModel.MoveToTopCommand.Execute(itemA);

            Assert.That(_viewModel.DisplaySequence.Select(i => i.ProductCategory), Is.EqualTo(new[] { categoryA, categoryB }));
        }

        [Test]
        public void MoveToBottom_MovesItemToBottomAndResequencesValues()
        {
            var categoryA = new ProductCategoryModel(Guid.NewGuid(), "Dairy");
            var categoryB = new ProductCategoryModel(Guid.NewGuid(), "Bakery");
            var categoryC = new ProductCategoryModel(Guid.NewGuid(), "Produce");
            var itemA = new ShopDisplaySequenceEditModel(Guid.Empty, 1, categoryA);
            var itemB = new ShopDisplaySequenceEditModel(Guid.Empty, 2, categoryB);
            var itemC = new ShopDisplaySequenceEditModel(Guid.Empty, 3, categoryC);
            _viewModel.DisplaySequence = new ObservableCollection<ShopDisplaySequenceEditModel> { itemA, itemB, itemC };

            _viewModel.MoveToBottomCommand.Execute(itemA);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(_viewModel.DisplaySequence.Select(i => i.ProductCategory), Is.EqualTo(new[] { categoryB, categoryC, categoryA }));
                Assert.That(itemB.Value, Is.EqualTo(1));
                Assert.That(itemC.Value, Is.EqualTo(2));
                Assert.That(itemA.Value, Is.EqualTo(3));
            }
        }

        [Test]
        public void MoveToBottom_ItemAlreadyLast_DoesNotChangeOrder()
        {
            var categoryA = new ProductCategoryModel(Guid.NewGuid(), "Dairy");
            var categoryB = new ProductCategoryModel(Guid.NewGuid(), "Bakery");
            var itemA = new ShopDisplaySequenceEditModel(Guid.Empty, 1, categoryA);
            var itemB = new ShopDisplaySequenceEditModel(Guid.Empty, 2, categoryB);
            _viewModel.DisplaySequence = new ObservableCollection<ShopDisplaySequenceEditModel> { itemA, itemB };

            _viewModel.MoveToBottomCommand.Execute(itemB);

            Assert.That(_viewModel.DisplaySequence.Select(i => i.ProductCategory), Is.EqualTo(new[] { categoryA, categoryB }));
        }

        [Test]
        public async Task SaveAsync_NameMissing_SetsErrorAndDoesNotCallService()
        {
            _viewModel.Model.Name = string.Empty;
            _viewModel.DisplaySequence = new ObservableCollection<ShopDisplaySequenceEditModel>
            {
                new ShopDisplaySequenceEditModel(Guid.Empty, 1, new ProductCategoryModel(Guid.NewGuid(), "Dairy"))
            };

            await _viewModel.SaveCommand.ExecuteAsync(null);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(_viewModel.ErrorMessage, Is.EqualTo(MealPlannerSharedMessages.ShopNameRequired));
                Assert.That(_viewModel.IsBusy, Is.False);
            }
            _shopServiceMock.Verify(
                s => s.AddAsync(It.IsAny<ShopEditModel>(), It.IsAny<CancellationToken>()),
                Times.Never);
            _shopServiceMock.Verify(
                s => s.UpdateAsync(It.IsAny<ShopEditModel>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Test]
        public async Task SaveAsync_DisplaySequenceEmpty_SetsErrorAndDoesNotCallService()
        {
            _viewModel.Model.Name = "Lidl";
            _viewModel.DisplaySequence = [];

            await _viewModel.SaveCommand.ExecuteAsync(null);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(_viewModel.ErrorMessage, Is.EqualTo(MealPlannerSharedMessages.ShopRequiresCategoryOrder));
                Assert.That(_viewModel.IsBusy, Is.False);
            }
            _shopServiceMock.Verify(
                s => s.AddAsync(It.IsAny<ShopEditModel>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Test]
        public async Task SaveAsync_NewShopValid_CallsAddAsync()
        {
            SetupDummyLookups();
            _categoryServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<ProductCategoryModel>>(), CancellationToken.None))
                .ReturnsAsync(new PagedList<ProductCategoryModel>([], Metadata.Create(1, 200, 0)));
            _viewModel.ShopId = Guid.Empty.ToString();

            _viewModel.Model.Name = "Lidl";
            _viewModel.DisplaySequence = new ObservableCollection<ShopDisplaySequenceEditModel>
            {
                new ShopDisplaySequenceEditModel(Guid.Empty, 1, new ProductCategoryModel(Guid.NewGuid(), "Dairy"))
            };

            _shopServiceMock
                .Setup(s => s.AddAsync(_viewModel.Model, CancellationToken.None))
                .ReturnsAsync(CommandResponse.Success());

            // Shell.Current.GoToAsync runs after a successful save inside the try/catch, so the
            // resulting NullReferenceException in this test host is swallowed into ErrorMessage.
            // Only the service call is verified here.
            await _viewModel.SaveCommand.ExecuteAsync(null);

            _shopServiceMock.Verify(s => s.AddAsync(_viewModel.Model, CancellationToken.None), Times.Once);
        }

        [Test]
        public async Task SaveAsync_ExistingShopValid_CallsUpdateAsync()
        {
            var id = Guid.NewGuid();
            var category = new ProductCategoryModel(Guid.NewGuid(), "Dairy");
            var existing = new ShopEditModel
            {
                Id = id,
                Name = "Lidl",
                DisplaySequence = [new ShopDisplaySequenceEditModel(id, 1, category)]
            };
            _shopServiceMock
                .Setup(s => s.GetEditAsync(id, CancellationToken.None))
                .ReturnsAsync(existing);
            _viewModel.ShopId = id.ToString();

            _viewModel.Model.Name = "Lidl updated";

            _shopServiceMock
                .Setup(s => s.UpdateAsync(_viewModel.Model, CancellationToken.None))
                .ReturnsAsync(CommandResponse.Success());

            await _viewModel.SaveCommand.ExecuteAsync(null);

            _shopServiceMock.Verify(s => s.UpdateAsync(_viewModel.Model, CancellationToken.None), Times.Once);
        }

        [Test]
        public async Task DeleteAsync_WhenIsNew_ReturnsWithoutCallingService()
        {
            // DeleteAsync confirms via Shell.Current.DisplayAlertAsync before any try/catch, so
            // calling it past the IsNew guard would throw in this test host. Only the guard-clause
            // return path is exercised here.
            SetupDummyLookups();
            _categoryServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<ProductCategoryModel>>(), CancellationToken.None))
                .ReturnsAsync(new PagedList<ProductCategoryModel>([], Metadata.Create(1, 200, 0)));
            _viewModel.ShopId = Guid.Empty.ToString();
            Assert.That(_viewModel.IsNew, Is.True);

            await _viewModel.DeleteCommand.ExecuteAsync(null);

            _shopServiceMock.Verify(
                s => s.DeleteAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
                Times.Never);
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

        // ---------- ShareToUserAsync ----------
        [Test]
        public async Task ShareToUserAsync_WhenNew_DoesNotCallService()
        {
            _viewModel.ShopId = Guid.Empty.ToString();
            Assert.That(_viewModel.IsNew, Is.True);

            await _viewModel.ShareToUserAsync("user2");

            _shopServiceMock.Verify(s => s.ShareAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Test]
        public async Task ShareToUserAsync_EmptyTargetUserId_DoesNotCallService()
        {
            var id = Guid.NewGuid();
            ArrangeExistingShop(id);

            await _viewModel.ShareToUserAsync(string.Empty);

            _shopServiceMock.Verify(s => s.ShareAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Test]
        public async Task ShareToUserAsync_WhenBusy_DoesNotCallService()
        {
            var id = Guid.NewGuid();
            ArrangeExistingShop(id);
            _viewModel.IsBusy = true;

            await _viewModel.ShareToUserAsync("user2");

            _shopServiceMock.Verify(s => s.ShareAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Test]
        public async Task ShareToUserAsync_ServiceSucceeds_SetsSuccessMessage_AndClearsBusy()
        {
            var id = Guid.NewGuid();
            ArrangeExistingShop(id);

            _shopServiceMock
                .Setup(s => s.ShareAsync(id, "user2", CancellationToken.None))
                .ReturnsAsync(CommandResponse.Success());

            await _viewModel.ShareToUserAsync("user2");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(_viewModel.SuccessMessage, Is.Not.Null.And.Not.Empty);
                Assert.That(_viewModel.ErrorMessage, Is.Null);
                Assert.That(_viewModel.IsBusy, Is.False);
            }
        }

        [Test]
        public async Task ShareToUserAsync_ServiceReturnsFailure_SetsErrorFromResponseMessage()
        {
            var id = Guid.NewGuid();
            ArrangeExistingShop(id);

            _shopServiceMock
                .Setup(s => s.ShareAsync(id, "user2", CancellationToken.None))
                .ReturnsAsync(CommandResponse.Failed("share rejected"));

            await _viewModel.ShareToUserAsync("user2");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(_viewModel.ErrorMessage, Is.EqualTo("share rejected"));
                Assert.That(_viewModel.IsBusy, Is.False);
            }
        }

        [Test]
        public async Task ShareToUserAsync_ServiceThrows_SetsErrorMessage()
        {
            var id = Guid.NewGuid();
            ArrangeExistingShop(id);

            _shopServiceMock
                .Setup(s => s.ShareAsync(id, "user2", CancellationToken.None))
                .ThrowsAsync(new InvalidOperationException("boom"));

            await _viewModel.ShareToUserAsync("user2");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(_viewModel.ErrorMessage, Is.EqualTo("boom"));
                Assert.That(_viewModel.IsBusy, Is.False);
            }
        }
    }
}
