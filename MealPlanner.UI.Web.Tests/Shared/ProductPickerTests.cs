using System.Reflection;
using Bunit;
using MealPlanner.UI.Web.Shared;
using Microsoft.AspNetCore.Components;
using RecipeBook.Shared.Models;

namespace MealPlanner.UI.Web.Tests.Shared
{
    [TestFixture]
    public class ProductPickerTests
    {
        private BunitContext _ctx = null!;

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

        private IRenderedComponent<ProductPicker> RenderComponent(
            IEnumerable<ProductModel>? products = null,
            string? selectedProductId = null,
            string placeholder = "Choose...",
            EventCallback<ChangeEventArgs> onChanged = default)
        {
            return _ctx.Render<ProductPicker>(ps =>
            {
                ps.Add(p => p.Id, "Product");
                ps.Add(p => p.Products, products);
                ps.Add(p => p.SelectedProductId, selectedProductId);
                ps.Add(p => p.Placeholder, placeholder);
                ps.Add(p => p.OnChanged, onChanged);
            });
        }

        private static object? GetPrivate(ProductPicker instance, string name) =>
            typeof(ProductPicker).GetProperty(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(instance);

        // ---------- SelectedProduct ----------
        [Test]
        public void SelectedProduct_ReturnsMatchingProduct_WhenIdMatches()
        {
            // Arrange
            var product1 = new ProductModel(Guid.NewGuid(), "Apple");
            var product2 = new ProductModel(Guid.NewGuid(), "Banana");
            var cut = RenderComponent([product1, product2], product2.Id.ToString());

            // Act
            var selected = GetPrivate(cut.Instance, "SelectedProduct");

            // Assert
            Assert.That(selected, Is.SameAs(product2));
        }

        [Test]
        public void SelectedProduct_ReturnsNull_WhenNoIdMatches()
        {
            // Arrange
            var product1 = new ProductModel(Guid.NewGuid(), "Apple");
            var cut = RenderComponent([product1], Guid.NewGuid().ToString());

            // Act
            var selected = GetPrivate(cut.Instance, "SelectedProduct");

            // Assert
            Assert.That(selected, Is.Null);
        }

        // ---------- FilteredProducts / OnFilterInput ----------
        [Test]
        public void FilteredProducts_ReturnsAllProducts_WhenFilterTextEmpty()
        {
            // Arrange
            var product1 = new ProductModel(Guid.NewGuid(), "Apple");
            var product2 = new ProductModel(Guid.NewGuid(), "Banana");
            var cut = RenderComponent([product1, product2]);

            // Act
            var filtered = (IEnumerable<ProductModel>?)GetPrivate(cut.Instance, "FilteredProducts");

            // Assert
            Assert.That(filtered, Is.EquivalentTo(new[] { product1, product2 }));
        }

        [Test]
        public void OnFilterInput_FiltersProducts_ByNameCaseInsensitive()
        {
            // Arrange
            var product1 = new ProductModel(Guid.NewGuid(), "Apple");
            var product2 = new ProductModel(Guid.NewGuid(), "Banana");
            var cut = RenderComponent([product1, product2]);

            var onFilterInput = typeof(ProductPicker).GetMethod("OnFilterInput", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            cut.InvokeAsync(() => onFilterInput.Invoke(cut.Instance, [new ChangeEventArgs { Value = "ban" }]));
            var filtered = (IEnumerable<ProductModel>?)GetPrivate(cut.Instance, "FilteredProducts");

            // Assert
            Assert.That(filtered, Is.EquivalentTo(new[] { product2 }));
        }

        // ---------- SelectAsync ----------
        [Test]
        public async Task SelectAsync_WithProduct_InvokesOnChanged_WithProductId_AndClearsFilterText()
        {
            // Arrange
            ChangeEventArgs? received = null;
            var callback = EventCallback.Factory.Create<ChangeEventArgs>(this, e => received = e);

            var product = new ProductModel(Guid.NewGuid(), "Apple");
            var cut = RenderComponent([product], onChanged: callback);

            var onFilterInput = typeof(ProductPicker).GetMethod("OnFilterInput", BindingFlags.Instance | BindingFlags.NonPublic)!;
            await cut.InvokeAsync(() => onFilterInput.Invoke(cut.Instance, [new ChangeEventArgs { Value = "app" }]));

            var selectAsync = typeof(ProductPicker).GetMethod("SelectAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)selectAsync.Invoke(cut.Instance, [product])!;
                await task;
            });

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(received, Is.Not.Null);
                Assert.That(received!.Value, Is.EqualTo(product.Id.ToString()));
                Assert.That((string?)GetPrivate(cut.Instance, "FilterText"), Is.EqualTo(string.Empty));
            }
        }

        [Test]
        public async Task SelectAsync_WithNull_InvokesOnChanged_WithZero()
        {
            // Arrange
            ChangeEventArgs? received = null;
            var callback = EventCallback.Factory.Create<ChangeEventArgs>(this, e => received = e);

            var cut = RenderComponent(onChanged: callback);

            var selectAsync = typeof(ProductPicker).GetMethod("SelectAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)selectAsync.Invoke(cut.Instance, [null])!;
                await task;
            });

            // Assert
            Assert.That(received, Is.Not.Null);
            Assert.That(received!.Value, Is.EqualTo("0"));
        }

        // ---------- Rendering ----------
        [Test]
        public void Render_WithSelectedProduct_ShowsNameAndUnit()
        {
            // Arrange
            var unit = new UnitModel(Guid.NewGuid(), "kg", Common.Constants.Units.UnitType.Weight);
            var product = new ProductModel(Guid.NewGuid(), "Apple")
            {
                ThumbnailUrl = "data:image/jpg;base64,AAA",
                BaseUnit = unit
            };

            // Act
            var cut = RenderComponent([product], product.Id.ToString());

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(cut.Markup, Does.Contain("Apple"));
                Assert.That(cut.Markup, Does.Contain("kg"));
                Assert.That(cut.Markup, Does.Contain("data:image/jpg;base64,AAA"));
            }
        }

        [Test]
        public void Render_WithoutSelectedProduct_ShowsPlaceholder()
        {
            // Act
            var cut = RenderComponent(placeholder: "Pick a product");

            // Assert
            Assert.That(cut.Markup, Does.Contain("Pick a product"));
        }
    }
}
