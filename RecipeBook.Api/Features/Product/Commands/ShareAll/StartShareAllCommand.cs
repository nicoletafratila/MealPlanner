using Common.Pagination;
using MediatR;
using Common.Models;

namespace RecipeBook.Api.Features.Product.Commands.ShareAll
{
    /// <summary>
    /// Command to queue a background job that shares all of the current user's products by cloning them into new
    /// records owned by another user.
    /// </summary>
    public class StartShareAllCommand : IRequest<JobStartedCommandResponse?>
    {
        /// <summary>
        /// Id of the user who will own the shared products.
        /// </summary>
        public string TargetUserId { get; set; } = string.Empty;

        /// <summary>
        /// When provided, only products matching these filters (the same ones applied to the products grid) are shared.
        /// </summary>
        public IEnumerable<FilterItem>? Filters { get; set; }
    }
}
