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
using MealPlanner.UI.Web.Pages.RecipeBooks;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using RecipeBook.Services.Http;
using RecipeBook.Shared.Models;

namespace MealPlanner.UI.Web.Tests.Pages.RecipeBooks
{
    [TestFixture]
    public class RecipesOverviewTests
    {
        private const string EditBaseUrl = "recipebooks/recipeedit/";

        private BunitContext _ctx = null!;
        private Mock<IRecipeService> _recipeServiceMock = null!;
        private Mock<IRecipeCategoryService> _recipeCategoryServiceMock = null!;
        private Mock<IMealPlanService> _mealPlanServiceMock = null!;
        private Mock<ISessionStorageService> _sessionStorageMock = null!;
        private Mock<IMessageComponent> _messageComponentMock = null!;
        private Mock<IJobProgressClient> _shareProgressClientMock = null!;

        [SetUp]
        public void SetUp()
        {
            _ctx = new BunitContext();

            _recipeServiceMock = new Mock<IRecipeService>(MockBehavior.Strict);
            _recipeCategoryServiceMock = new Mock<IRecipeCategoryService>(MockBehavior.Strict);
            _mealPlanServiceMock = new Mock<IMealPlanService>(MockBehavior.Loose);
            _sessionStorageMock = new Mock<ISessionStorageService>(MockBehavior.Strict);
            _messageComponentMock = new Mock<IMessageComponent>(MockBehavior.Loose);
            _shareProgressClientMock = new Mock<IJobProgressClient>(MockBehavior.Strict);

            _shareProgressClientMock.Setup(c => c.ConnectAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
            _shareProgressClientMock.Setup(c => c.DisposeAsync()).Returns(ValueTask.CompletedTask);

            _ctx.Services.AddSingleton(_recipeServiceMock.Object);
            _ctx.Services.AddSingleton(_recipeCategoryServiceMock.Object);
            _ctx.Services.AddSingleton(_mealPlanServiceMock.Object);
            _ctx.Services.AddSingleton(_sessionStorageMock.Object);
            _ctx.Services.AddTransient(_ => _shareProgressClientMock.Object);

            _ctx.Services.AddScoped<BreadcrumbService>();
            _ctx.Services.AddScoped<BlazorBootstrap.ModalService>();
            _ctx.Services.AddScoped<PreloadService>();
            _ctx.Services.AddBlazoredModal();

            _ctx.JSInterop.SetupVoid("window.blazorBootstrap.dropdown.initialize", _ => true);
            _ctx.JSInterop.SetupVoid("window.blazorBootstrap.confirmDialog.show", _ => true);

            _recipeServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<RecipeModel>>(), CancellationToken.None))
                .ReturnsAsync(new PagedList<RecipeModel>([], new Metadata()));

