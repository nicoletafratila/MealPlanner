using Common.Constants.Jobs;
using Common.Data.Entities;
using Common.Data.Repository;
using Common.Pagination;
using Common.Services.Jobs;
using MealPlanner.Api.Features.Shop.Resources;
using MealPlanner.Api.Repositories;
using Newtonsoft.Json;

namespace MealPlanner.Api.Services
{
    /// <summary>
    /// Executes a queued share-all-shops job: clones the owner's shops, and their display sequences, into new
    /// records owned by the job's target user. The product-category map was already resolved synchronously by
    /// <see cref="Features.Shop.Commands.ShareAll.StartShareAllCommandHandler"/> and is carried on
    /// <see cref="Job.PayloadJson"/>, so this processor never needs to call RecipeBook.Api itself.
    /// </summary>
    public class ShopJobProcessor(
        IJobRepository jobRepository,
        IShopRepository shopRepository,
        IJobProgressNotifier notifier,
        ILogger<ShopJobProcessor> logger) : IJobProcessor
    {
        private const int MaxNameAttempts = 50;

        private readonly IJobRepository _jobRepository = jobRepository ?? throw new ArgumentNullException(nameof(jobRepository));
        private readonly IShopRepository _shopRepository = shopRepository ?? throw new ArgumentNullException(nameof(shopRepository));
        private readonly IJobProgressNotifier _notifier = notifier ?? throw new ArgumentNullException(nameof(notifier));
        private readonly ILogger<ShopJobProcessor> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        public JobType SupportedType => JobType.Shop;

        public async Task ProcessAsync(Guid jobId, CancellationToken cancellationToken)
        {
            var job = await _jobRepository.GetByIdAsync(jobId, cancellationToken);
            if (job is null)
                return;

            try
            {
                job.Status = JobStatus.Running;
                await _jobRepository.UpdateAsync(job, cancellationToken);
                await _notifier.NotifyAsync(job, cancellationToken);

                var filters = string.IsNullOrWhiteSpace(job.FiltersJson)
                    ? null
                    : JsonConvert.DeserializeObject<IEnumerable<FilterItem>>(job.FiltersJson);

                var sourceShops = await _shopRepository.GetAllByUserIncludeDisplaySequenceAsync(job.OwnerUserId!, filters, cancellationToken);

                job.TotalCount = sourceShops.Count;
                await _jobRepository.UpdateAsync(job, cancellationToken);
                await _notifier.NotifyAsync(job, cancellationToken);

                if (sourceShops.Count > 0)
                {
                    var categoryMap = string.IsNullOrWhiteSpace(job.PayloadJson)
                        ? []
                        : JsonConvert.DeserializeObject<Dictionary<Guid, Guid>>(job.PayloadJson)!;

                    var sharedShops = await BuildSharedShopsAsync(job, sourceShops, categoryMap, cancellationToken);

                    await _shopRepository.AddRangeAsync(sharedShops, cancellationToken);
                }

                job.Status = JobStatus.Completed;
                job.CompletedAt = DateTime.UtcNow;
                await _jobRepository.UpdateAsync(job, cancellationToken);
                await _notifier.NotifyAsync(job, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred when processing share job {JobId}.", jobId);

                job.Status = JobStatus.Failed;
                job.ErrorMessage = ShopMessages.SaveError;
                job.CompletedAt = DateTime.UtcNow;
                await _jobRepository.UpdateAsync(job, cancellationToken);
                await _notifier.NotifyAsync(job, cancellationToken);
            }
        }

        private async Task<List<Data.Entities.Shop>> BuildSharedShopsAsync(
            Job job,
            IReadOnlyList<Data.Entities.Shop> sourceShops,
            Dictionary<Guid, Guid> categoryMap,
            CancellationToken cancellationToken)
        {
            var usedNames = new HashSet<string>(
                (await _shopRepository.GetAllByUserAsync(job.TargetUserId!, cancellationToken))
                    .Where(s => s.Name is not null)
                    .Select(s => s.Name!),
                StringComparer.OrdinalIgnoreCase);

            var sharedShops = new List<Data.Entities.Shop>();

            foreach (var source in sourceShops)
            {
                var uniqueName = ResolveUniqueShopName(source.Name, usedNames);

                sharedShops.Add(new Data.Entities.Shop
                {
                    Name = uniqueName,
                    UserId = job.TargetUserId,
                    DisplaySequence = (source.DisplaySequence ?? [])
                        .Select(ds => new Data.Entities.ShopDisplaySequence
                        {
                            Value = ds.Value,
                            ProductCategoryId = categoryMap[ds.ProductCategoryId]
                        })
                        .ToList()
                });

                job.ProcessedCount++;
                await _jobRepository.UpdateAsync(job, cancellationToken);
                await _notifier.NotifyAsync(job, cancellationToken);
            }

            return sharedShops;
        }

        private static string? ResolveUniqueShopName(string? name, HashSet<string> usedNames)
        {
            if (string.IsNullOrWhiteSpace(name))
                return name;

            var candidate = name;
            for (var attempt = 1; attempt <= MaxNameAttempts; attempt++)
            {
                if (usedNames.Add(candidate))
                    return candidate;

                candidate = attempt == 1 ? $"{name} (Copy)" : $"{name} (Copy {attempt})";
            }

            usedNames.Add(candidate);
            return candidate;
        }
    }
}
