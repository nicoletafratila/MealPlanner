using Common.Constants.Jobs;
using Common.Data.Entities;
using Common.Data.Repository;
using Common.Pagination;
using Common.Services.Jobs;
using Newtonsoft.Json;
using RecipeBook.Api.Features.Product.Resources;
using RecipeBook.Api.Repositories;
using RecipeBook.Data.Entities;

namespace RecipeBook.Api.Services
{
    public class ProductJobProcessor(
        IJobRepository jobRepository,
        IProductRepository productRepository,
        IProductCategoryShareResolver productCategoryResolver,
        IJobProgressNotifier notifier,
        ILogger<ProductJobProcessor> logger) : IJobProcessor
    {
        private const int MaxNameAttempts = 50;

        private readonly IJobRepository _jobRepository = jobRepository ?? throw new ArgumentNullException(nameof(jobRepository));
        private readonly IProductRepository _productRepository = productRepository ?? throw new ArgumentNullException(nameof(productRepository));
        private readonly IProductCategoryShareResolver _productCategoryResolver = productCategoryResolver ?? throw new ArgumentNullException(nameof(productCategoryResolver));
        private readonly IJobProgressNotifier _notifier = notifier ?? throw new ArgumentNullException(nameof(notifier));
        private readonly ILogger<ProductJobProcessor> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        public JobType SupportedType => JobType.Product;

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

                var sourceProducts = await _productRepository.GetAllByUserAsync(job.OwnerUserId!, filters, cancellationToken);

                job.TotalCount = sourceProducts.Count;
                await _jobRepository.UpdateAsync(job, cancellationToken);
                await _notifier.NotifyAsync(job, cancellationToken);

                if (sourceProducts.Count > 0)
                {
                    var categoryMap = await _productCategoryResolver.ResolveAsync(
                        sourceProducts.Select(p => p.ProductCategory),
                        job.TargetUserId!,
                        cancellationToken);

                    var sharedProducts = await BuildSharedProductsAsync(job, sourceProducts, categoryMap, cancellationToken);

                    await _productRepository.AddRangeAsync(sharedProducts, cancellationToken);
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
                job.ErrorMessage = ProductMessages.SaveFailed;
                job.CompletedAt = DateTime.UtcNow;
                await _jobRepository.UpdateAsync(job, cancellationToken);
                await _notifier.NotifyAsync(job, cancellationToken);
            }
        }

        private async Task<List<Product>> BuildSharedProductsAsync(
            Job job,
            IReadOnlyList<Product> sourceProducts,
            Dictionary<Guid, Guid> categoryMap,
            CancellationToken cancellationToken)
        {
            var existingTargetProducts = await _productRepository.GetAllByUserAsync(job.TargetUserId!, cancellationToken);
            var usedNamesByCategory = existingTargetProducts
                .Where(p => p.Name is not null)
                .GroupBy(p => p.ProductCategoryId)
                .ToDictionary(
                    g => g.Key,
                    g => new HashSet<string>(g.Select(p => p.Name!), StringComparer.OrdinalIgnoreCase));

            var sharedProducts = new List<Product>();

            foreach (var source in sourceProducts)
            {
                var targetCategoryId = categoryMap[source.ProductCategoryId];
                if (!usedNamesByCategory.TryGetValue(targetCategoryId, out var usedNames))
                {
                    usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    usedNamesByCategory[targetCategoryId] = usedNames;
                }

                var uniqueName = ResolveUniqueProductName(source.Name, usedNames);

                sharedProducts.Add(new Product
                {
                    Name = uniqueName,
                    ImageContent = source.ImageContent,
                    ImageThumbnail = source.ImageThumbnail,
                    BaseUnitId = source.BaseUnitId,
                    ProductCategoryId = targetCategoryId,
                    UserId = job.TargetUserId
                });

                job.ProcessedCount++;
                await _jobRepository.UpdateAsync(job, cancellationToken);
                await _notifier.NotifyAsync(job, cancellationToken);
            }

            return sharedProducts;
        }

        private static string? ResolveUniqueProductName(string? name, HashSet<string> usedNames)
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
