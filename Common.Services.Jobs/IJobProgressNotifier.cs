using Common.Data.Entities;

namespace Common.Services.Jobs
{
    /// <summary>
    /// Pushes share-all job progress to any connected clients listening for a given job.
    /// </summary>
    public interface IJobProgressNotifier
    {
        Task NotifyAsync(Job job, CancellationToken cancellationToken);
    }
}
