using Common.Models;

namespace Common.Services.Jobs.Http
{
    /// <summary>
    /// Connects to an API's job-progress hub for a single share-all job and raises
    /// <see cref="ProgressReceived"/> as updates arrive.
    /// </summary>
    public interface IJobProgressClient : IAsyncDisposable
    {
        event Action<JobStatusModel>? ProgressReceived;

        /// <summary>
        /// Connects to the job-progress hub of the API identified by <paramref name="apiConfigName"/> (the
        /// configuration section name whose "BaseUrl" entry points at that API, e.g. "RecipeBookApi" or
        /// "MealPlannerApi" - each job type is dispatched and hosts its hub on the API that owns it).
        /// </summary>
        Task ConnectAsync(Guid jobId, string apiConfigName, CancellationToken cancellationToken = default);
    }
}
