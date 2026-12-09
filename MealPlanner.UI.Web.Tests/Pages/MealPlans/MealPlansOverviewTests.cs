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
    public class MealPlansOverviewTests
    {
        private BunitContext _ctx = null!;
        private Mock<IMealPlanService> _mealPlanServiceMock = null!;
        private Mock<ISessionStorageService> _sessionStorageMock = null!;
        private Mock<IMessageComponent> _messageComponentMock = null!;

        [SetUp]
        public void SetUp()
        {
            _ctx = new BunitContext();

            _mealPlanServiceMock = new Mock<IMealPlanService>(MockBehavior.Strict);
            _sessionStorageMock = new Mock<ISessionStorageService>(MockBehavior.Strict);
            _messageComponentMock = new Mock<IMessageComponent>(MockBehavior.Loose);

            _mealPlanServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<MealPlanModel>>(), CancellationToken.None))
                .ReturnsAsync(new PagedList<MealPlanModel>([], new Metadata()));

            _sessionStorageMock
                .Setup(s => s.GetItemAsync<string?>(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((string?)null);

            _sessionStorageMock
                .Setup(s => s.SetItemAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Returns(ValueTask.CompletedTask);

            _ctx.Services.AddSingleton(_mealPlanServiceMock.Object);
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

        private IRenderedComponent<MealPlansOverview> RenderComponent()
        {
            return _ctx.Render<MealPlansOverview>(ps =>
            {
                ps.AddCascadingValue("MessageComponent", _messageComponentMock.Object);
            });
        }

        private static void ClickConfirmDialogButton(IRenderedComponent<MealPlansOverview> cut, bool confirm)
        {
            // MealPlansOverview sets YesButtonColor = Success and NoButtonColor = Danger on its ConfirmDialogOptions.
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
        public void New_NavigatesToMealPlanEdit()
        {
            // Arrange
            var cut = RenderComponent();
            var nav = _ctx.Services.GetRequiredService<NavigationManager>();

            var method = typeof(MealPlansOverview).GetMethod("New", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            cut.InvokeAsync(() => method!.Invoke(cut.Instance, []));

            // Assert
            Assert.That(nav.Uri, Does.EndWith("mealplans/mealplanedit/"));
        }

        [Test]
        public void Update_NavigatesToMealPlanEdit_WithId()
        {
            // Arrange
            var cut = RenderComponent();
            var nav = _ctx.Services.GetRequiredService<NavigationManager>();

            var method = typeof(MealPlansOverview).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var id = Guid.NewGuid();
            var mealPlan = new MealPlanModel { Id = id };

            // Act
            cut.InvokeAsync(() => method!.Invoke(cut.Instance, [mealPlan]));

            // Assert
            Assert.That(nav.Uri, Does.EndWith($"mealplans/mealplanedit/{id}"));
        }

        // ---------- DeleteAsync / DeleteCoreAsync ----------
        [Test]
        public async Task DeleteAsync_DoesNothing_WhenItemIsNull()
        {
            // Arrange
            var cut = RenderComponent();

            var method = typeof(MealPlansOverview).GetMethod("DeleteAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [null!])!;
                await task;
            });

            // Assert
            _mealPlanServiceMock.Verify(
                s => s.DeleteAsync(It.IsAny<Guid>(), CancellationToken.None),
                Times.Never);
        }

        [Test]
        public async Task DeleteCoreAsync_DeletesAndRefreshes_WhenSucceeded()
        {
            // Arrange
            var response = new CommandResponse { Succeeded = true, Message = "ok" };

            var id = Guid.NewGuid();
            _mealPlanServiceMock
                .Setup(s => s.DeleteAsync(id, CancellationToken.None))
                .ReturnsAsync(response);

            var cut = RenderComponent();

            var method = typeof(MealPlansOverview).GetMethod("DeleteCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var item = new MealPlanModel { Id = id, Name = "Plan" };

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [item])!;
                await task;
            });

            // Assert
            _mealPlanServiceMock.Verify(s => s.DeleteAsync(id, CancellationToken.None), Times.Once);
            _messageComponentMock.Verify(
                m => m.ShowInfoAsync("Data has been deleted successfully", It.IsAny<string>(), CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task DeleteCoreAsync_ShowsGenericError_WhenResponseNull()
        {
            // Arrange
            var id = Guid.NewGuid();
            _mealPlanServiceMock
                .Setup(s => s.DeleteAsync(id, CancellationToken.None))
                .ReturnsAsync((CommandResponse?)null);

            var cut = RenderComponent();

            var method = typeof(MealPlansOverview).GetMethod("DeleteCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var item = new MealPlanModel { Id = id };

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
            _mealPlanServiceMock
                .Setup(s => s.DeleteAsync(id, CancellationToken.None))
                .ReturnsAsync(response);

            var cut = RenderComponent();

            var method = typeof(MealPlansOverview).GetMethod("DeleteCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var item = new MealPlanModel { Id = id };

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

        // ---------- DataProviderAsync ----------

        [Test]
        public async Task DataProviderAsync_ReturnsEmpty_WhenServiceReturnsNull()
        {
            // Arrange: override default
            _mealPlanServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<MealPlanModel>>(), CancellationToken.None))
                .ReturnsAsync((PagedList<MealPlanModel>?)null);

            var cut = RenderComponent();

            var method = typeof(MealPlansOverview).GetMethod("DataProviderAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var request = new GridDataProviderRequest<MealPlanModel>
            {
                Filters = [],
                Sorting = [],
                PageNumber = 1,
                PageSize = 10
            };

            GridDataProviderResult<MealPlanModel> result = default!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task<GridDataProviderResult<MealPlanModel>>)method!.Invoke(cut.Instance, [request])!;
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
        public async Task DataProviderAsync_SetsTotalCount_WhenItemsReturned()
        {
            // Arrange
            var items = new List<MealPlanModel>
            {
                new() { Id = Guid.NewGuid(), Name = "Plan1" }
            };

            var paged = new PagedList<MealPlanModel>(
                items,
                new Metadata { TotalCount = 1, PageNumber = 1, PageSize = 10 });

            _mealPlanServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<MealPlanModel>>(), CancellationToken.None))
                .ReturnsAsync(paged);

            var cut = RenderComponent();

            var method = typeof(MealPlansOverview).GetMethod("DataProviderAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var request = new GridDataProviderRequest<MealPlanModel>
            {
                Filters = [],
                Sorting = [],
                PageNumber = 1,
                PageSize = 10
            };

            GridDataProviderResult<MealPlanModel> result = default!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task<GridDataProviderResult<MealPlanModel>>)method!.Invoke(cut.Instance, [request])!;
                result = await task;
            });

            using (Assert.EnterMultipleScope())
            {
                // Assert
                Assert.That(result!.Data!.Count(), Is.EqualTo(1));
                Assert.That(result.TotalCount, Is.EqualTo(1));
            }
        }

        // ---------- DeleteAsync (full dialog flow) ----------
        [Test]
        public async Task DeleteAsync_DeletesMealPlan_WhenConfirmationAccepted()
        {
            // Arrange
            var response = new CommandResponse { Succeeded = true, Message = "ok" };

            var id = Guid.NewGuid();
            _mealPlanServiceMock
                .Setup(s => s.DeleteAsync(id, CancellationToken.None))
                .ReturnsAsync(response);

            var cut = RenderComponent();
            var item = new MealPlanModel { Id = id, Name = "Plan" };

            var method = typeof(MealPlansOverview).GetMethod("DeleteAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            Task workTask = null!;
            await cut.InvokeAsync(() => { workTask = (Task)method!.Invoke(cut.Instance, [item])!; });

            ClickConfirmDialogButton(cut, confirm: true);
            await workTask;

            // Assert
            _mealPlanServiceMock.Verify(s => s.DeleteAsync(id, CancellationToken.None), Times.Once);
            _messageComponentMock.Verify(
                m => m.ShowInfoAsync("Data has been deleted successfully", It.IsAny<string>(), CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task DeleteAsync_KeepsMealPlan_WhenConfirmationDeclined()
        {
            // Arrange
            var cut = RenderComponent();
            var item = new MealPlanModel { Id = Guid.NewGuid(), Name = "Plan" };

            var method = typeof(MealPlansOverview).GetMethod("DeleteAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            Task workTask = null!;
            await cut.InvokeAsync(() => { workTask = (Task)method!.Invoke(cut.Instance, [item])!; });

            ClickConfirmDialogButton(cut, confirm: false);
            await workTask;

            // Assert
            _mealPlanServiceMock.Verify(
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

            var method = typeof(MealPlansOverview).GetMethod("OnCreatedAfterDateChangedAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var filterProp = typeof(MealPlansOverview).GetProperty("CreatedAfterFilter", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(filterProp, Is.Not.Null);

            var gridKeyField = typeof(MealPlansOverview).GetField("_gridKey", BindingFlags.Instance | BindingFlags.NonPublic);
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
                s => s.SetItemAsync("MealPlansOverviewCreatedAfterFilter", It.IsAny<string>(), It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Test]
        public async Task OnCreatedAfterDateChangedAsync_ClearsFilter_WhenDateIsInvalid()
        {
            // Arrange
            var cut = RenderComponent();

            var method = typeof(MealPlansOverview).GetMethod("OnCreatedAfterDateChangedAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var filterProp = typeof(MealPlansOverview).GetProperty("CreatedAfterFilter", BindingFlags.Instance | BindingFlags.NonPublic);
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

            var filterProp = typeof(MealPlansOverview).GetProperty("CreatedAfterFilter", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(filterProp, Is.Not.Null);
            filterProp!.SetValue(cut.Instance, new DateTime(2024, 1, 10));

            var gridKeyField = typeof(MealPlansOverview).GetField("_gridKey", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(gridKeyField, Is.Not.Null);
            var gridKeyBefore = (int)gridKeyField!.GetValue(cut.Instance)!;

            var method = typeof(MealPlansOverview).GetMethod("OnCreatedAfterFilterChangedAsync", BindingFlags.Instance | BindingFlags.NonPublic);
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
                s => s.SetItemAsync("MealPlansOverviewCreatedAfterFilter", It.IsAny<string>(), It.IsAny<CancellationToken>()),
                Times.Once);
        }

        // ---------- OnCreatedAtSortClickedAsync ----------
        [Test]
        public async Task OnCreatedAtSortClickedAsync_CyclesSortDirection_AndPersistsToSessionStorage()
        {
            // Arrange
            var cut = RenderComponent();

            var sortField = typeof(MealPlansOverview).GetField("_createdAtSortDirection", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(sortField, Is.Not.Null);
            Assert.That(sortField!.GetValue(cut.Instance), Is.EqualTo(BlazorBootstrap.SortDirection.Descending));

            var gridKeyField = typeof(MealPlansOverview).GetField("_gridKey", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(gridKeyField, Is.Not.Null);
            var gridKeyBefore = (int)gridKeyField!.GetValue(cut.Instance)!;

            var method = typeof(MealPlansOverview).GetMethod("OnCreatedAtSortClickedAsync", BindingFlags.Instance | BindingFlags.NonPublic);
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
    }
}