            _recipeCategoryServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<RecipeCategoryModel>>(), CancellationToken.None))
                .ReturnsAsync(new PagedList<RecipeCategoryModel>([], new Metadata()));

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
            _recipeServiceMock.Reset();
            _recipeCategoryServiceMock.Reset();
            _mealPlanServiceMock.Reset();
            _sessionStorageMock.Reset();
            _messageComponentMock.Reset();
            _shareProgressClientMock.Reset();
        }

        private IRenderedComponent<RecipesOverview> RenderWithMessageComponent()
        {
            return _ctx.Render<RecipesOverview>(parameters =>
            {
                parameters.AddCascadingValue("MessageComponent", _messageComponentMock.Object);
            });
        }

        private IRenderedComponent<RecipesOverview> RenderWithModalService(IModalService modalService)
        {
            return _ctx.Render<RecipesOverview>(parameters =>
            {
                parameters.AddCascadingValue("MessageComponent", _messageComponentMock.Object);
                parameters.AddCascadingValue(modalService);
            });
        }

        private IRenderedComponent<RecipesOverview> RenderWithRefreshCallback(Action onRefresh)
        {
            Func<Task> callback = () => { onRefresh(); return Task.CompletedTask; };
            return _ctx.Render<RecipesOverview>(parameters =>
            {
                parameters.AddCascadingValue("MessageComponent", _messageComponentMock.Object);
                parameters.AddCascadingValue("RefreshCurrentMealPlan", callback);
            });
        }

        private static void ClickConfirmDialogButton(IRenderedComponent<RecipesOverview> cut, bool confirm)
        {
            // RecipesOverview sets YesButtonColor = Success and NoButtonColor = Danger on its ConfirmDialogOptions.
            var selector = confirm ? "button.btn-success.px-4" : "button.btn-danger.me-md-2.px-4";
            cut.WaitForElement(selector).Click();
        }

        private static async Task InvokeAddToMealPlanAsync(IRenderedComponent<RecipesOverview> cut, RecipeModel recipe)
        {
            var method = typeof(RecipesOverview).GetMethod("AddToMealPlanAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, "AddToMealPlanAsync not found via reflection.");
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [recipe])!;
                await task;
            });
        }

        // ---------- Navigation ----------
        [Test]
        public void New_NavigatesToCreatePage()
        {
            // Arrange
            var navManager = _ctx.Services.GetRequiredService<NavigationManager>();
            var cut = RenderWithMessageComponent();

            // Act
            cut.InvokeAsync(() =>
            {
                var m = typeof(RecipesOverview).GetMethod("New", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(m, Is.Not.Null);
                m!.Invoke(cut.Instance, []);
            });

            // Assert
            Assert.That(navManager.Uri, Does.EndWith(EditBaseUrl));
        }

        [Test]
        public void Update_NavigatesToEditPage_ForGivenItem()
        {
            // Arrange
            var navManager = _ctx.Services.GetRequiredService<NavigationManager>();
            var cut = RenderWithMessageComponent();

            var method = typeof(RecipesOverview).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var recipeId = Guid.NewGuid();
            var model = new RecipeModel { Id = recipeId };

            // Act
            cut.InvokeAsync(() => method!.Invoke(cut.Instance, [model]));

            // Assert
            Assert.That(navManager.Uri, Does.EndWith($"{EditBaseUrl}{recipeId}"));
        }

        // ---------- DeleteCoreAsync (core delete logic) ----------
        [Test]
        public async Task DeleteCoreAsync_WhenDeleteSucceeds_ShowsInfo_AndRefreshesGrid()
        {
            // Arrange
            var recipe = new RecipeModel { Id = Guid.NewGuid() };

            _recipeServiceMock
                .Setup(s => s.DeleteAsync(recipe.Id, CancellationToken.None))
                .ReturnsAsync(new CommandResponse { Succeeded = true, Message = "ok" });

            var cut = RenderWithMessageComponent();

            var method = typeof(RecipesOverview).GetMethod("DeleteCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, "DeleteCoreAsync method not found via reflection.");

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [recipe])!;
                await task;
            });

            // Assert
            _messageComponentMock.Verify(
                m => m.ShowInfoAsync("Data has been deleted successfully", It.IsAny<string>(), CancellationToken.None),
                Times.Once);

            _recipeServiceMock.Verify(s => s.DeleteAsync(recipe.Id, CancellationToken.None), Times.Once);
        }

        [Test]
        public async Task DeleteCoreAsync_WhenDeleteFails_ShowsError()
        {
            // Arrange
            var recipe = new RecipeModel { Id = Guid.NewGuid() };
            var response = new CommandResponse { Succeeded = false, Message = "delete failed" };

            _recipeServiceMock
                .Setup(s => s.DeleteAsync(recipe.Id, CancellationToken.None))
                .ReturnsAsync(response);

            var cut = RenderWithMessageComponent();

            var method = typeof(RecipesOverview).GetMethod("DeleteCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, "DeleteCoreAsync method not found via reflection.");

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [recipe])!;
                await task;
            });

            // Assert
            _messageComponentMock.Verify(m => m.ShowErrorAsync("delete failed", It.IsAny<string>(), It.IsAny<Exception>(), CancellationToken.None), Times.Once);
            _recipeServiceMock.Verify(s => s.DeleteAsync(recipe.Id, CancellationToken.None), Times.Once);
        }

        [Test]
        public async Task DeleteCoreAsync_WhenResponseIsNull_ShowsGenericError()
        {
            // Arrange
            var recipe = new RecipeModel { Id = Guid.NewGuid() };

            _recipeServiceMock
                .Setup(s => s.DeleteAsync(recipe.Id, CancellationToken.None))
                .ReturnsAsync((CommandResponse?)null);

            var cut = RenderWithMessageComponent();

            var method = typeof(RecipesOverview).GetMethod("DeleteCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [recipe])!;
                await task;
            });

            // Assert
            _messageComponentMock.Verify(m => m.ShowErrorAsync("Delete failed. Please try again.", It.IsAny<string>(), It.IsAny<Exception>(), CancellationToken.None), Times.Once);
        }

        // ---------- DeleteAsync (confirm dialog flow) ----------
        [Test]
        public async Task DeleteAsync_DoesNothing_WhenItemIsNull()
        {
            // Arrange
            var cut = RenderWithMessageComponent();

            var method = typeof(RecipesOverview).GetMethod("DeleteAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [null!])!;
                await task;
            });

            // Assert
            _recipeServiceMock.Verify(s => s.DeleteAsync(It.IsAny<Guid>(), CancellationToken.None), Times.Never);
        }

        [Test]
        public async Task DeleteAsync_WhenConfirmed_DeletesRecipe_AndShowsInfo()
        {
            // Arrange
            var recipe = new RecipeModel { Id = Guid.NewGuid() };

            _recipeServiceMock
                .Setup(s => s.DeleteAsync(recipe.Id, CancellationToken.None))
                .ReturnsAsync(new CommandResponse { Succeeded = true });

            var cut = RenderWithMessageComponent();

            var method = typeof(RecipesOverview).GetMethod("DeleteAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            Task workTask = null!;
            await cut.InvokeAsync(() => { workTask = (Task)method!.Invoke(cut.Instance, [recipe])!; });
            ClickConfirmDialogButton(cut, confirm: true);
            await workTask;

            // Assert
            _recipeServiceMock.Verify(s => s.DeleteAsync(recipe.Id, CancellationToken.None), Times.Once);
            _messageComponentMock.Verify(
                m => m.ShowInfoAsync("Data has been deleted successfully", It.IsAny<string>(), CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task DeleteAsync_WhenCancelled_DoesNotDeleteRecipe()
        {
            // Arrange
            var recipe = new RecipeModel { Id = Guid.NewGuid() };

            var cut = RenderWithMessageComponent();

            var method = typeof(RecipesOverview).GetMethod("DeleteAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            Task workTask = null!;
            await cut.InvokeAsync(() => { workTask = (Task)method!.Invoke(cut.Instance, [recipe])!; });
            ClickConfirmDialogButton(cut, confirm: false);
            await workTask;

            // Assert
            _recipeServiceMock.Verify(s => s.DeleteAsync(It.IsAny<Guid>(), CancellationToken.None), Times.Never);
        }

        // ---------- DataProviderAsync ----------
        [Test]
        public async Task DataProviderAsync_CallsService_SavesQuery_InSessionStorage_AndReturnsData()
        {
            // Arrange
            var items = new List<RecipeModel>
            {
                new() { Id = Guid.NewGuid() },
                new() { Id = Guid.NewGuid() },
            };

            var metadata = new Metadata
            {
                PageNumber = 1,
                PageSize = 20,
                TotalCount = 2
            };

            var paged = new PagedList<RecipeModel>(items, metadata);

            _recipeServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<RecipeModel>>(), CancellationToken.None))
                .ReturnsAsync(paged);

            var cut = RenderWithMessageComponent();

            var method = typeof(RecipesOverview).GetMethod("DataProviderAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var request = new GridDataProviderRequest<RecipeModel>
            {
                PageNumber = 1,
                PageSize = 20
            };

            // Act
            GridDataProviderResult<RecipeModel> result = await cut.InvokeAsync(async () =>
            {
                var task = (Task<GridDataProviderResult<RecipeModel>>)method!
                    .Invoke(cut.Instance, [request])!;
                return await task;
            });

            // Assert
            _recipeServiceMock.Verify(
                s => s.SearchAsync(It.Is<QueryParameters<RecipeModel>>(q =>
                    q.PageNumber == 1 && q.PageSize == 20), CancellationToken.None),
                Times.Exactly(2));

            _sessionStorageMock.Verify(
                s => s.SetItemAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
                Times.Once);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Data!.Count(), Is.EqualTo(2));
                Assert.That(result.TotalCount, Is.EqualTo(2));
            }
        }

        // ---------- OnRecipeCategoryChangedAsync ----------
        [Test]
        public async Task OnRecipeCategoryChangedAsync_PersistsFilterId_AndIncrementsGridKey()
        {
            // Arrange
            var cut = RenderWithMessageComponent();
            cut.Instance.RecipeCategoryFilterId = Guid.NewGuid().ToString();

            // Pin the one-time category-filter correction (OnAfterRenderAsync) as already applied,
            // so it doesn't also bump _gridKey here and conflate with the increment under test.
            var correctionAppliedField = typeof(RecipesOverview).GetField("_categoryFilterCorrectionApplied", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(correctionAppliedField, Is.Not.Null);
            correctionAppliedField!.SetValue(cut.Instance, true);

            var gridKeyField = typeof(RecipesOverview).GetField("_gridKey", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(gridKeyField, Is.Not.Null);
            var before = (int)gridKeyField!.GetValue(cut.Instance)!;

            var method = typeof(RecipesOverview).GetMethod("OnRecipeCategoryChangedAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [new ChangeEventArgs()])!;
                await task;
            });

            // Assert
            var after = (int)gridKeyField!.GetValue(cut.Instance)!;
            Assert.That(after, Is.EqualTo(before + 1));

            // The two explicit writes below are the behavior under test; incrementing _gridKey also
            // forces a grid remount via @key, which independently triggers its own data-provider
            // reload and can persist settings again, so assert at-least rather than an exact count.
            _sessionStorageMock.Verify(
                s => s.SetItemAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
                Times.AtLeast(2));
        }

        // ---------- OnNameFilterChangedAsync ----------
        [Test]
        public async Task OnNameFilterChangedAsync_WhenFilterChanged_UpdatesNameFilter_AndPersistsToSessionStorage()
        {
            // Arrange
            var cut = RenderWithMessageComponent();

            // Deterministically skip the debounce/grid-reset branch so the test is fast and isolated
            // from GridTemplate's own rendering behavior.
            var gridField = typeof(RecipesOverview).GetField("_recipesGrid", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(gridField, Is.Not.Null);
            gridField!.SetValue(cut.Instance, null);

            var method = typeof(RecipesOverview).GetMethod("OnNameFilterChangedAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var filterArgs = new FilterEventArgs("chicken", BlazorBootstrap.FilterOperator.Contains);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [filterArgs])!;
                await task;
            });

            // Assert
            Assert.That(cut.Instance.NameFilter, Is.EqualTo("chicken"));

            _sessionStorageMock.Verify(
                s => s.SetItemAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
                Times.Exactly(2));
        }

        [Test]
        public async Task OnNameFilterChangedAsync_WhenFilterUnchanged_StillPersists_ButReturnsEarly()
        {
            // Arrange
            var cut = RenderWithMessageComponent();

            // Skip the debounce/grid-reset branch so this test only observes session-storage
            // persistence, isolated from GridTemplate's own rendering/data-reload behavior.
            var gridField = typeof(RecipesOverview).GetField("_recipesGrid", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(gridField, Is.Not.Null);
            gridField!.SetValue(cut.Instance, null);

            var method = typeof(RecipesOverview).GetMethod("OnNameFilterChangedAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            var filterArgs = new FilterEventArgs("chicken", BlazorBootstrap.FilterOperator.Contains);

            // First call establishes NameFilter = "chicken"
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [filterArgs])!;
                await task;
            });

            // Act - same text/operator again, so filterChanged is false
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [filterArgs])!;
                await task;
            });

            // Assert - both invocations persist (2 session writes each), regardless of the filterChanged branch
            _sessionStorageMock.Verify(
                s => s.SetItemAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
                Times.Exactly(4));
        }

        // ---------- AddToMealPlanAsync ----------

        [Test]
        public async Task AddToMealPlanAsync_WhenNoCurrentPlan_CreatesPlanWithRecipeAndShowsCreatedMessage()
        {
            // Arrange
            var recipe = new RecipeModel { Id = Guid.NewGuid(), Name = "Pasta" };

            _mealPlanServiceMock
                .Setup(s => s.GetCurrentAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync((MealPlanModel?)null);
            _mealPlanServiceMock
                .Setup(s => s.GetMenuName(It.IsAny<string>()))
                .Returns("Meniu 2025/23");
            _mealPlanServiceMock
                .Setup(s => s.AddAsync(It.IsAny<MealPlanEditModel>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new CommandResponse { Succeeded = true });

            var cut = RenderWithMessageComponent();

            // Act
            await InvokeAddToMealPlanAsync(cut, recipe);

            // Assert — plan created with the recipe included
            _mealPlanServiceMock.Verify(
                s => s.AddAsync(
                    It.Is<MealPlanEditModel>(m =>
                        m.Name == "Meniu 2025/23" &&
                        m.Recipes != null &&
                        m.Recipes.Count == 1 &&
                        m.Recipes[0].Id == recipe.Id),
                    It.IsAny<CancellationToken>()),
                Times.Once);

            _messageComponentMock.Verify(
                m => m.ShowInfoAsync(
                    It.Is<string>(s => s.Contains("created")),
                    It.IsAny<string>(),
                    CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task AddToMealPlanAsync_WhenNoCurrentPlan_InvokesRefreshCallback()
        {
            // Arrange
            var recipe = new RecipeModel { Id = Guid.NewGuid() };
            var refreshCalled = false;

            _mealPlanServiceMock
                .Setup(s => s.GetCurrentAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync((MealPlanModel?)null);
            _mealPlanServiceMock
                .Setup(s => s.GetMenuName(It.IsAny<string>()))
                .Returns("Meniu 2025/23");
            _mealPlanServiceMock
                .Setup(s => s.AddAsync(It.IsAny<MealPlanEditModel>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new CommandResponse { Succeeded = true });

            var cut = RenderWithRefreshCallback(() => refreshCalled = true);

            // Act
            await InvokeAddToMealPlanAsync(cut, recipe);

            // Assert
            Assert.That(refreshCalled, Is.True);
        }

        [Test]
        public async Task AddToMealPlanAsync_WhenNoCurrentPlan_AndCreateFails_ShowsError()
        {
            // Arrange
            var recipe = new RecipeModel { Id = Guid.NewGuid() };

            _mealPlanServiceMock
                .Setup(s => s.GetCurrentAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync((MealPlanModel?)null);
            _mealPlanServiceMock
                .Setup(s => s.GetMenuName(It.IsAny<string>()))
                .Returns("Meniu 2025/23");
            _mealPlanServiceMock
                .Setup(s => s.AddAsync(It.IsAny<MealPlanEditModel>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new CommandResponse { Succeeded = false, Message = "save error" });

            var cut = RenderWithMessageComponent();

            // Act
            await InvokeAddToMealPlanAsync(cut, recipe);

            // Assert
            _messageComponentMock.Verify(
                m => m.ShowErrorAsync("save error", It.IsAny<string>(), It.IsAny<Exception>(), CancellationToken.None),
                Times.Once);
            _mealPlanServiceMock.Verify(
                s => s.UpdateAsync(It.IsAny<MealPlanEditModel>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Test]
        public async Task AddToMealPlanAsync_WhenCurrentPlanExists_AddsRecipeAndShowsInfo()
        {
            // Arrange
            var planId = Guid.NewGuid();
            var recipe = new RecipeModel { Id = Guid.NewGuid(), Name = "Salad" };
            var currentPlan = new MealPlanModel { Id = planId, Name = "This week" };
            var editModel = new MealPlanEditModel { Id = planId, Name = "This week", Recipes = [] };

            _mealPlanServiceMock
                .Setup(s => s.GetCurrentAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(currentPlan);
            _mealPlanServiceMock
                .Setup(s => s.GetEditAsync(planId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(editModel);
            _mealPlanServiceMock
                .Setup(s => s.UpdateAsync(It.IsAny<MealPlanEditModel>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new CommandResponse { Succeeded = true });

            var cut = RenderWithMessageComponent();

            // Act
            await InvokeAddToMealPlanAsync(cut, recipe);

            // Assert
            _mealPlanServiceMock.Verify(
                s => s.UpdateAsync(
                    It.Is<MealPlanEditModel>(m => m.Recipes!.Any(r => r.Id == recipe.Id)),
                    It.IsAny<CancellationToken>()),
                Times.Once);

            _messageComponentMock.Verify(
                m => m.ShowInfoAsync(
                    "Recipe has been added successfully",
                    It.IsAny<string>(),
                    CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task AddToMealPlanAsync_WhenCurrentPlanExists_AndRecipeAlreadyAdded_AddsAgainAndUpdates()
        {
            // Arrange
            var planId = Guid.NewGuid();
            var recipeId = Guid.NewGuid();
            var recipe = new RecipeModel { Id = recipeId };
            var currentPlan = new MealPlanModel { Id = planId };
            var editModel = new MealPlanEditModel
            {
                Id = planId,
                Recipes = [new RecipeModel { Id = recipeId }]
            };

            _mealPlanServiceMock
                .Setup(s => s.GetCurrentAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(currentPlan);
            _mealPlanServiceMock
                .Setup(s => s.GetEditAsync(planId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(editModel);
            _mealPlanServiceMock
                .Setup(s => s.UpdateAsync(It.IsAny<MealPlanEditModel>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new CommandResponse { Succeeded = true });

            var cut = RenderWithMessageComponent();

            // Act
            await InvokeAddToMealPlanAsync(cut, recipe);

            // Assert — duplicate is allowed; plan is updated with the extra copy
            _mealPlanServiceMock.Verify(
                s => s.UpdateAsync(It.IsAny<MealPlanEditModel>(), It.IsAny<CancellationToken>()),
                Times.Once);
            _messageComponentMock.Verify(
                m => m.ShowInfoAsync(It.IsAny<string>(), It.IsAny<string>(), CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task AddToMealPlanAsync_WhenCurrentPlanExists_AndUpdateFails_ShowsError()
        {
            // Arrange
            var planId = Guid.NewGuid();
            var recipe = new RecipeModel { Id = Guid.NewGuid() };
            var currentPlan = new MealPlanModel { Id = planId };
            var editModel = new MealPlanEditModel { Id = planId, Recipes = [] };

            _mealPlanServiceMock
                .Setup(s => s.GetCurrentAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(currentPlan);
            _mealPlanServiceMock
                .Setup(s => s.GetEditAsync(planId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(editModel);
            _mealPlanServiceMock
                .Setup(s => s.UpdateAsync(It.IsAny<MealPlanEditModel>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new CommandResponse { Succeeded = false, Message = "update failed" });

            var cut = RenderWithMessageComponent();

            // Act
            await InvokeAddToMealPlanAsync(cut, recipe);

            // Assert
            _messageComponentMock.Verify(
                m => m.ShowErrorAsync("update failed", It.IsAny<string>(), It.IsAny<Exception>(), CancellationToken.None),
                Times.Once);
        }

        // ---------- ShareAllAsync ----------
        [Test]
        public async Task ShareAllAsync_ReturnsSilently_WhenModalServiceNotAvailable()
        {
            // Arrange
            var cut = RenderWithMessageComponent();

            var method = typeof(RecipesOverview).GetMethod("ShareAllAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method.Invoke(cut.Instance, [])!;
                await task;
            });

            // Assert
            _recipeServiceMock.Verify(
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

            var method = typeof(RecipesOverview).GetMethod("ShareAllAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method.Invoke(cut.Instance, [])!;
                await task;
            });

            // Assert
            _recipeServiceMock.Verify(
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

            _recipeServiceMock
                .Setup(s => s.ShareAllAsync(targetUserId, null, CancellationToken.None))
                .ReturnsAsync(new JobStartedCommandResponse { Succeeded = true, JobId = jobId });

            var cut = RenderWithModalService(modalServiceMock.Object);

            var method = typeof(RecipesOverview).GetMethod("ShareAllAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method.Invoke(cut.Instance, [])!;
                await task;
            });
            await cut.InvokeAsync(() =>
                _shareProgressClientMock.Raise(c => c.ProgressReceived += null, new JobStatusModel { JobId = jobId, Status = JobStatus.Completed, PercentComplete = 100 }));

            // Assert
            _recipeServiceMock.Verify(s => s.ShareAllAsync(targetUserId, null, CancellationToken.None), Times.Once);
            _shareProgressClientMock.Verify(c => c.ConnectAsync(jobId, It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
            _messageComponentMock.Verify(
                m => m.ShowInfoAsync("All recipes have been shared successfully", It.IsAny<string>(), CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task ShareAllAsync_WithStoredGridFilter_PassesFilterToService()
        {
            // Arrange
            const string targetUserId = "user2";

            var storedParameters = new QueryParameters<RecipeModel>
            {
                Filters = [new Common.Pagination.FilterItem("Name", "Soup", Common.Pagination.FilterOperator.Contains, StringComparison.OrdinalIgnoreCase)],
                Sorting = [],
                PageNumber = 1,
                PageSize = 20
            };
            // The GetItemAsync<string?> overload is the single underlying call every SessionExtensions.GetItemAsync<T>
            // makes (see SessionExtensions.GetKey<T>) - it dispatches on a per-type-derived key, so the mock must
            // match that specific key rather than It.IsAny<string>(), or it would also intercept and corrupt the
            // unrelated plain-string RecipeCategoryFilterId lookup made during OnInitializedAsync/OnAfterRenderAsync.
            var queryParametersKey = typeof(QueryParameters<RecipeModel>).FullName;
            _sessionStorageMock
                .Setup(s => s.GetItemAsync<string?>(queryParametersKey, It.IsAny<CancellationToken>()))
                .ReturnsAsync(Newtonsoft.Json.JsonConvert.SerializeObject(storedParameters));

            var modalReferenceMock = new Mock<IModalReference>(MockBehavior.Strict);
            modalReferenceMock.Setup(m => m.Result).Returns(Task.FromResult(ModalResult.Ok<object>(targetUserId)));

            var modalServiceMock = new Mock<IModalService>(MockBehavior.Strict);
            modalServiceMock.Setup(m => m.Show<RecipeShareUserSelection>(It.IsAny<string>())).Returns(modalReferenceMock.Object);

            IEnumerable<Common.Pagination.FilterItem>? capturedFilters = null;
            _recipeServiceMock
                .Setup(s => s.ShareAllAsync(targetUserId, It.IsAny<IEnumerable<Common.Pagination.FilterItem>?>(), CancellationToken.None))
                .Callback<string, IEnumerable<Common.Pagination.FilterItem>?, CancellationToken>((_, filters, _) => capturedFilters = filters)
                .ReturnsAsync(new JobStartedCommandResponse { Succeeded = true, JobId = Guid.NewGuid() });

            var cut = RenderWithModalService(modalServiceMock.Object);

            var method = typeof(RecipesOverview).GetMethod("ShareAllAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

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
                Assert.That(filter.Value, Is.EqualTo("Soup"));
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

            _recipeServiceMock
                .Setup(s => s.ShareAllAsync(targetUserId, null, CancellationToken.None))
                .ReturnsAsync((JobStartedCommandResponse?)null);

            var cut = RenderWithModalService(modalServiceMock.Object);

            var method = typeof(RecipesOverview).GetMethod("ShareAllAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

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
        public async Task ShareAllAsync_ShowsResponseMessage_WhenStartFailed()
        {
            // Arrange
            const string targetUserId = "user2";

            var modalReferenceMock = new Mock<IModalReference>(MockBehavior.Strict);
            modalReferenceMock.Setup(m => m.Result).Returns(Task.FromResult(ModalResult.Ok<object>(targetUserId)));

            var modalServiceMock = new Mock<IModalService>(MockBehavior.Strict);
            modalServiceMock.Setup(m => m.Show<RecipeShareUserSelection>(It.IsAny<string>())).Returns(modalReferenceMock.Object);

            _recipeServiceMock
                .Setup(s => s.ShareAllAsync(targetUserId, null, CancellationToken.None))
                .ReturnsAsync(new JobStartedCommandResponse { Succeeded = false, Message = "Name clash could not be resolved" });

            var cut = RenderWithModalService(modalServiceMock.Object);

            var method = typeof(RecipesOverview).GetMethod("ShareAllAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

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
        public async Task ShareAllAsync_ProgressReportsFailure_ShowsJobErrorMessage()
        {
            // Arrange
            const string targetUserId = "user2";
            var jobId = Guid.NewGuid();

            var modalReferenceMock = new Mock<IModalReference>(MockBehavior.Strict);
            modalReferenceMock.Setup(m => m.Result).Returns(Task.FromResult(ModalResult.Ok<object>(targetUserId)));

            var modalServiceMock = new Mock<IModalService>(MockBehavior.Strict);
            modalServiceMock.Setup(m => m.Show<RecipeShareUserSelection>(It.IsAny<string>())).Returns(modalReferenceMock.Object);

            _recipeServiceMock
                .Setup(s => s.ShareAllAsync(targetUserId, null, CancellationToken.None))
                .ReturnsAsync(new JobStartedCommandResponse { Succeeded = true, JobId = jobId });

            var cut = RenderWithModalService(modalServiceMock.Object);

            var method = typeof(RecipesOverview).GetMethod("ShareAllAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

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