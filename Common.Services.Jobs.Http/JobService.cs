using Common.Constants.Routes;
using Common.Http;
using Common.Models;
using Common.Pagination;
using Microsoft.Extensions.Logging;

namespace Common.Services.Jobs.Http
{
    public class JobService(HttpClient httpClient, ITokenProvider tokenProvider, ILogger<JobService> logger)
        : ServiceBase(httpClient, tokenProvider), IJobService
    {
        private const string StatusFormat = "{0}/status";
        private readonly string _controller = JobRoutes.Url;

        public async Task<JobStatusModel?> GetStatusAsync(Guid jobId, CancellationToken cancellationToken = default)
        {
            var url = string.Format($"{_controller}/{StatusFormat}", jobId);
            try
            {
                return await GetAsync<JobStatusModel>(url, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Job GetStatusAsync failed. JobId {JobId}", jobId); return null;
            }
        }

        public async Task<PagedList<JobModel>?> SearchAsync(
            QueryParameters<JobModel>? queryParameters = null,
            CancellationToken cancellationToken = default)
        {
            try
            {
                return await SearchAsync(_controller, queryParameters, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Job SearchAsync failed."); return null;
            }
        }
    }
}
