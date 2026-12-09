using System.Reflection;
using Blazored.Modal;
using Blazored.Modal.Services;
using Bunit;
using Common.Models;
using Common.Pagination;
using Common.UI;
using MealPlanner.Services.Http;
using MealPlanner.Shared.Models;
using MealPlanner.UI.Web.Pages.MealPlans;
using MealPlanner.UI.Web.Pages.RecipeBooks;
using MealPlanner.UI.Web.Tests.Pages.RecipeBooks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using RecipeBook.Services.Http;
using RecipeBook.Shared.Models;

namespace MealPlanner.UI.Web.Tests.Pages.MealPlans
{
    [TestFixture]
    public class ShopEditTests
    {
        private BunitContext _ctx = null!;
        private Mock<IShopService> _shopServiceMock = null!;
        private Mock<IProductCategoryService> _productCategoryServiceMock = null!;
        private Mock<IMessageComponent> _messageComponentMock = null!;

        [SetUp]
        public void SetUp()
        {
            _ctx = new BunitContext();

            _shopServiceMock = new Mock<IShopService>(MockBehavior.Strict);
            _productCategoryServiceMock = new Mock<IProductCategoryService>(MockBehavior.Strict);
            _messageComponentMock = new Mock<IMessageComponent>(MockBehavior.Loose);

            _ctx.Services.AddSingleton(_shopServiceMock.Object);
            _ctx.Services.AddSingleton(_productCategoryServiceMock.Object);
            _ctx.Services.AddSingleton(_messageComponentMock.Object);

            _ctx.Services.AddBlazorBootstrap();
            _ctx.Services.AddLogging();
            _ctx.Services.AddBlazoredModal();
        }

        [TearDown]
        public void TearDown()
        {
            _ctx.Dispose();
        }

