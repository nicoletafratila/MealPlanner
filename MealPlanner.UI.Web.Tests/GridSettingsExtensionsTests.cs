using System.Linq;
using BlazorBootstrap;
using Common.Pagination;
using MealPlanner.UI.Web.Tests.Shared;

namespace MealPlanner.UI.Web.Tests
{
    [TestFixture]
    public class GridSettingsExtensionsTests
    {
        [Test]
        public void ToQueryParameters_WhenNoFiltersOrSorting_MapsPagingAndDefaultsSortingToEmpty()
        {
            // Arrange
            var request = new GridDataProviderRequest<TestItem> { PageNumber = 2, PageSize = 15 };

            // Act
            var result = request.ToQueryParameters();

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.PageNumber, Is.EqualTo(2));
                Assert.That(result.PageSize, Is.EqualTo(15));
                Assert.That(result.Filters, Is.Null);
                Assert.That(result.Sorting, Is.Not.Null.And.Empty);
            }
        }

        [Test]
        public void ToQueryParameters_WhenFiltersAndSortingPresent_MapsEachItem()
        {
            // Arrange
            var filters = new[]
            {
                new BlazorBootstrap.FilterItem("Name", "chicken", BlazorBootstrap.FilterOperator.Contains, StringComparison.OrdinalIgnoreCase)
            };
            var sorting = new[]
            {
                new SortingItem<TestItem>("Name", i => i.Name, BlazorBootstrap.SortDirection.Descending)
            };
            var request = new GridDataProviderRequest<TestItem>
            {
                PageNumber = 1,
                PageSize = 20,
                Filters = filters,
                Sorting = sorting
            };

            // Act
            var result = request.ToQueryParameters();

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Filters!.Count(), Is.EqualTo(1));
                var filter = result.Filters!.ElementAt(0);
                Assert.That(filter.PropertyName, Is.EqualTo("Name"));
                Assert.That(filter.Value, Is.EqualTo("chicken"));
                Assert.That(filter.Operator, Is.EqualTo(Common.Pagination.FilterOperator.Contains));
                Assert.That(filter.StringComparison, Is.EqualTo(StringComparison.OrdinalIgnoreCase));

                Assert.That(result.Sorting.Count(), Is.EqualTo(1));
                var sort = result.Sorting.ElementAt(0);
                Assert.That(sort.PropertyName, Is.EqualTo("Name"));
                Assert.That(sort.Direction, Is.EqualTo(Common.Pagination.SortDirection.Descending));
            }
        }

        [Test]
        public void ToGridSettings_MapsPageNumberAndPageSize_Only()
        {
            // Arrange
            var qp = new QueryParameters<TestItem> { PageNumber = 3, PageSize = 25 };

            // Act
            var settings = qp.ToGridSettings();

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(settings.PageNumber, Is.EqualTo(3));
                Assert.That(settings.PageSize, Is.EqualTo(25));
            }
        }
    }
}
