using Common.Data.Repository;
using Common.Services.Jobs.Hubs.Resources;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Common.Services.Jobs.Hubs
{
    [Authorize(Policy = Constants.MealPlanner.PolicyScope)]
    public class JobProgressHub(
        IJobRepository jobRepository,
        ICurrentUserService currentUserService) : Hub
    {
        public async Task JoinJobAsync(Guid jobId)
        {
            var job = await jobRepository.GetByIdAsync(jobId, Context.ConnectionAborted);
            if (job is null || job.OwnerUserId != currentUserService.UserId)
                throw new HubException(JobProgressHubMessages.JobNotFoundOrNotOwned);

            await Groups.AddToGroupAsync(Context.ConnectionId, jobId.ToString());
        }
    }
}