        private void ArrangeCategories()
        {
            _productCategoryServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<ProductCategoryModel>>(), CancellationToken.None))
                .ReturnsAsync(new PagedList<ProductCategoryModel>([], new Metadata()));
        }

        private IRenderedComponent<ShopEdit> RenderComponent(string? id = null, IModalService? modalService = null)
        {
            return _ctx.Render<ShopEdit>(ps =>
            {
                if (id is not null)
                    ps.Add(p => p.Id, id);

                ps.AddCascadingValue("MessageComponent", _messageComponentMock.Object);

                if (modalService is not null)
                    ps.AddCascadingValue(modalService);
            });
        }

        private static void ClickConfirmDialogButton(IRenderedComponent<ShopEdit> cut, bool confirm)
        {
            // ShopEdit sets YesButtonColor = Success and NoButtonColor = Danger on its ConfirmDialogOptions.
            var selector = confirm ? "button.btn-success.px-4" : "button.btn-danger.me-md-2.px-4";
            cut.WaitForElement(selector).Click();
        }

        // ---------- OnInitializedAsync ----------
        [Test]
        public void OnInitializedAsync_WithIdZero_CreatesNewShop()
        {
            // Arrange
            var categories = new PagedList<ProductCategoryModel>(
                [new() { Id = Guid.NewGuid() }],
                new Metadata());

            _productCategoryServiceMock
                .Setup(s => s.SearchAsync(It.IsAny<QueryParameters<ProductCategoryModel>>(), CancellationToken.None))
                .ReturnsAsync(categories);

            // Act
            var cut = RenderComponent("0");

            // Assert
            Assert.That(cut.Instance.Shop, Is.Not.Null);
            Assert.That(cut.Instance.Shop!.Id, Is.EqualTo(Guid.Empty));

            _shopServiceMock.Verify(
                s => s.GetEditAsync(It.IsAny<Guid>(), CancellationToken.None),
                Times.Never);
        }

        [Test]
        public void OnInitializedAsync_WithNonZeroId_LoadsShop()
        {
            // Arrange
            ArrangeCategories();

            var id = Guid.NewGuid();
            var existing = new ShopEditModel([])
            {
                Id = id,
                Name = "Loaded Shop"
            };

            _shopServiceMock
                .Setup(s => s.GetEditAsync(id, CancellationToken.None))
                .ReturnsAsync(existing);

            // Act
            var cut = RenderComponent(id.ToString());

            // Assert
            Assert.That(cut.Instance.Shop, Is.Not.Null);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(cut.Instance.Shop!.Id, Is.EqualTo(id));
                Assert.That(cut.Instance.Shop!.Name, Is.EqualTo("Loaded Shop"));
            }

            _shopServiceMock.Verify(s => s.GetEditAsync(id, CancellationToken.None), Times.Once);
        }

        [Test]
        public void OnInitializedAsync_WithNonZeroId_NullFromService_FallsBackToEmptyShop()
        {
            // Arrange
            ArrangeCategories();

            var id = Guid.NewGuid();
            _shopServiceMock
                .Setup(s => s.GetEditAsync(id, CancellationToken.None))
                .ReturnsAsync((ShopEditModel?)null);

            // Act
            var cut = RenderComponent(id.ToString());

            // Assert
            Assert.That(cut.Instance.Shop, Is.Not.Null);
            Assert.That(cut.Instance.Shop!.Id, Is.EqualTo(Guid.Empty)); // constructed with default ctor
            _shopServiceMock.Verify(s => s.GetEditAsync(id, CancellationToken.None), Times.Once);
        }

        // ---------- SaveCoreAsync ----------
        [Test]
        public async Task SaveCoreAsync_AddsShop_WhenIdIsZero()
        {
            // Arrange
            ArrangeCategories();

            var response = new CommandResponse { Succeeded = true, Message = "ok" };

            _shopServiceMock
                .Setup(s => s.AddAsync(It.IsAny<ShopEditModel>(), CancellationToken.None))
                .ReturnsAsync(response);

            var cut = RenderComponent("0");

            var shop = new ShopEditModel([]) { Id = Guid.Empty, Name = "New Shop" };

            var method = typeof(ShopEdit).GetMethod("SaveCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [shop])!;
                await task;
            });

            // Assert
            _shopServiceMock.Verify(
                s => s.AddAsync(It.Is<ShopEditModel>(m => m.Name == "New Shop"), CancellationToken.None),
                Times.Once);

            _messageComponentMock.Verify(
                m => m.ShowInfoAsync("Data has been saved successfully", It.IsAny<string>(), CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task SaveCoreAsync_UpdatesShop_WhenIdIsNonZero()
        {
            // Arrange
            ArrangeCategories();

            var response = new CommandResponse { Succeeded = true, Message = "ok" };

            var id = Guid.NewGuid();
            var existing = new ShopEditModel([])
            {
                Id = id,
                Name = "Loaded Shop"
            };

            _shopServiceMock
                .Setup(s => s.GetEditAsync(id, CancellationToken.None))
                .ReturnsAsync(existing);

            _shopServiceMock
                .Setup(s => s.UpdateAsync(It.IsAny<ShopEditModel>(), CancellationToken.None))
                .ReturnsAsync(response);

            var cut = RenderComponent(id.ToString());

            var shop = new ShopEditModel([]) { Id = id, Name = "Updated Shop" };

            var method = typeof(ShopEdit).GetMethod("SaveCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [shop])!;
                await task;
            });

            // Assert
            _shopServiceMock.Verify(s => s.GetEditAsync(id, CancellationToken.None), Times.Once);
            _shopServiceMock.Verify(
                s => s.UpdateAsync(It.Is<ShopEditModel>(m => m.Id == id), CancellationToken.None),
                Times.Once);

            _messageComponentMock.Verify(
                m => m.ShowInfoAsync("Data has been saved successfully", It.IsAny<string>(), CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task SaveCoreAsync_ShowsGenericError_WhenResponseNull()
        {
            // Arrange
            ArrangeCategories();

            _shopServiceMock
                .Setup(s => s.AddAsync(It.IsAny<ShopEditModel>(), CancellationToken.None))
                .ReturnsAsync((CommandResponse?)null);

            var cut = RenderComponent("0");

            var shop = new ShopEditModel([]) { Id = Guid.Empty, Name = "New Shop" };

            var method = typeof(ShopEdit).GetMethod("SaveCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [shop])!;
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
            ArrangeCategories();

            var response = new CommandResponse
            {
                Succeeded = false,
                Message = "Validation error"
            };

            _shopServiceMock
                .Setup(s => s.AddAsync(It.IsAny<ShopEditModel>(), CancellationToken.None))
                .ReturnsAsync(response);

            var cut = RenderComponent("0");

            var shop = new ShopEditModel([]) { Id = Guid.Empty, Name = "New Shop" };

            var method = typeof(ShopEdit).GetMethod("SaveCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [shop])!;
                await task;
            });

            // Assert
            _messageComponentMock.Verify(
                m => m.ShowErrorAsync("Validation error", It.IsAny<string>(), It.IsAny<Exception>(), CancellationToken.None),
                Times.Once);
        }

        // ---------- SaveAsync ----------
        [Test]
        public async Task SaveAsync_AddsShop_UsingCurrentShop()
        {
            // Arrange
            ArrangeCategories();

            var response = new CommandResponse { Succeeded = true, Message = "ok" };

            _shopServiceMock
                .Setup(s => s.AddAsync(It.IsAny<ShopEditModel>(), CancellationToken.None))
                .ReturnsAsync(response);

            var cut = RenderComponent("0");
            cut.Instance.Shop.Name = "Button Save";

            var method = typeof(ShopEdit).GetMethod("SaveAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [])!;
                await task;
            });

            // Assert
            _shopServiceMock.Verify(
                s => s.AddAsync(It.Is<ShopEditModel>(m => m.Name == "Button Save"), CancellationToken.None),
                Times.Once);

            _messageComponentMock.Verify(
                m => m.ShowInfoAsync("Data has been saved successfully", It.IsAny<string>(), CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task SaveAsync_ShowsValidationFailure_WhenResponseFailed()
        {
            // Arrange
            ArrangeCategories();

            var response = new CommandResponse
            {
                Succeeded = false,
                Message = "Name is required"
            };

            _shopServiceMock
                .Setup(s => s.AddAsync(It.IsAny<ShopEditModel>(), CancellationToken.None))
                .ReturnsAsync(response);

            var cut = RenderComponent("0");

            var method = typeof(ShopEdit).GetMethod("SaveAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [])!;
                await task;
            });

            // Assert
            _messageComponentMock.Verify(
                m => m.ShowErrorAsync("Name is required", It.IsAny<string>(), It.IsAny<Exception>(), CancellationToken.None),
                Times.Once);
        }

        // ---------- DeleteAsync / DeleteCoreAsync ----------
        [Test]
        public async Task DeleteAsync_DoesNothing_WhenIdIsZero()
        {
            // Arrange
            ArrangeCategories();
            var cut = RenderComponent("0");
            cut.Instance.Shop = new ShopEditModel([]) { Id = Guid.Empty };

            var method = typeof(ShopEdit).GetMethod("DeleteAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [])!;
                await task;
            });

            // Assert
            _shopServiceMock.Verify(
                s => s.DeleteAsync(It.IsAny<Guid>(), CancellationToken.None),
                Times.Never);
        }

        [Test]
        public async Task DeleteCoreAsync_Deletes_WhenResponseSucceeded()
        {
            // Arrange
            ArrangeCategories();

            var response = new CommandResponse { Succeeded = true, Message = "ok" };

            var id = Guid.NewGuid();
            var existing = new ShopEditModel([])
            {
                Id = id,
                Name = "Loaded Shop"
            };

            _shopServiceMock
                .Setup(s => s.GetEditAsync(id, CancellationToken.None))
                .ReturnsAsync(existing);

            _shopServiceMock
                .Setup(s => s.DeleteAsync(id, CancellationToken.None))
                .ReturnsAsync(response);

            var cut = RenderComponent(id.ToString());

            var shop = new ShopEditModel([]) { Id = id };

            var method = typeof(ShopEdit).GetMethod("DeleteCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [shop])!;
                await task;
            });

            // Assert
            _shopServiceMock.Verify(s => s.GetEditAsync(id, CancellationToken.None), Times.Once);
            _shopServiceMock.Verify(s => s.DeleteAsync(id, CancellationToken.None), Times.Once);
            _messageComponentMock.Verify(
                m => m.ShowInfoAsync("Data has been deleted successfully", It.IsAny<string>(), CancellationToken.None),
                Times.Once);

            var nav = _ctx.Services.GetRequiredService<NavigationManager>();
            Assert.That(nav.Uri, Does.EndWith("mealplans/shopsoverview"));
        }

        [Test]
        public async Task DeleteCoreAsync_ShowsGenericError_WhenResponseNull()
        {
            // Arrange
            ArrangeCategories();

            var id = Guid.NewGuid();
            var existing = new ShopEditModel([])
            {
                Id = id,
                Name = "Loaded Shop"
            };

            _shopServiceMock
                .Setup(s => s.GetEditAsync(id, CancellationToken.None))
                .ReturnsAsync(existing);

            _shopServiceMock
                .Setup(s => s.DeleteAsync(id, CancellationToken.None))
                .ReturnsAsync((CommandResponse?)null);

            var cut = RenderComponent(id.ToString());

            var shop = new ShopEditModel([]) { Id = id };

            var method = typeof(ShopEdit).GetMethod("DeleteCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [shop])!;
                await task;
            });

            // Assert
            _shopServiceMock.Verify(s => s.GetEditAsync(id, CancellationToken.None), Times.Once);
            _messageComponentMock.Verify(
                m => m.ShowErrorAsync("Delete failed. Please try again.", It.IsAny<string>(), It.IsAny<Exception>(), CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task DeleteCoreAsync_ShowsResponseMessage_WhenFailed()
        {
            // Arrange
            ArrangeCategories();

            var response = new CommandResponse
            {
                Succeeded = false,
                Message = "Delete failed because of dependency"
            };

            var id = Guid.NewGuid();
            var existing = new ShopEditModel([])
            {
                Id = id,
                Name = "Loaded Shop"
            };

            _shopServiceMock
                .Setup(s => s.GetEditAsync(id, CancellationToken.None))
                .ReturnsAsync(existing);

            _shopServiceMock
                .Setup(s => s.DeleteAsync(id, CancellationToken.None))
                .ReturnsAsync(response);

            var cut = RenderComponent(id.ToString());

            var shop = new ShopEditModel([]) { Id = id };

            var method = typeof(ShopEdit).GetMethod("DeleteCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [shop])!;
                await task;
            });

            // Assert
            _shopServiceMock.Verify(s => s.GetEditAsync(id, CancellationToken.None), Times.Once);
            _messageComponentMock.Verify(
                m => m.ShowErrorAsync("Delete failed because of dependency", It.IsAny<string>(), It.IsAny<Exception>(), CancellationToken.None),
                Times.Once);
        }

        // ---------- DeleteAsync (full dialog flow) ----------
        [Test]
        public async Task DeleteAsync_DeletesShop_WhenConfirmationAccepted()
        {
            // Arrange
            ArrangeCategories();

            var response = new CommandResponse { Succeeded = true, Message = "ok" };

            var id = Guid.NewGuid();
            var existing = new ShopEditModel([]) { Id = id };

            _shopServiceMock
                .Setup(s => s.GetEditAsync(id, CancellationToken.None))
                .ReturnsAsync(existing);

            _shopServiceMock
                .Setup(s => s.DeleteAsync(id, CancellationToken.None))
                .ReturnsAsync(response);

            var cut = RenderComponent(id.ToString());

            var method = typeof(ShopEdit).GetMethod("DeleteAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            Task workTask = null!;
            await cut.InvokeAsync(() => { workTask = (Task)method!.Invoke(cut.Instance, [])!; });

            ClickConfirmDialogButton(cut, confirm: true);
            await workTask;

            // Assert
            _shopServiceMock.Verify(s => s.DeleteAsync(id, CancellationToken.None), Times.Once);

            var nav = _ctx.Services.GetRequiredService<NavigationManager>();
            Assert.That(nav.Uri, Does.EndWith("mealplans/shopsoverview"));
        }

        [Test]
        public async Task DeleteAsync_KeepsShop_WhenConfirmationDeclined()
        {
            // Arrange
            ArrangeCategories();

            var id = Guid.NewGuid();
            var existing = new ShopEditModel([]) { Id = id };

            _shopServiceMock
                .Setup(s => s.GetEditAsync(id, CancellationToken.None))
                .ReturnsAsync(existing);

            var cut = RenderComponent(id.ToString());

            var method = typeof(ShopEdit).GetMethod("DeleteAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            Task workTask = null!;
            await cut.InvokeAsync(() => { workTask = (Task)method!.Invoke(cut.Instance, [])!; });

            ClickConfirmDialogButton(cut, confirm: false);
            await workTask;

            // Assert
            _shopServiceMock.Verify(
                s => s.DeleteAsync(It.IsAny<Guid>(), CancellationToken.None),
                Times.Never);
        }

        // ---------- OnInputFileChangeAsync ----------
        [Test]
        public async Task OnInputFileChangeAsync_SetsImageContent_WhenWithinLimit()
        {
            // Arrange
            ArrangeCategories();
            var cut = RenderComponent("0");
            cut.Instance.Shop = new ShopEditModel { Id = Guid.NewGuid() };

            var bytes = new byte[] { 1, 2, 3, 4 };
            var file = new FakeBrowserFile(bytes, "img.png", "image/png");
            var args = new InputFileChangeEventArgs([file]);

            var method = typeof(ShopEdit).GetMethod("OnInputFileChangeAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [args])!;
                await task;
            });

            // Assert
            Assert.That(cut.Instance.Shop.ImageContent, Is.Not.Null);
            Assert.That(cut.Instance.Shop.ImageContent!.SequenceEqual(bytes), Is.True);
        }

        [Test]
        public async Task OnInputFileChangeAsync_ShowsError_WhenFileTooLarge()
        {
            // Arrange
            ArrangeCategories();
            var cut = RenderComponent("0");
            cut.Instance.Shop = new ShopEditModel { Id = Guid.NewGuid() };

            var bigBytes = new byte[1024 * 1024 * 5];
            var file = new FakeBrowserFile(bigBytes, "big.bin", "application/octet-stream", throwOnOpen: true);
            var args = new InputFileChangeEventArgs([file]);

            var method = typeof(ShopEdit).GetMethod("OnInputFileChangeAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method!.Invoke(cut.Instance, [args])!;
                await task;
            });

            // Assert
            _messageComponentMock.Verify(
                m => m.ShowErrorAsync(
                    "File size exceeds the limit. Maximum allowed size is <strong>3 MB</strong>.",
                    It.IsAny<string>(), It.IsAny<Exception>(), CancellationToken.None),
                Times.Once);
        }

        // ---------- CanMoveUp / CanMoveDown ----------
        [Test]
        public void CanMoveUp_True_WhenNotFirst()
        {
            // Arrange
            ArrangeCategories();
            var cut = RenderComponent("0");

            var seq = new List<ShopDisplaySequenceEditModel>
            {
                new() { Index = 1 },
                new() { Index = 2 },
                new() { Index = 3 }
            };

            cut.Instance.Shop.DisplaySequence = seq;

            var method = typeof(ShopEdit).GetMethod("CanMoveUp", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            var canMoveFirst = (bool)method!.Invoke(cut.Instance, [seq[0]])!;
            var canMoveSecond = (bool)method!.Invoke(cut.Instance, [seq[1]])!;

            using (Assert.EnterMultipleScope())
            {
                // Assert
                Assert.That(canMoveFirst, Is.False);
                Assert.That(canMoveSecond, Is.True);
            }
        }

        [Test]
        public void CanMoveDown_True_WhenNotLast()
        {
            // Arrange
            ArrangeCategories();
            var cut = RenderComponent("0");

            var seq = new List<ShopDisplaySequenceEditModel>
            {
                new() { Index = 1 },
                new() { Index = 2 },
                new() { Index = 3 }
            };

            cut.Instance.Shop.DisplaySequence = seq;

            var method = typeof(ShopEdit).GetMethod("CanMoveDown", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            var canMoveFirst = (bool)method!.Invoke(cut.Instance, [seq[0]])!;
            var canMoveLast = (bool)method!.Invoke(cut.Instance, [seq[2]])!;

            using (Assert.EnterMultipleScope())
            {
                // Assert
                Assert.That(canMoveFirst, Is.True);
                Assert.That(canMoveLast, Is.False);
            }
        }

        [Test]
        public void MoveUp_SwapsItem_WithPrevious()
        {
            // Arrange
            ArrangeCategories();
            var cut = RenderComponent("0");

            var item0 = new ShopDisplaySequenceEditModel { Value = 1 };
            var item1 = new ShopDisplaySequenceEditModel { Value = 2 };
            var item2 = new ShopDisplaySequenceEditModel { Value = 3 };
            cut.Instance.Shop.DisplaySequence = [item0, item1, item2];

            var method = typeof(ShopEdit).GetMethod("MoveUp", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act: move middle item up (item1, Value = 2)
            cut.InvokeAsync(() => method!.Invoke(cut.Instance, [item1]));

            var newSeq = cut.Instance.Shop.DisplaySequence;

            // Assert: item1 moved to position 0, item0 moved to position 1.
            // Values are renumbered to reflect the new positions (1..3),
            // and Index is reset 1..3 in that order.
            using (Assert.EnterMultipleScope())
            {
                Assert.That(newSeq[0], Is.SameAs(item1));
                Assert.That(newSeq[1], Is.SameAs(item0));

                Assert.That(newSeq[0].Value, Is.EqualTo(1));
                Assert.That(newSeq[1].Value, Is.EqualTo(2));
                Assert.That(newSeq[2].Value, Is.EqualTo(3));

                Assert.That(newSeq[0].Index, Is.EqualTo(1));
                Assert.That(newSeq[1].Index, Is.EqualTo(2));
                Assert.That(newSeq[2].Index, Is.EqualTo(3));
            }
        }

        [Test]
        public void MoveDown_SwapsItem_WithNext()
        {
            // Arrange
            ArrangeCategories();
            var cut = RenderComponent("0");

            var item0 = new ShopDisplaySequenceEditModel { Value = 1 };
            var item1 = new ShopDisplaySequenceEditModel { Value = 2 };
            var item2 = new ShopDisplaySequenceEditModel { Value = 3 };
            cut.Instance.Shop.DisplaySequence = [item0, item1, item2];

            var method = typeof(ShopEdit).GetMethod("MoveDown", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act: move middle item down (item1, Value = 2)
            cut.InvokeAsync(() => method!.Invoke(cut.Instance, [item1]));

            var newSeq = cut.Instance.Shop.DisplaySequence;

            // Assert: item2 moved to position 1, item1 moved to position 2.
            // Values are renumbered to reflect the new positions (1..3),
            // and Index is reset 1..3 in that order.
            using (Assert.EnterMultipleScope())
            {
                Assert.That(newSeq[1], Is.SameAs(item2));
                Assert.That(newSeq[2], Is.SameAs(item1));

                Assert.That(newSeq[0].Value, Is.EqualTo(1));
                Assert.That(newSeq[1].Value, Is.EqualTo(2));
                Assert.That(newSeq[2].Value, Is.EqualTo(3));

                Assert.That(newSeq[0].Index, Is.EqualTo(1));
                Assert.That(newSeq[1].Index, Is.EqualTo(2));
                Assert.That(newSeq[2].Index, Is.EqualTo(3));
            }
        }

        [Test]
        public void MoveToTop_MovesItemToStart()
        {
            // Arrange
            ArrangeCategories();
            var cut = RenderComponent("0");

            var item0 = new ShopDisplaySequenceEditModel { Value = 1 };
            var item1 = new ShopDisplaySequenceEditModel { Value = 2 };
            var item2 = new ShopDisplaySequenceEditModel { Value = 3 };
            cut.Instance.Shop.DisplaySequence = [item0, item1, item2];

            var method = typeof(ShopEdit).GetMethod("MoveToTop", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            cut.InvokeAsync(() => method!.Invoke(cut.Instance, [item2]));

            var newSeq = cut.Instance.Shop.DisplaySequence;

            Assert.That(newSeq[0], Is.SameAs(item2));
        }

        [Test]
        public void MoveToBottom_MovesItemToEnd()
        {
            // Arrange
            ArrangeCategories();
            var cut = RenderComponent("0");

            var item0 = new ShopDisplaySequenceEditModel { Value = 1 };
            var item1 = new ShopDisplaySequenceEditModel { Value = 2 };
            var item2 = new ShopDisplaySequenceEditModel { Value = 3 };
            cut.Instance.Shop.DisplaySequence = [item0, item1, item2];

            var method = typeof(ShopEdit).GetMethod("MoveToBottom", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            cut.InvokeAsync(() => method!.Invoke(cut.Instance, [item0]));

            var newSeq = cut.Instance.Shop.DisplaySequence;

            Assert.That(newSeq[2], Is.SameAs(item0));
        }

        [Test]
        public void OnReorderAsync_MovesDraggedItemBeforeTarget()
        {
            // Arrange
            ArrangeCategories();
            var cut = RenderComponent("0");

            var item0 = new ShopDisplaySequenceEditModel { Value = 1 };
            var item1 = new ShopDisplaySequenceEditModel { Value = 2 };
            var item2 = new ShopDisplaySequenceEditModel { Value = 3 };
            cut.Instance.Shop.DisplaySequence = [item0, item1, item2];

            var method = typeof(ShopEdit).GetMethod("OnReorderAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            // Act
            cut.InvokeAsync(() => method!.Invoke(cut.Instance, [(item0, item2)]));

            var newSeq = cut.Instance.Shop.DisplaySequence;

            Assert.That(newSeq[1], Is.SameAs(item0));
        }

        // ---------- ShareAsync ----------
        [Test]
        public async Task ShareAsync_ReturnsSilently_WhenShopIdIsEmpty()
        {
            // Arrange
            ArrangeCategories();
            var modalServiceMock = new Mock<IModalService>(MockBehavior.Strict);
            var cut = RenderComponent("0", modalServiceMock.Object);

            var method = typeof(ShopEdit).GetMethod("ShareAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method.Invoke(cut.Instance, [])!;
                await task;
            });

            // Assert
            modalServiceMock.Verify(m => m.Show<RecipeShareUserSelection>(It.IsAny<string>()), Times.Never);
        }

        [Test]
        public async Task ShareAsync_ReturnsSilently_WhenModalServiceNotAvailable()
        {
            // Arrange
            ArrangeCategories();
            var shopId = Guid.NewGuid();

            _shopServiceMock
                .Setup(s => s.GetEditAsync(shopId, CancellationToken.None))
                .ReturnsAsync(new ShopEditModel([]) { Id = shopId, Name = "Loaded" });

            var cut = RenderComponent(shopId.ToString());

            var method = typeof(ShopEdit).GetMethod("ShareAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method.Invoke(cut.Instance, [])!;
                await task;
            });

            // Assert
            _shopServiceMock.Verify(
                s => s.ShareAsync(It.IsAny<Guid>(), It.IsAny<string>(), CancellationToken.None),
                Times.Never);
        }

        [Test]
        public async Task ShareAsync_DoesNotCallService_WhenModalNotConfirmed()
        {
            // Arrange
            ArrangeCategories();
            var shopId = Guid.NewGuid();

            _shopServiceMock
                .Setup(s => s.GetEditAsync(shopId, CancellationToken.None))
                .ReturnsAsync(new ShopEditModel([]) { Id = shopId, Name = "Loaded" });

            var modalReferenceMock = new Mock<IModalReference>(MockBehavior.Strict);
            modalReferenceMock.Setup(m => m.Result).Returns(Task.FromResult(ModalResult.Cancel()));

            var modalServiceMock = new Mock<IModalService>(MockBehavior.Strict);
            modalServiceMock.Setup(m => m.Show<RecipeShareUserSelection>(It.IsAny<string>())).Returns(modalReferenceMock.Object);

            var cut = RenderComponent(shopId.ToString(), modalServiceMock.Object);

            var method = typeof(ShopEdit).GetMethod("ShareAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method.Invoke(cut.Instance, [])!;
                await task;
            });

            // Assert
            _shopServiceMock.Verify(
                s => s.ShareAsync(It.IsAny<Guid>(), It.IsAny<string>(), CancellationToken.None),
                Times.Never);
        }

        [Test]
        public async Task ShareAsync_CallsShareService_AndShowsSuccess_WhenConfirmed()
        {
            // Arrange
            ArrangeCategories();
            var shopId = Guid.NewGuid();
            const string targetUserId = "user2";

            _shopServiceMock
                .Setup(s => s.GetEditAsync(shopId, CancellationToken.None))
                .ReturnsAsync(new ShopEditModel([]) { Id = shopId, Name = "Loaded" });

            var modalReferenceMock = new Mock<IModalReference>(MockBehavior.Strict);
            modalReferenceMock.Setup(m => m.Result).Returns(Task.FromResult(ModalResult.Ok<object>(targetUserId)));

            var modalServiceMock = new Mock<IModalService>(MockBehavior.Strict);
            modalServiceMock.Setup(m => m.Show<RecipeShareUserSelection>(It.IsAny<string>())).Returns(modalReferenceMock.Object);

            _shopServiceMock
                .Setup(s => s.ShareAsync(shopId, targetUserId, CancellationToken.None))
                .ReturnsAsync(new CommandResponse { Succeeded = true });

            var cut = RenderComponent(shopId.ToString(), modalServiceMock.Object);

            var method = typeof(ShopEdit).GetMethod("ShareAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method.Invoke(cut.Instance, [])!;
                await task;
            });

            // Assert
            _shopServiceMock.Verify(s => s.ShareAsync(shopId, targetUserId, CancellationToken.None), Times.Once);
            _messageComponentMock.Verify(
                m => m.ShowInfoAsync("The shop has been shared successfully", It.IsAny<string>(), CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task ShareAsync_ShowsError_WhenResponseNull()
        {
            // Arrange
            ArrangeCategories();
            var shopId = Guid.NewGuid();
            const string targetUserId = "user2";

            _shopServiceMock
                .Setup(s => s.GetEditAsync(shopId, CancellationToken.None))
                .ReturnsAsync(new ShopEditModel([]) { Id = shopId, Name = "Loaded" });

            var modalReferenceMock = new Mock<IModalReference>(MockBehavior.Strict);
            modalReferenceMock.Setup(m => m.Result).Returns(Task.FromResult(ModalResult.Ok<object>(targetUserId)));

            var modalServiceMock = new Mock<IModalService>(MockBehavior.Strict);
            modalServiceMock.Setup(m => m.Show<RecipeShareUserSelection>(It.IsAny<string>())).Returns(modalReferenceMock.Object);

            _shopServiceMock
                .Setup(s => s.ShareAsync(shopId, targetUserId, CancellationToken.None))
                .ReturnsAsync((CommandResponse?)null);

            var cut = RenderComponent(shopId.ToString(), modalServiceMock.Object);

            var method = typeof(ShopEdit).GetMethod("ShareAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)method.Invoke(cut.Instance, [])!;
                await task;
            });

            // Assert
            _messageComponentMock.Verify(
                m => m.ShowErrorAsync("Share failed. Please try again.", It.IsAny<string>(), It.IsAny<Exception>(), CancellationToken.None),
                Times.Once);
        }

        [Test]
        public async Task ShareAsync_ShowsResponseMessage_WhenFailed()
        {
            // Arrange
            ArrangeCategories();
            var shopId = Guid.NewGuid();
            const string targetUserId = "user2";

            _shopServiceMock
                .Setup(s => s.GetEditAsync(shopId, CancellationToken.None))
                .ReturnsAsync(new ShopEditModel([]) { Id = shopId, Name = "Loaded" });

            var modalReferenceMock = new Mock<IModalReference>(MockBehavior.Strict);
            modalReferenceMock.Setup(m => m.Result).Returns(Task.FromResult(ModalResult.Ok<object>(targetUserId)));

            var modalServiceMock = new Mock<IModalService>(MockBehavior.Strict);
            modalServiceMock.Setup(m => m.Show<RecipeShareUserSelection>(It.IsAny<string>())).Returns(modalReferenceMock.Object);

            _shopServiceMock
                .Setup(s => s.ShareAsync(shopId, targetUserId, CancellationToken.None))
                .ReturnsAsync(CommandResponse.Failed("Name clash could not be resolved"));

            var cut = RenderComponent(shopId.ToString(), modalServiceMock.Object);

            var method = typeof(ShopEdit).GetMethod("ShareAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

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