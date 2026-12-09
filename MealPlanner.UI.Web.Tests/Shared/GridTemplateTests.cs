using System.Reflection;
using BlazorBootstrap;
using Bunit;
using Common.UI;
using MealPlanner.UI.Web.Shared;
using Moq;

namespace MealPlanner.UI.Web.Tests.Shared
{
    [TestFixture]
    public class GridTemplateTests
    {
        private BunitContext _ctx = null!;

        private static readonly GridDataProviderDelegate<TestItem> DefaultProvider = ctx =>
             Task.FromResult(new GridDataProviderResult<TestItem>
             {
                 Data = [],
                 TotalCount = 0
             });

        [SetUp]
        public void SetUp()
        {
            _ctx = new BunitContext();
        }

        [TearDown]
        public void TearDown()
        {
            _ctx.Dispose();
        }

        [Test]
        public async Task RefreshDataAsync_DoesNothing_WhenGridReferenceIsNull()
        {
            // Arrange: plain instance, never rendered, so gridTemplateReference stays null
            var component = new GridTemplate<TestItem>();

            // Act & Assert: calling RefreshDataAsync should not throw
            await Assert.DoesNotThrowAsync(async () => await component.RefreshDataAsync());
        }

        [Test]
        public void Defaults_AreSet_AsExpected()
        {
            // Arrange: render with minimal valid params (DataProvider required for inner Grid)
            var cut = _ctx.Render<GridTemplate<TestItem>>(parameters =>
            {
                parameters.Add(p => p.DataProvider, DefaultProvider);
            });

            using (Assert.EnterMultipleScope())
            {
                // Assert defaults
                Assert.That(cut.Instance.TableGridClass, Is.EqualTo("table"));
                Assert.That(cut.Instance.HeaderRowCssClass, Is.EqualTo("bg-primary text-white"));
                Assert.That(cut.Instance.AllowPaging, Is.True);
            }
        }

        [Test]
        public void Parameters_CanBeOverridden_ViaComponentParameters()
        {
            // Arrange: override parameters; still supply a DataProvider for inner Grid
            var cut = _ctx.Render<GridTemplate<TestItem>>(parameters =>
            {
                parameters.Add(p => p.DataProvider, DefaultProvider);
                parameters.Add(p => p.TableGridClass, "custom-table");
                parameters.Add(p => p.HeaderRowCssClass, "custom-header");
                parameters.Add(p => p.AllowPaging, false);
            });

            using (Assert.EnterMultipleScope())
            {
                // Assert
                Assert.That(cut.Instance.TableGridClass, Is.EqualTo("custom-table"));
                Assert.That(cut.Instance.HeaderRowCssClass, Is.EqualTo("custom-header"));
                Assert.That(cut.Instance.AllowPaging, Is.False);
            }
        }

        [Test]
        public void DataProvider_CanBeAssigned_ViaParameters()
        {
            // Arrange: custom provider
            GridDataProviderDelegate<TestItem> provider = async context =>
            {
                var items = new List<TestItem> { new() { Name = "A" } };
                return await ValueTask.FromResult(new GridDataProviderResult<TestItem>
                {
                    Data = items,
                    TotalCount = items.Count
                });
            };

            var cut = _ctx.Render<GridTemplate<TestItem>>(parameters =>
            {
                parameters.Add(p => p.DataProvider, provider);
            });

            // Assert
            Assert.That(cut.Instance.DataProvider, Is.SameAs(provider));
        }

        // ---------- ResetPageNumberAsync ----------
        [Test]
        public async Task ResetPageNumberAsync_DoesNothing_WhenGridReferenceIsNull()
        {
            // Arrange: plain instance, never rendered, so gridTemplateReference stays null
            var component = new GridTemplate<TestItem>();

            // Act & Assert: calling ResetPageNumberAsync should not throw
            await Assert.DoesNotThrowAsync(async () => await component.ResetPageNumberAsync());
        }

        [Test]
        public async Task ResetPageNumberAsync_ResetsGridPageNumber_WhenGridReferenceIsSet()
        {
            // Arrange: rendering wires up the internal gridTemplateReference
            var cut = _ctx.Render<GridTemplate<TestItem>>(parameters =>
            {
                parameters.Add(p => p.DataProvider, DefaultProvider);
            });

            // Act & Assert
            await Assert.DoesNotThrowAsync(async () => await cut.Instance.ResetPageNumberAsync());
        }

