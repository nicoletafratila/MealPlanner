using Common.Models;
using Common.Pagination;
using MealPlanner.Api.Controllers;
using MealPlanner.Api.Features.MealPlan.Commands.Add;
using MealPlanner.Api.Features.MealPlan.Commands.Delete;
using MealPlanner.Api.Features.MealPlan.Commands.Update;
using MealPlanner.Api.Features.MealPlan.Queries.GetEdit;
using MealPlanner.Api.Features.MealPlan.Queries.GetPdf;
using MealPlanner.Api.Features.MealPlan.Queries.GetShoppingListProducts;
using MealPlanner.Api.Features.MealPlan.Queries.Search;
using MealPlanner.Api.Features.MealPlan.Queries.SearchByRecipeId;
using MealPlanner.Shared.Models;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace MealPlanner.Api.Tests.Controllers
{
    [TestFixture]
    public class MealPlanControllerTests
    {
        private Mock<ISender> _senderMock = null!;
        private MealPlanController _controller = null!;

        [SetUp]
        public void SetUp()
        {
            _senderMock = new Mock<ISender>(MockBehavior.Strict);
            _controller = new MealPlanController(_senderMock.Object);
        }

        [TearDown]
        public void TearDown()
        {
            _senderMock.Reset();
        }

        [Test]
        public async Task GetEditAsync_SendsGetEditMealPlanQuery()
        {
            // Arrange
            var id = Guid.NewGuid();
            var editModel = new MealPlanEditModel { Id = id, Name = "Plan1" };

            _senderMock
                .Setup(m => m.Send(It.Is<GetEditQuery>(q => q.Id == id), It.IsAny<CancellationToken>()))
                .ReturnsAsync(editModel);

            // Act
            var result = await _controller.GetEditAsync(id, CancellationToken.None);

            // Assert
            var ok = result.Result as OkObjectResult;
            Assert.That(ok, Is.Not.Null);
            Assert.That(ok!.Value, Is.SameAs(editModel));

            _senderMock.Verify(m => m.Send(It.IsAny<GetEditQuery>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task GetPdfAsync_SendsGetPdfQuery()
        {
            // Arrange
            var model = new MealPlanEditModel { Id = Guid.NewGuid(), Name = "Week 1" };
            var pdfBytes = new byte[] { 1, 2, 3 };

            _senderMock
                .Setup(m => m.Send(It.Is<GetPdfQuery>(q => q.Model == model), It.IsAny<CancellationToken>()))
                .ReturnsAsync(pdfBytes);

            // Act
            var result = await _controller.GetPdfAsync(model, CancellationToken.None);

            // Assert
            var ok = result.Result as OkObjectResult;
            Assert.That(ok, Is.Not.Null);
            Assert.That(ok!.Value, Is.SameAs(pdfBytes));

            _senderMock.Verify(m => m.Send(It.IsAny<GetPdfQuery>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task GetShoppingListProductsAsync_SendsGetShoppingListProductsQuery()
        {
            // Arrange
            var products = new List<ShoppingListProductEditModel>
            {
                new() { ShoppingListId = Guid.NewGuid(), Product = new RecipeBook.Shared.Models.ProductModel(){ Id = Guid.NewGuid() } },
                new() { ShoppingListId = Guid.NewGuid(), Product = new RecipeBook.Shared.Models.ProductModel(){ Id = Guid.NewGuid() } }
            };

            GetShoppingListProductsQuery? captured = null;

            _senderMock
                .Setup(m => m.Send(It.IsAny<GetShoppingListProductsQuery>(), It.IsAny<CancellationToken>()))
                .Callback<IRequest<IList<ShoppingListProductEditModel>?>, CancellationToken>((q, _) =>
                {
                    captured = (GetShoppingListProductsQuery)q;
                })
                .ReturnsAsync(products);

            var mealPlanId = Guid.NewGuid();
            var shopId = Guid.NewGuid();

            // Act
            var result = await _controller.GetShoppingListProductsAsync(mealPlanId, shopId, CancellationToken.None);

            // Assert
            var ok = result.Result as OkObjectResult;
            Assert.That(ok, Is.Not.Null);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(ok!.Value, Is.SameAs(products));

                Assert.That(captured, Is.Not.Null);
            }
            using (Assert.EnterMultipleScope())
            {
                Assert.That(captured!.MealPlanId, Is.EqualTo(mealPlanId));
                Assert.That(captured!.ShopId, Is.EqualTo(shopId));
            }

            _senderMock.Verify(m => m.Send(It.IsAny<GetShoppingListProductsQuery>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task SearchAsync_InvalidPageParams_ReturnsBadRequest()
        {
            // Act
            var result = await _controller.SearchAsync(null, null, "abc", "1", CancellationToken.None);

            // Assert
            Assert.That(result.Result, Is.InstanceOf<BadRequestObjectResult>());
            _senderMock.Verify(m => m.Send(It.IsAny<SearchQuery>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Test]
        public async Task SearchAsync_ValidParams_SendsSearchQuery()
        {
            // Arrange
            var paged = new PagedList<MealPlanModel>([], new Metadata());
            SearchQuery? captured = null;

            _senderMock
                .Setup(m => m.Send(It.IsAny<SearchQuery>(), It.IsAny<CancellationToken>()))
                .Callback<IRequest<PagedList<MealPlanModel>>, CancellationToken>((q, _) =>
                {
                    captured = (SearchQuery)q;
                })
                .ReturnsAsync(paged);

            // Act
            var result = await _controller.SearchAsync(null, null, "10", "2", CancellationToken.None);

            // Assert
            var ok = result.Result as OkObjectResult;
            Assert.That(ok, Is.Not.Null);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(ok!.Value, Is.SameAs(paged));

                Assert.That(captured, Is.Not.Null);
            }
            using (Assert.EnterMultipleScope())
            {
                Assert.That(captured!.QueryParameters, Is.Not.Null);
                Assert.That(captured!.QueryParameters!.PageSize, Is.EqualTo(10));
                Assert.That(captured!.QueryParameters!.PageNumber, Is.EqualTo(2));
            }

            _senderMock.Verify(m => m.Send(It.IsAny<SearchQuery>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task SearchByRecipeIdAsync_SendsSearchByRecipeIdQuery()
        {
            // Arrange
            var models = new List<MealPlanModel>
            {
                new() { Id = Guid.NewGuid(), Name = "Plan1" },
                new() { Id = Guid.NewGuid(), Name = "Plan2" }
            };

            SearchByRecipeIdQuery? captured = null;

            _senderMock
                .Setup(m => m.Send(It.IsAny<SearchByRecipeIdQuery>(), It.IsAny<CancellationToken>()))
                .Callback<IRequest<IList<MealPlanModel>>, CancellationToken>((q, _) =>
                {
                    captured = (SearchByRecipeIdQuery)q;
                })
                .ReturnsAsync(models);

            // Act
            var recipeId = Guid.NewGuid();
            var result = await _controller.SearchByRecipeIdAsync(recipeId, CancellationToken.None);

            // Assert
            var ok = result.Result as OkObjectResult;
            Assert.That(ok, Is.Not.Null);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(ok!.Value, Is.SameAs(models));

                Assert.That(captured, Is.Not.Null);
            }
            Assert.That(captured!.RecipeId, Is.EqualTo(recipeId));

            _senderMock.Verify(m => m.Send(It.IsAny<SearchByRecipeIdQuery>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task PostAsync_SendsAddCommand()
        {
            // Arrange
            var model = new MealPlanEditModel { Id = Guid.Empty, Name = "NewPlan" };
            var response = CommandResponse.Success();

            _senderMock
                .Setup(m => m.Send(It.Is<AddCommand>(c => c.Model == model), It.IsAny<CancellationToken>()))
                .ReturnsAsync(response);

            // Act
            var result = await _controller.PostAsync(model, CancellationToken.None);

            // Assert
            var ok = result.Result as OkObjectResult;
            Assert.That(ok, Is.Not.Null);
            Assert.That(ok!.Value, Is.SameAs(response));

            _senderMock.Verify(m => m.Send(It.IsAny<AddCommand>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task PutAsync_SendsUpdateCommand()
        {
            // Arrange
            var model = new MealPlanEditModel { Id = Guid.NewGuid(), Name = "UpdatedPlan" };
            var response = CommandResponse.Success();

            _senderMock
                .Setup(m => m.Send(It.Is<UpdateCommand>(c => c.Model == model), It.IsAny<CancellationToken>()))
                .ReturnsAsync(response);

            // Act
            var result = await _controller.PutAsync(model, CancellationToken.None);

            // Assert
            var ok = result.Result as OkObjectResult;
            Assert.That(ok, Is.Not.Null);
            Assert.That(ok!.Value, Is.SameAs(response));

            _senderMock.Verify(m => m.Send(It.IsAny<UpdateCommand>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task DeleteAsync_SendsDeleteCommand()
        {
            // Arrange
            var response = CommandResponse.Success();

            var id = Guid.NewGuid();
            _senderMock
                .Setup(m => m.Send(It.Is<DeleteCommand>(c => c.Id == id), It.IsAny<CancellationToken>()))
                .ReturnsAsync(response);

            // Act
            var result = await _controller.DeleteAsync(id, CancellationToken.None);

            // Assert
            var ok = result.Result as OkObjectResult;
            Assert.That(ok, Is.Not.Null);
            Assert.That(ok!.Value, Is.SameAs(response));

            _senderMock.Verify(m => m.Send(It.IsAny<DeleteCommand>(), It.IsAny<CancellationToken>()), Times.Once);
        }
    }
}