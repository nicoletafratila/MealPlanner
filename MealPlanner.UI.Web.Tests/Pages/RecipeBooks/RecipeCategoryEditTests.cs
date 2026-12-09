using System.Reflection;
using Bunit;
using Common.Models;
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
    public class RecipeCategoryEditTests
    {
        private BunitContext _ctx = null!;
        private Mock<IRecipeCategoryService> _recipeCategoryServiceMock = null!;
        private Mock<IMessageComponent> _messageComponentMock = null!;

        [SetUp]
        public void SetUp()
        {
            _ctx = new BunitContext();

            _recipeCategoryServiceMock = new Mock<IRecipeCategoryService>(MockBehavior.Strict);
            _messageComponentMock = new Mock<IMessageComponent>(MockBehavior.Loose);

            _ctx.Services.AddSingleton(_recipeCategoryServiceMock.Object);
            _ctx.Services.AddSingleton(_messageComponentMock.Object);

            _ctx.Services.AddBlazorBootstrap();
            _ctx.Services.AddLogging();
        }

        [TearDown]
        public void TearDown()
        {
            _ctx.Dispose();
        }

        private IRenderedComponent<RecipeCategoryEdit> RenderComponent(string? id = null)
        {
            return _ctx.Render<RecipeCategoryEdit>(parameters =>
            {
                if (id is not null)
                {
                    parameters.Add(p => p.Id, id);
                }

                parameters.AddCascadingValue("MessageComponent", _messageComponentMock.Object);
            });
        }

        private static void ClickConfirmDialogButton(IRenderedComponent<RecipeCategoryEdit> cut, bool confirm)
        {
            // RecipeCategoryEdit sets YesButtonColor = Success and NoButtonColor = Danger on its ConfirmDialogOptions.
            var selector = confirm ? "button.btn-success.px-4" : "button.btn-danger.me-md-2.px-4";
            cut.WaitForElement(selector).Click();
        }

        // ---------- OnInitializedAsync ----------
        [Test]
        public void OnInitializedAsync_WithNullOrZeroId_CreatesNewRecipeCategory()
        {
            // Act
            var cut = RenderComponent(id: "0");

            // Assert
            Assert.That(cut.Instance.RecipeCategory, Is.Not.Null);
            Assert.That(cut.Instance.RecipeCategory.Id, Is.EqualTo(Guid.Empty));

            _recipeCategoryServiceMock.Verify(
                s => s.GetEditAsync(It.IsAny<Guid>(), CancellationToken.None),
                Times.Never);
        }

        [Test]
        public void OnInitializedAsync_WithValidId_LoadsRecipeCategory()
        {
            // Arrange
            var id = Guid.NewGuid();
            var existing = new RecipeCategoryEditModel
            {
                Id = id,
                Name = "Breakfast"
            };

            _recipeCategoryServiceMock
                .Setup(s => s.GetEditAsync(id, CancellationToken.None))
                .ReturnsAsync(existing);

            // Act
            var cut = RenderComponent(id: id.ToString());

            using (Assert.EnterMultipleScope())
            {
                // Assert
                Assert.That(cut.Instance.RecipeCategory.Id, Is.EqualTo(id));
                Assert.That(cut.Instance.RecipeCategory.Name, Is.EqualTo("Breakfast"));
            }

            _recipeCategoryServiceMock.Verify(s => s.GetEditAsync(id, CancellationToken.None), Times.Once);
        }

        [Test]
        public void OnInitializedAsync_WithValidId_NullFromService_FallsBackToCategoryWithId()
        {
            // Arrange
            var id = Guid.NewGuid();
            _recipeCategoryServiceMock
                .Setup(s => s.GetEditAsync(id, CancellationToken.None))
                .ReturnsAsync((RecipeCategoryEditModel?)null);

            // Act
            var cut = RenderComponent(id: id.ToString());

            // Assert
            Assert.That(cut.Instance.RecipeCategory.Id, Is.EqualTo(id));
            _recipeCategoryServiceMock.Verify(s => s.GetEditAsync(id, CancellationToken.None), Times.Once);
        }

        // ---------- SaveCoreAsync ----------
        [Test]
        public async Task SaveCoreAsync_AddsRecipeCategory_WhenIdIsZero()
        {
            // Arrange
            var response = new CommandResponse { Succeeded = true, Message = "ok" };

            _recipeCategoryServiceMock
                .Setup(s => s.AddAsync(It.IsAny<RecipeCategoryEditModel>(), CancellationToken.None))
                .ReturnsAsync(response);

            var cut = RenderComponent(id: "0");

            var category = new RecipeCategoryEditModel { Id = Guid.Empty, Name = "New Category" };

            var method = typeof(RecipeCategoryEdit).GetMethod("SaveCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [category])!;
                await task;
            });

            // Assert
            _recipeCategoryServiceMock.Verify(
                s => s.AddAsync(It.Is<RecipeCategoryEditModel>(c => c.Name == "New Category"), CancellationToken.None),
                Times.Once);

            _messageComponentMock.Verify(
                m => m.ShowInfoAsync("Data has been saved successfully", It.IsAny<string>(), CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task SaveCoreAsync_UpdatesRecipeCategory_WhenIdIsNonZero()
        {
            // Arrange
            var response = new CommandResponse { Succeeded = true, Message = "ok" };

            var id = Guid.NewGuid();
            var existing = new RecipeCategoryEditModel
            {
                Id = id,
                Name = "Breakfast"
            };

            _recipeCategoryServiceMock
                .Setup(s => s.GetEditAsync(id, CancellationToken.None))
                .ReturnsAsync(existing);

            _recipeCategoryServiceMock
                .Setup(s => s.UpdateAsync(It.IsAny<RecipeCategoryEditModel>(), CancellationToken.None))
                .ReturnsAsync(response);

            var cut = RenderComponent(id: id.ToString());

            var category = new RecipeCategoryEditModel { Id = id, Name = "Updated Category" };

            var method = typeof(RecipeCategoryEdit).GetMethod("SaveCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [category])!;
                await task;
            });

            // Assert
            _recipeCategoryServiceMock.Verify(s => s.GetEditAsync(id, CancellationToken.None), Times.Once);
            _recipeCategoryServiceMock.Verify(
                s => s.UpdateAsync(It.Is<RecipeCategoryEditModel>(c => c.Id == id), CancellationToken.None),
                Times.Once);

            _messageComponentMock.Verify(
                m => m.ShowInfoAsync("Data has been saved successfully", It.IsAny<string>(), CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task SaveCoreAsync_ShowsGenericError_WhenResponseIsNull()
        {
            // Arrange
            _recipeCategoryServiceMock
                .Setup(s => s.AddAsync(It.IsAny<RecipeCategoryEditModel>(), CancellationToken.None))
                .ReturnsAsync((CommandResponse?)null);

            var cut = RenderComponent(id: "0");

            var category = new RecipeCategoryEditModel { Id = Guid.Empty, Name = "New Category" };

            var method = typeof(RecipeCategoryEdit).GetMethod("SaveCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [category])!;
                await task;
            });

            // Assert
            _messageComponentMock.Verify(
                m => m.ShowErrorAsync("Save failed. Please try again.", It.IsAny<string>(), It.IsAny<Exception>(), CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task SaveCoreAsync_ShowsResponseMessage_WhenFailed()
        {
            // Arrange
            var response = new CommandResponse
            {
                Succeeded = false,
                Message = "Validation error"
            };

            _recipeCategoryServiceMock
                .Setup(s => s.AddAsync(It.IsAny<RecipeCategoryEditModel>(), CancellationToken.None))
                .ReturnsAsync(response);

            var cut = RenderComponent(id: "0");

            var category = new RecipeCategoryEditModel { Id = Guid.Empty, Name = "New Category" };

            var method = typeof(RecipeCategoryEdit).GetMethod("SaveCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [category])!;
                await task;
            });

            // Assert
            _messageComponentMock.Verify(
                m => m.ShowErrorAsync("Validation error", It.IsAny<string>(), It.IsAny<Exception>(), CancellationToken.None),
                Times.Once);
        }

        // ---------- SaveAsync ----------
        [Test]
        public async Task SaveAsync_WhenIdIsZero_AddsRecipeCategory_AndShowsInfo()
        {
            // Arrange
            _recipeCategoryServiceMock
                .Setup(s => s.AddAsync(It.IsAny<RecipeCategoryEditModel>(), CancellationToken.None))
                .ReturnsAsync(new CommandResponse { Succeeded = true });

            var cut = RenderComponent(id: "0");
            cut.Instance.RecipeCategory = new RecipeCategoryEditModel { Id = Guid.Empty, Name = "New Category" };

            var method = typeof(RecipeCategoryEdit).GetMethod("SaveAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [])!;
                await task;
            });

            // Assert
            _recipeCategoryServiceMock.Verify(
                s => s.AddAsync(It.Is<RecipeCategoryEditModel>(c => c.Name == "New Category"), CancellationToken.None),
                Times.Once);

            _messageComponentMock.Verify(
                m => m.ShowInfoAsync("Data has been saved successfully", It.IsAny<string>(), CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task SaveAsync_WhenIdIsNonZero_UpdatesRecipeCategory_AndShowsInfo()
        {
            // Arrange
            var id = Guid.NewGuid();
            var existing = new RecipeCategoryEditModel
            {
                Id = id,
                Name = "Breakfast"
            };

            _recipeCategoryServiceMock
                .Setup(s => s.GetEditAsync(id, CancellationToken.None))
                .ReturnsAsync(existing);

            _recipeCategoryServiceMock
                .Setup(s => s.UpdateAsync(It.IsAny<RecipeCategoryEditModel>(), CancellationToken.None))
                .ReturnsAsync(new CommandResponse { Succeeded = true });

            var cut = RenderComponent(id: id.ToString());
            cut.Instance.RecipeCategory = new RecipeCategoryEditModel { Id = id, Name = "Updated Category" };

            var method = typeof(RecipeCategoryEdit).GetMethod("SaveAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [])!;
                await task;
            });

            // Assert
            _recipeCategoryServiceMock.Verify(
                s => s.UpdateAsync(It.Is<RecipeCategoryEditModel>(c => c.Id == id && c.Name == "Updated Category"), CancellationToken.None),
                Times.Once);

            _messageComponentMock.Verify(
                m => m.ShowInfoAsync("Data has been saved successfully", It.IsAny<string>(), CancellationToken.None),
                Times.Once);
        }

        // ---------- DeleteAsync / DeleteCoreAsync ----------
        [Test]
        public async Task DeleteAsync_DoesNothing_WhenRecipeCategoryIdIsZero()
        {
            // Arrange
            var cut = RenderComponent(id: "0");
            cut.Instance.RecipeCategory = new RecipeCategoryEditModel { Id = Guid.Empty };

            var method = typeof(RecipeCategoryEdit).GetMethod("DeleteAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [])!;
                await task;
            });

            // Assert
            _recipeCategoryServiceMock.Verify(
                s => s.DeleteAsync(It.IsAny<Guid>(), CancellationToken.None),
                Times.Never);
        }

        [Test]
        public async Task DeleteAsync_WhenConfirmed_DeletesCategory_AndNavigatesToOverview()
        {
            // Arrange
            var id = Guid.NewGuid();
            var existing = new RecipeCategoryEditModel
            {
                Id = id,
                Name = "Breakfast"
            };

            _recipeCategoryServiceMock
                .Setup(s => s.GetEditAsync(id, CancellationToken.None))
                .ReturnsAsync(existing);

            _recipeCategoryServiceMock
                .Setup(s => s.DeleteAsync(id, CancellationToken.None))
                .ReturnsAsync(new CommandResponse { Succeeded = true });

            var cut = RenderComponent(id: id.ToString());

            var method = typeof(RecipeCategoryEdit).GetMethod("DeleteAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            Task workTask = null!;
            await cut.InvokeAsync(() => { workTask = (Task)method!.Invoke(cut.Instance, [])!; });
            ClickConfirmDialogButton(cut, confirm: true);
            await workTask;

            // Assert
            _recipeCategoryServiceMock.Verify(s => s.DeleteAsync(id, CancellationToken.None), Times.Once);
            _messageComponentMock.Verify(
                m => m.ShowInfoAsync("Data has been deleted successfully", It.IsAny<string>(), CancellationToken.None),
                Times.Once);

            var nav = _ctx.Services.GetRequiredService<NavigationManager>();
            Assert.That(nav.Uri, Does.EndWith("recipebooks/recipecategoriesoverview"));
        }

        [Test]
        public async Task DeleteAsync_WhenCancelled_DoesNotDeleteCategory()
        {
            // Arrange
            var id = Guid.NewGuid();
            var existing = new RecipeCategoryEditModel
            {
                Id = id,
                Name = "Breakfast"
            };

            _recipeCategoryServiceMock
                .Setup(s => s.GetEditAsync(id, CancellationToken.None))
                .ReturnsAsync(existing);

            var cut = RenderComponent(id: id.ToString());

            var method = typeof(RecipeCategoryEdit).GetMethod("DeleteAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            Task workTask = null!;
            await cut.InvokeAsync(() => { workTask = (Task)method!.Invoke(cut.Instance, [])!; });
            ClickConfirmDialogButton(cut, confirm: false);
            await workTask;

            // Assert
            _recipeCategoryServiceMock.Verify(s => s.DeleteAsync(It.IsAny<Guid>(), CancellationToken.None), Times.Never);
        }

        [Test]
        public async Task DeleteCoreAsync_Deletes_WhenResponseSucceeded()
        {
            // Arrange
            var response = new CommandResponse
            {
                Succeeded = true,
                Message = "ok"
            };

            var id = Guid.NewGuid();
            var existing = new RecipeCategoryEditModel
            {
                Id = id,
                Name = "Breakfast"
            };

            _recipeCategoryServiceMock
                .Setup(s => s.GetEditAsync(id, CancellationToken.None))
                .ReturnsAsync(existing);

            _recipeCategoryServiceMock
                .Setup(s => s.DeleteAsync(id, CancellationToken.None))
                .ReturnsAsync(response);

            var cut = RenderComponent(id: id.ToString());

            var category = new RecipeCategoryEditModel { Id = id, Name = "ToDelete" };

            var method = typeof(RecipeCategoryEdit).GetMethod("DeleteCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [category])!;
                await task;
            });

            // Assert
            _recipeCategoryServiceMock.Verify(s => s.GetEditAsync(id, CancellationToken.None), Times.Once);
            _recipeCategoryServiceMock.Verify(s => s.DeleteAsync(id, CancellationToken.None), Times.Once);
            _messageComponentMock.Verify(
                m => m.ShowInfoAsync("Data has been deleted successfully", It.IsAny<string>(), CancellationToken.None),
                Times.Once);

            var nav = _ctx.Services.GetRequiredService<NavigationManager>();
            Assert.That(nav.Uri, Does.EndWith("recipebooks/recipecategoriesoverview"));
        }

        [Test]
        public async Task DeleteCoreAsync_ShowsGenericError_WhenResponseNull()
        {
            // Arrange
            var id = Guid.NewGuid();
            var existing = new RecipeCategoryEditModel
            {
                Id = id,
                Name = "Breakfast"
            };

            _recipeCategoryServiceMock
                .Setup(s => s.GetEditAsync(id, CancellationToken.None))
                .ReturnsAsync(existing);

            _recipeCategoryServiceMock
                .Setup(s => s.DeleteAsync(id, CancellationToken.None))
                .ReturnsAsync((CommandResponse?)null);

            var cut = RenderComponent(id: id.ToString());

            var category = new RecipeCategoryEditModel { Id = id };

            var method = typeof(RecipeCategoryEdit).GetMethod("DeleteCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [category])!;
                await task;
            });

            // Assert
            _recipeCategoryServiceMock.Verify(s => s.GetEditAsync(id, CancellationToken.None), Times.Once);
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
            var existing = new RecipeCategoryEditModel
            {
                Id = id,
                Name = "Breakfast"
            };

            _recipeCategoryServiceMock
                .Setup(s => s.GetEditAsync(id, CancellationToken.None))
                .ReturnsAsync(existing);

            _recipeCategoryServiceMock
                .Setup(s => s.DeleteAsync(id, CancellationToken.None))
                .ReturnsAsync(response);

            var cut = RenderComponent(id: id.ToString());

            var category = new RecipeCategoryEditModel { Id = id };

            var method = typeof(RecipeCategoryEdit).GetMethod("DeleteCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [category])!;
                await task;
            });

            // Assert
            _recipeCategoryServiceMock.Verify(s => s.GetEditAsync(id, CancellationToken.None), Times.Once);
            _messageComponentMock.Verify(
                m => m.ShowErrorAsync("Delete failed because of dependency", It.IsAny<string>(), It.IsAny<Exception>(), CancellationToken.None),
                Times.Once);
        }

        // ---------- NavigateToOverview ----------
        [Test]
        public void NavigateToOverview_NavigatesToOverviewUrl()
        {
            // Arrange
            var cut = RenderComponent(id: "0");
            var navManager = _ctx.Services.GetRequiredService<NavigationManager>();

            var method = typeof(RecipeCategoryEdit).GetMethod("NavigateToOverview", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            cut.InvokeAsync(() => method!.Invoke(cut.Instance, []));

            // Assert
            Assert.That(navManager.Uri, Does.EndWith("recipebooks/recipecategoriesoverview"));
        }
    }
}