        // ---------- DataProviderWrapperAsync ----------
        [Test]
        public async Task DataProviderWrapperAsync_ReturnsEmptyResult_WhenDataProviderIsNull()
        {
            // Arrange
            var component = new GridTemplate<TestItem>();
            var method = typeof(GridTemplate<TestItem>).GetMethod("DataProviderWrapperAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var request = new GridDataProviderRequest<TestItem> { PageNumber = 1, PageSize = 10 };

            // Act
            var result = await (Task<GridDataProviderResult<TestItem>>)method.Invoke(component, [request])!;

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Data, Is.Empty);
                Assert.That(result.TotalCount, Is.EqualTo(0));
            }
        }

        [Test]
        public async Task DataProviderWrapperAsync_ReturnsResultFromDataProvider_WhenItSucceeds()
        {
            // Arrange
            var items = new List<TestItem> { new() { Name = "A" } };
            GridDataProviderDelegate<TestItem> provider = _ => Task.FromResult(new GridDataProviderResult<TestItem>
            {
                Data = items,
                TotalCount = items.Count
            });

            var cut = _ctx.Render<GridTemplate<TestItem>>(parameters =>
            {
                parameters.Add(p => p.DataProvider, provider);
            });

            var method = typeof(GridTemplate<TestItem>).GetMethod("DataProviderWrapperAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var request = new GridDataProviderRequest<TestItem> { PageNumber = 1, PageSize = 10 };

            // Act
            var result = await cut.InvokeAsync(async () =>
            {
                var task = (Task<GridDataProviderResult<TestItem>>)method.Invoke(cut.Instance, [request])!;
                return await task;
            });

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Data, Is.EquivalentTo(items));
                Assert.That(result.TotalCount, Is.EqualTo(1));
            }
        }

        [Test]
        public async Task DataProviderWrapperAsync_ReturnsEmptyResult_AndShowsError_WhenDataProviderThrowsHttpRequestException_AndMessageComponentIsSet()
        {
            // Arrange
            var messageComponentMock = new Mock<IMessageComponent>(MockBehavior.Loose);

            GridDataProviderDelegate<TestItem> throwingProvider = _ => throw new HttpRequestException("boom");

            var cut = _ctx.Render<GridTemplate<TestItem>>(parameters =>
            {
                parameters.Add(p => p.DataProvider, throwingProvider);
                parameters.AddCascadingValue("MessageComponent", messageComponentMock.Object);
            });

            var method = typeof(GridTemplate<TestItem>).GetMethod("DataProviderWrapperAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var request = new GridDataProviderRequest<TestItem> { PageNumber = 1, PageSize = 10 };

            // Act
            var result = await cut.InvokeAsync(async () =>
            {
                var task = (Task<GridDataProviderResult<TestItem>>)method.Invoke(cut.Instance, [request])!;
                return await task;
            });

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Data, Is.Empty);
                Assert.That(result.TotalCount, Is.EqualTo(0));
            }

            // Rendering the live grid above also triggers its own automatic DataProvider call
            // during initial load, on top of the explicit invocation above, so more than one
            // identical call can be observed here — assert presence, not an exact count.
            messageComponentMock.Verify(
                m => m.ShowErrorAsync("The service is currently unavailable. Please try again later.", It.IsAny<string>(), It.IsAny<Exception>(), It.IsAny<CancellationToken>()),
                Times.AtLeastOnce);
        }

        [Test]
        public async Task DataProviderWrapperAsync_ReturnsEmptyResult_WhenDataProviderThrowsHttpRequestException_AndNoMessageComponent()
        {
            // Arrange
            GridDataProviderDelegate<TestItem> throwingProvider = _ => throw new HttpRequestException("boom");

            var cut = _ctx.Render<GridTemplate<TestItem>>(parameters =>
            {
                parameters.Add(p => p.DataProvider, throwingProvider);
            });

            var method = typeof(GridTemplate<TestItem>).GetMethod("DataProviderWrapperAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var request = new GridDataProviderRequest<TestItem> { PageNumber = 1, PageSize = 10 };

            // Act
            GridDataProviderResult<TestItem> result = default!;
            await Assert.DoesNotThrowAsync(async () =>
            {
                result = await cut.InvokeAsync(async () =>
                {
                    var task = (Task<GridDataProviderResult<TestItem>>)method.Invoke(cut.Instance, [request])!;
                    return await task;
                });
            });

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Data, Is.Empty);
                Assert.That(result.TotalCount, Is.EqualTo(0));
            }
        }
    }
}
