using Common.Data.Entities;
using Common.Models;
using Common.Services.Jobs.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace Common.Services.Jobs
{
    public class JobProgressNotifier(IHubContext<JobProgressHub> hubContext) : IJobProgressNotifier
    {
        private const string ProgressMessage = "ShareProgress";

        private readonly IHubContext<JobProgressHub> _hubContext = hubContext ?? throw new ArgumentNullException(nameof(hubContext));

        public async Task NotifyAsync(Job job, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(job);

            var status = new JobStatusModel
            {
                JobId = job.Id,
                Type = job.Type,
                Status = job.Status,
                ProcessedCount = job.ProcessedCount,
                TotalCount = job.TotalCount,
                PercentComplete = job.TotalCount <= 0 ? 0 : (int)(job.ProcessedCount * 100.0 / job.TotalCount),
                ErrorMessage = job.ErrorMessage
            };

            await _hubContext.Clients.Group(job.Id.ToString()).SendAsync(ProgressMessage, status, cancellationToken);
        }
    }
}
