using Common.Constants.Jobs;

namespace Common.Data.Entities
{
    public class Job : Entity<Guid>
    {
        public string? OwnerUserId { get; set; }

        public string? TargetUserId { get; set; }

        public string? FiltersJson { get; set; }

        /// <summary>
        /// Opaque, processor-defined context resolved up front (while the originating request's auth is still
        /// live) and replayed by the background processor, so it never needs to make its own authenticated calls.
        /// For example, Shop's share-all pre-resolves the product-category map here.
        /// </summary>
        public string? PayloadJson { get; set; }

        public JobType Type { get; set; }

        public JobStatus Status { get; set; }

        public int TotalCount { get; set; }

        public int ProcessedCount { get; set; }

        public string? ErrorMessage { get; set; }

        public DateTime CreatedAt { get; set; }

        public DateTime? CompletedAt { get; set; }

        public override string ToString() =>
            $"Job (Id: {Id}, OwnerUserId: {OwnerUserId}, Status: {Status})";
    }
}
