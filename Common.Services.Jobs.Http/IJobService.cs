using Common.Models;
using Common.Pagination;

namespace Common.Services.Jobs.Http
{
    public interface IJobService
    {
        Task<JobStatusModel?> GetStatusAsync(Guid jobId, CancellationToken cancellationToken = default);
        Task<PagedList<JobModel>?> SearchAsync(
            QueryParameters<JobModel>? queryParameters = null,
            CancellationToken cancellationToken = default);
    }
}
