using Common.Http;
using Common.Models;
using Common.Pagination;
using MealPlanner.Shared.Models;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using RecipeBook.Api.Controllers.Resources;
using RecipeBook.Api.Features.Recipe.Commands.Add;
using RecipeBook.Api.Features.Recipe.Commands.Delete;
using RecipeBook.Api.Features.Recipe.Commands.Share;
using RecipeBook.Api.Features.Recipe.Commands.ShareAll;
using RecipeBook.Api.Features.Recipe.Commands.Update;
using RecipeBook.Api.Features.Recipe.Queries.GetById;
using RecipeBook.Api.Features.Recipe.Queries.GetEdit;
using RecipeBook.Api.Features.Recipe.Queries.GetShoppingListProducts;
using RecipeBook.Api.Features.Recipe.Queries.Search;
using RecipeBook.Shared.Models;

namespace RecipeBook.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Policy = Common.Constants.MealPlanner.PolicyScope, Roles = "admin,member")]
    public class RecipeController(ISender mediator) : ControllerBase
    {
        private readonly ISender _mediator = mediator ?? throw new ArgumentNullException(nameof(mediator));

        [HttpGet]
        public async Task<ActionResult<RecipeModel>> GetByIdAsync(
            [FromQuery] Guid id,
            CancellationToken cancellationToken)
        {
            var query = new GetByIdQuery(id);
            var result = await _mediator.Send(query, cancellationToken);
            return Ok(result);
        }

        [HttpGet("edit")]
        public async Task<ActionResult<RecipeEditModel>> GetEditAsync(
            [FromQuery] Guid id,
            CancellationToken cancellationToken)
        {
            var query = new GetEditQuery(id);
            var result = await _mediator.Send(query, cancellationToken);
            return Ok(result);
        }

        [HttpGet("products")]
        public async Task<ActionResult<IList<ShoppingListProductEditModel>?>> GetShoppingListProductsAsync(
            [FromQuery] Guid recipeId,
            [FromQuery] Guid shopId,
            CancellationToken cancellationToken)
        {
            var authHeader = Request.Headers.Authorization.FirstOrDefault();
            var token = HttpClientExtensions.GetCleanToken(authHeader);

            var query = new GetShoppingListProductsQuery
            {
                RecipeId = recipeId,
                ShopId = shopId,
                AuthToken = token
            };

            var result = await _mediator.Send(query, cancellationToken);
            return Ok(result);
        }

        [HttpGet("search")]
        public async Task<ActionResult<PagedList<RecipeModel>>> SearchAsync(
            [FromQuery] string? filters,
            [FromQuery] string? sorting,
            [FromQuery] string? pageSize,
            [FromQuery] string? pageNumber,
            CancellationToken cancellationToken)
        {
            if (!int.TryParse(pageSize, out var size) || size <= 0 ||
                !int.TryParse(pageNumber, out var number) || number <= 0)
            {
                return BadRequest(ControllerMessages.InvalidPaginationParameters);
            }

            var filterItems = !string.IsNullOrWhiteSpace(filters)
                ? JsonConvert.DeserializeObject<IEnumerable<FilterItem>>(filters)
                : null;

            var sortingItems = !string.IsNullOrWhiteSpace(sorting)
                ? JsonConvert.DeserializeObject<IEnumerable<SortingModel>>(sorting)
                : null;

            var qp = new QueryParameters<RecipeModel>
            {
                Filters = filterItems,
                Sorting = sortingItems!,
                PageSize = size,
                PageNumber = number
            };

            var query = new SearchQuery
            {
                QueryParameters = qp
            };

            var result = await _mediator.Send(query, cancellationToken);
            return Ok(result);
        }

        [HttpPost]
        public async Task<ActionResult<CommandResponse?>> PostAsync(
            [FromBody] RecipeEditModel model,
            CancellationToken cancellationToken)
        {
            var command = new AddCommand { Model = model };
            var response = await _mediator.Send(command, cancellationToken);
            return Ok(response);
        }

        [HttpPut]
        public async Task<ActionResult<CommandResponse?>> PutAsync(
            [FromBody] RecipeEditModel model,
            CancellationToken cancellationToken)
        {
            var command = new UpdateCommand { Model = model };
            var response = await _mediator.Send(command, cancellationToken);
            return Ok(response);
        }

        [HttpPost("share")]
        public async Task<ActionResult<CommandResponse?>> ShareAsync(
            [FromBody] RecipeShareModel model,
            CancellationToken cancellationToken)
        {
            var command = new ShareCommand { RecipeId = model.RecipeId, TargetUserId = model.TargetUserId };
            var response = await _mediator.Send(command, cancellationToken);
            return Ok(response);
        }

        [HttpPost("shareall")]
        public async Task<ActionResult<JobStartedCommandResponse?>> ShareAllAsync(
            [FromBody] RecipeShareAllModel model,
            CancellationToken cancellationToken)
        {
            var command = new StartShareAllCommand { TargetUserId = model.TargetUserId, Filters = model.Filters };
            var response = await _mediator.Send(command, cancellationToken);
            return Ok(response);
        }

        [HttpDelete]
        public async Task<ActionResult<CommandResponse?>> DeleteAsync(
            [FromQuery] Guid id,
            CancellationToken cancellationToken)
        {
            var authHeader = Request.Headers.Authorization.FirstOrDefault();
            var token = HttpClientExtensions.GetCleanToken(authHeader);

            var command = new DeleteCommand
            {
                Id = id,
                AuthToken = token
            };

            var response = await _mediator.Send(command, cancellationToken);
            return Ok(response);
        }
    }
}