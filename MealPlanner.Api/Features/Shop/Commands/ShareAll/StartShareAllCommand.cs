using Common.Pagination;
using MediatR;
using Common.Models;

namespace MealPlanner.Api.Features.Shop.Commands.ShareAll
{
    /// <summary>
    /// Command to queue a background job that shares all of the current user's shops by cloning them, and their
    /// display sequences, into new records owned by another user.
    /// </summary>
    public class StartShareAllCommand : IRequest<JobStartedCommandResponse?>
    {
        /// <summary>
        /// Id of the user who will own the shared shops.
        /// </summary>
        public string TargetUserId { get; set; } = string.Empty;

        /// <summary>
        /// When provided, only shops matching these filters (the same ones applied to the shops grid) are shared.
        /// </summary>
        public IEnumerable<FilterItem>? Filters { get; set; }

        /// <summary>
        /// Bearer token of the current user, used once (synchronously, within this request) to resolve product
        /// categories via RecipeBook.Api before the share-all job is queued. Never persisted or replayed later.
        /// </summary>
        public string? AuthToken { get; set; }
    }
}
