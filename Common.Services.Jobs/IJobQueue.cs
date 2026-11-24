namespace Common.Services.Jobs
{
    /// <summary>
    /// In-process queue of job ids awaiting background processing by <see cref="JobDispatcherService"/>.
    /// </summary>
    public interface IJobQueue
    {
        void Enqueue(Guid jobId);

        IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken cancellationToken);
    }
}
