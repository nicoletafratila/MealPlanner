using Common.Constants.Jobs;

namespace Common.Services.Jobs
{
    /// <summary>
    /// Executes a queued share-all job for a specific <see cref="JobType"/>: clones the owner's entities into new
    /// records owned by the job's target user, reporting progress as it goes.
    /// </summary>
    public interface IJobProcessor
    {
        /// <summary>
        /// The job type this processor handles.
        /// </summary>
        JobType SupportedType { get; }

        Task ProcessAsync(Guid jobId, CancellationToken cancellationToken);
    }
}
