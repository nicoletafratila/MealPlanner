using Common.Pagination;

namespace RecipeBook.Shared.Models
{
    /// <summary>
    /// Request body to share all of the current user's products by cloning them into new products owned by another user.
    /// </summary>
    public class ProductShareAllModel
    {
        public string TargetUserId { get; set; } = string.Empty;

        /// <summary>
        /// When provided, only products matching these filters (the same ones applied to the products grid) are shared.
        /// </summary>
        public IEnumerable<FilterItem>? Filters { get; set; }
    }
}
