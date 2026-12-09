using System.Reflection;
using Bunit;
using MealPlanner.UI.Web.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using RecipeBook.Shared.Models;

namespace MealPlanner.UI.Web.Tests.Shared
{
    [TestFixture]
    public class RecipePickerTests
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

        private IRenderedComponent<RecipePicker> RenderComponent(
            IEnumerable<RecipeModel>? recipes = null,
            string? value = null,
            string placeholder = "Choose...",
            EventCallback<string?> valueChanged = default)
        {
            return _ctx.Render<RecipePicker>(ps =>
            {
                ps.Add(p => p.Id, "Recipe");
                ps.Add(p => p.Recipes, recipes);
                ps.Add(p => p.Value, value);
                ps.Add(p => p.Placeholder, placeholder);
                ps.Add(p => p.ValueChanged, valueChanged);
            });
        }

        private static object? GetPrivate(RecipePicker instance, string name) =>
            typeof(RecipePicker).GetProperty(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(instance);

        // ---------- SelectedRecipe ----------
        [Test]
        public void SelectedRecipe_ReturnsMatchingRecipe_WhenIdMatches()
        {
            // Arrange
            var recipe1 = new RecipeModel(Guid.NewGuid(), "Pasta");
            var recipe2 = new RecipeModel(Guid.NewGuid(), "Pizza");
            var cut = RenderComponent([recipe1, recipe2], recipe2.Id.ToString());

            // Act
            var selected = GetPrivate(cut.Instance, "SelectedRecipe");

            // Assert
            Assert.That(selected, Is.SameAs(recipe2));
        }

        [Test]
        public void SelectedRecipe_ReturnsNull_WhenNoIdMatches()
        {
            // Arrange
            var recipe1 = new RecipeModel(Guid.NewGuid(), "Pasta");
            var cut = RenderComponent([recipe1], Guid.NewGuid().ToString());

            // Act
            var selected = GetPrivate(cut.Instance, "SelectedRecipe");

            // Assert
            Assert.That(selected, Is.Null);
        }

        // ---------- FilteredRecipes / OnFilterInput ----------
        [Test]
        public void FilteredRecipes_ReturnsAllRecipes_WhenFilterTextEmpty()
        {
            // Arrange
            var recipe1 = new RecipeModel(Guid.NewGuid(), "Pasta");
            var recipe2 = new RecipeModel(Guid.NewGuid(), "Pizza");
            var cut = RenderComponent([recipe1, recipe2]);

            // Act
            var filtered = (IEnumerable<RecipeModel>?)GetPrivate(cut.Instance, "FilteredRecipes");

            // Assert
            Assert.That(filtered, Is.EquivalentTo(new[] { recipe1, recipe2 }));
        }

        [Test]
        public void OnFilterInput_FiltersRecipes_ByNameCaseInsensitive()
        {
            // Arrange
            var recipe1 = new RecipeModel(Guid.NewGuid(), "Pasta");
            var recipe2 = new RecipeModel(Guid.NewGuid(), "Pizza");
            var cut = RenderComponent([recipe1, recipe2]);

            var onFilterInput = typeof(RecipePicker).GetMethod("OnFilterInput", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            cut.InvokeAsync(() => onFilterInput.Invoke(cut.Instance, [new ChangeEventArgs { Value = "piz" }]));
            var filtered = (IEnumerable<RecipeModel>?)GetPrivate(cut.Instance, "FilteredRecipes");

            // Assert
            Assert.That(filtered, Is.EquivalentTo(new[] { recipe2 }));
        }

        // ---------- SelectAsync ----------
        [Test]
        public async Task SelectAsync_WithRecipe_InvokesValueChanged_WithRecipeId_AndClearsFilterText()
        {
            // Arrange
            string? received = null;
            var callback = EventCallback.Factory.Create<string?>(this, v => received = v);

            var recipe = new RecipeModel(Guid.NewGuid(), "Pasta");
            var cut = RenderComponent([recipe], valueChanged: callback);

            var onFilterInput = typeof(RecipePicker).GetMethod("OnFilterInput", BindingFlags.Instance | BindingFlags.NonPublic)!;
            await cut.InvokeAsync(() => onFilterInput.Invoke(cut.Instance, [new ChangeEventArgs { Value = "pas" }]));

            var selectAsync = typeof(RecipePicker).GetMethod("SelectAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)selectAsync.Invoke(cut.Instance, [recipe])!;
                await task;
            });

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(received, Is.EqualTo(recipe.Id.ToString()));
                Assert.That((string?)GetPrivate(cut.Instance, "FilterText"), Is.EqualTo(string.Empty));
            }
        }

        [Test]
        public async Task SelectAsync_WithNull_InvokesValueChanged_WithZero()
        {
            // Arrange
            string? received = null;
            var callback = EventCallback.Factory.Create<string?>(this, v => received = v);

            var cut = RenderComponent(valueChanged: callback);

            var selectAsync = typeof(RecipePicker).GetMethod("SelectAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)selectAsync.Invoke(cut.Instance, [null])!;
                await task;
            });

            // Assert
            Assert.That(received, Is.EqualTo("0"));
        }

        // ---------- Rendering ----------
        [Test]
        public void Render_WithSelectedRecipe_ShowsNameAndThumbnail()
        {
            // Arrange
            var recipe = new RecipeModel(Guid.NewGuid(), "Pasta") { ThumbnailUrl = "data:image/jpg;base64,AAA" };

            // Act
            var cut = RenderComponent([recipe], recipe.Id.ToString());

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(cut.Markup, Does.Contain("Pasta"));
                Assert.That(cut.Markup, Does.Contain("data:image/jpg;base64,AAA"));
            }
        }

        [Test]
        public void Render_WithoutSelectedRecipe_ShowsPlaceholder()
        {
            // Act
            var cut = RenderComponent(placeholder: "Pick a recipe");

            // Assert
            Assert.That(cut.Markup, Does.Contain("Pick a recipe"));
        }
    }
}
