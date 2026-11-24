using Common.Models;
using Common.Pagination;
using RecipeBook.Shared.Models;

namespace RecipeBook.Services.Http
{
    public interface IProductService
    {
        Task<ProductEditModel?> GetEditAsync(Guid id, CancellationToken cancellationToken = default);
        Task<PagedList<ProductModel>?> SearchAsync(
            QueryParameters<ProductModel>? queryParameters = null,
            CancellationToken cancellationToken = default);
        Task<CommandResponse?> AddAsync(ProductEditModel model, CancellationToken cancellationToken = default);
        Task<CommandResponse?> UpdateAsync(ProductEditModel model, CancellationToken cancellationToken = default);
        Task<CommandResponse?> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
        Task<CommandResponse?> ShareAsync(Guid productId, string targetUserId, CancellationToken cancellationToken = default);
        Task<JobStartedCommandResponse?> ShareAllAsync(string targetUserId, IEnumerable<FilterItem>? filters = null, CancellationToken cancellationToken = default);
    }
}
