using Common.Models;
using Common.Pagination;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Moq;
using RecipeBook.Api.Controllers;
using RecipeBook.Api.Features.Product.Commands.Add;
using RecipeBook.Api.Features.Product.Commands.Delete;
using RecipeBook.Api.Features.Product.Commands.Share;
using RecipeBook.Api.Features.Product.Commands.ShareAll;
using RecipeBook.Api.Features.Product.Commands.Update;
using RecipeBook.Api.Features.Product.Queries.GetEdit;
using RecipeBook.Api.Features.Product.Queries.Search;
using RecipeBook.Shared.Models;

namespace RecipeBook.Api.Tests.Controllers
{
    [TestFixture]
    public class ProductControllerTests
    {
        private Mock<ISender> _senderMock = null!;
        private ProductController _controller = null!;

        [SetUp]
        public void SetUp()
        {
            _senderMock = new Mock<ISender>(MockBehavior.Strict);
            _controller = new ProductController(_senderMock.Object);
        }

        [Test]
        public async Task GetEditAsync_SendsGetEditQuery()
        {
            var id = Guid.NewGuid();
            var model = new ProductEditModel { Id = id, Name = "P1" };

            _senderMock
                .Setup(m => m.Send(It.Is<GetEditQuery>(q => q.Id == id), It.IsAny<CancellationToken>()))
                .ReturnsAsync(model);

            var result = await _controller.GetEditAsync(id, CancellationToken.None);

            var ok = result.Result as OkObjectResult;
            Assert.That(ok, Is.Not.Null);
            Assert.That(ok!.Value, Is.SameAs(model));

            _senderMock.Verify(m => m.Send(It.IsAny<GetEditQuery>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task SearchAsync_InvalidPageParams_ReturnsBadRequest()
        {
            var result = await _controller.SearchAsync(null, null, "abc", "1", CancellationToken.None);
            Assert.That(result.Result, Is.InstanceOf<BadRequestObjectResult>());
            _senderMock.Verify(m => m.Send(It.IsAny<SearchQuery>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Test]
        public async Task SearchAsync_ValidParams_SendsSearchQuery()
        {
            var paged = new PagedList<ProductModel>([], new Metadata());
            SearchQuery? captured = null;

            _senderMock
                .Setup(m => m.Send(It.IsAny<SearchQuery>(), It.IsAny<CancellationToken>()))
                .Callback<IRequest<PagedList<ProductModel>>, CancellationToken>((q, _) => captured = (SearchQuery)q)
                .ReturnsAsync(paged);

            var result = await _controller.SearchAsync(null, null, "10", "2", CancellationToken.None);

            var ok = result.Result as OkObjectResult;
            Assert.That(ok, Is.Not.Null);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(ok!.Value, Is.SameAs(paged));
                Assert.That(captured, Is.Not.Null);
                Assert.That(captured!.QueryParameters!.PageSize, Is.EqualTo(10));
                Assert.That(captured!.QueryParameters!.PageNumber, Is.EqualTo(2));
            }

            _senderMock.Verify(m => m.Send(It.IsAny<SearchQuery>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task PostAsync_SendsAddCommand()
        {
            var model = new ProductEditModel { Id = Guid.Empty, Name = "NewP" };
            var response = CommandResponse.Success();

            _senderMock
                .Setup(m => m.Send(It.Is<AddCommand>(c => c.Model == model), It.IsAny<CancellationToken>()))
                .ReturnsAsync(response);

            var result = await _controller.PostAsync(model, CancellationToken.None);

            var ok = result.Result as OkObjectResult;
            Assert.That(ok, Is.Not.Null);
            Assert.That(ok!.Value, Is.SameAs(response));

            _senderMock.Verify(m => m.Send(It.IsAny<AddCommand>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task PutAsync_SendsUpdateCommand()
        {
            var model = new ProductEditModel { Id = Guid.NewGuid(), Name = "Updated" };
            var response = CommandResponse.Success();

            _senderMock
                .Setup(m => m.Send(It.Is<UpdateCommand>(c => c.Model == model), It.IsAny<CancellationToken>()))
                .ReturnsAsync(response);

            var result = await _controller.PutAsync(model, CancellationToken.None);

            var ok = result.Result as OkObjectResult;
            Assert.That(ok, Is.Not.Null);
            Assert.That(ok!.Value, Is.SameAs(response));

            _senderMock.Verify(m => m.Send(It.IsAny<UpdateCommand>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task ShareAsync_SendsShareCommand()
        {
            var productId = Guid.NewGuid();
            var model = new ProductShareModel { ProductId = productId, TargetUserId = "user2" };
            var response = CommandResponse.Success();

            _senderMock
                .Setup(m => m.Send(
                    It.Is<ShareCommand>(c => c.ProductId == productId && c.TargetUserId == "user2"),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(response);

            var result = await _controller.ShareAsync(model, CancellationToken.None);

            var ok = result.Result as OkObjectResult;
            Assert.That(ok, Is.Not.Null);
            Assert.That(ok!.Value, Is.SameAs(response));

            _senderMock.Verify(m => m.Send(It.IsAny<ShareCommand>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task ShareAllAsync_SendsStartShareAllCommand()
        {
            var model = new ProductShareAllModel { TargetUserId = "user2" };
            var response = new JobStartedCommandResponse { Succeeded = true, JobId = Guid.NewGuid() };

            _senderMock
                .Setup(m => m.Send(It.Is<StartShareAllCommand>(c => c.TargetUserId == "user2"), It.IsAny<CancellationToken>()))
                .ReturnsAsync(response);

            var result = await _controller.ShareAllAsync(model, CancellationToken.None);

            var ok = result.Result as OkObjectResult;
            Assert.That(ok, Is.Not.Null);
            Assert.That(ok!.Value, Is.SameAs(response));

            _senderMock.Verify(
                m => m.Send(It.Is<StartShareAllCommand>(c => c.TargetUserId == "user2"), It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Test]
        public async Task ShareAllAsync_WithFilters_PassesThemToTheCommand()
        {
            var filters = new List<FilterItem> { new("Name", "Soup", FilterOperator.Contains) };
            var model = new ProductShareAllModel { TargetUserId = "user2", Filters = filters };
            var response = new JobStartedCommandResponse { Succeeded = true, JobId = Guid.NewGuid() };

            _senderMock
                .Setup(m => m.Send(It.Is<StartShareAllCommand>(c => c.TargetUserId == "user2" && c.Filters == filters), It.IsAny<CancellationToken>()))
                .ReturnsAsync(response);

            var result = await _controller.ShareAllAsync(model, CancellationToken.None);

            var ok = result.Result as OkObjectResult;
            Assert.That(ok, Is.Not.Null);

            _senderMock.Verify(
                m => m.Send(It.Is<StartShareAllCommand>(c => c.Filters == filters), It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Test]
        public async Task DeleteAsync_SendsDeleteCommand()
        {
            var id = Guid.NewGuid();
            var response = CommandResponse.Success();

            _senderMock
                .Setup(m => m.Send(It.Is<DeleteCommand>(c => c.Id == id), It.IsAny<CancellationToken>()))
                .ReturnsAsync(response);

            var result = await _controller.DeleteAsync(id, CancellationToken.None);

            var ok = result.Result as OkObjectResult;
            Assert.That(ok, Is.Not.Null);
            Assert.That(ok!.Value, Is.SameAs(response));

            _senderMock.Verify(m => m.Send(It.IsAny<DeleteCommand>(), It.IsAny<CancellationToken>()), Times.Once);
        }
    }
}
