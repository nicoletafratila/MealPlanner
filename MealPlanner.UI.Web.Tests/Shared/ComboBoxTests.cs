using System.Reflection;
using Bunit;
using MealPlanner.UI.Web.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace MealPlanner.UI.Web.Tests.Shared
{
    [TestFixture]
    public class ComboBoxTests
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

        private IRenderedComponent<ComboBox<ComboBoxTestItem, int>> RenderComponent(
            IEnumerable<ComboBoxTestItem>? items = null,
            int value = default,
            EventCallback<int> valueChanged = default,
            string? placeholder = "Choose...",
            bool showClearButton = false)
        {
            return _ctx.Render<ComboBox<ComboBoxTestItem, int>>(ps =>
            {
                ps.Add(p => p.Id, "Combo");
                ps.Add(p => p.Items, items);
                ps.Add(p => p.IdSelector, (ComboBoxTestItem i) => i.Id);
                ps.Add(p => p.TextSelector, (ComboBoxTestItem i) => i.Name);
                ps.Add(p => p.Value, value);
                ps.Add(p => p.ValueChanged, valueChanged);
                ps.Add(p => p.Placeholder, placeholder);
                ps.Add(p => p.ShowClearButton, showClearButton);
            });
        }

        private static object? GetPrivate(ComboBox<ComboBoxTestItem, int> instance, string name) =>
            typeof(ComboBox<ComboBoxTestItem, int>).GetProperty(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(instance);

        private static void SetFilterText(IRenderedComponent<ComboBox<ComboBoxTestItem, int>> cut, string text)
        {
            var onFilterInput = typeof(ComboBox<ComboBoxTestItem, int>).GetMethod("OnFilterInput", BindingFlags.Instance | BindingFlags.NonPublic)!;
            cut.InvokeAsync(() => onFilterInput.Invoke(cut.Instance, [new ChangeEventArgs { Value = text }]));
        }

        // ---------- SelectAsync ----------
        [Test]
        public async Task SelectAsync_WithItem_UpdatesValue_InvokesValueChanged_AndClearsFilterText()
        {
            // Arrange
            int? received = null;
            var callback = EventCallback.Factory.Create<int>(this, v => received = v);
            var item1 = new ComboBoxTestItem(1, "Apple");
            var item2 = new ComboBoxTestItem(2, "Banana");
            var cut = RenderComponent([item1, item2], valueChanged: callback);
            SetFilterText(cut, "ban");

            var selectAsync = typeof(ComboBox<ComboBoxTestItem, int>).GetMethod("SelectAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)selectAsync.Invoke(cut.Instance, [item2])!;
                await task;
            });

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(received, Is.EqualTo(item2.Id));
                Assert.That(cut.Instance.Value, Is.EqualTo(item2.Id));
                Assert.That((string?)GetPrivate(cut.Instance, "FilterText"), Is.EqualTo(string.Empty));
            }
        }

        [Test]
        public async Task SelectAsync_WithItem_UpdatesSelectedText()
        {
            // Arrange
            var callback = EventCallback.Factory.Create<int>(this, _ => { });
            var item1 = new ComboBoxTestItem(1, "Apple");
            var item2 = new ComboBoxTestItem(2, "Banana");
            var cut = RenderComponent([item1, item2], valueChanged: callback);

            var selectAsync = typeof(ComboBox<ComboBoxTestItem, int>).GetMethod("SelectAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)selectAsync.Invoke(cut.Instance, [item2])!;
                await task;
            });
            cut.Render();

            // Assert
            Assert.That(cut.Markup, Does.Contain("Banana"));
        }

        // ---------- ClearAsync ----------
        [Test]
        public async Task ClearAsync_ResetsValueToDefault_InvokesValueChanged_AndClearsFilterText()
        {
            // Arrange
            int? received = null;
            var callback = EventCallback.Factory.Create<int>(this, v => received = v);
            var item1 = new ComboBoxTestItem(1, "Apple");
            var cut = RenderComponent([item1], value: item1.Id, valueChanged: callback);
            SetFilterText(cut, "app");

            var clearAsync = typeof(ComboBox<ComboBoxTestItem, int>).GetMethod("ClearAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)clearAsync.Invoke(cut.Instance, null)!;
                await task;
            });

            // Assert
            using (Assert.EnterMultipleScope())
            {
                Assert.That(received, Is.EqualTo(default(int)));
                Assert.That(cut.Instance.Value, Is.EqualTo(default(int)));
                Assert.That((string?)GetPrivate(cut.Instance, "FilterText"), Is.EqualTo(string.Empty));
            }
        }

        [Test]
        public async Task ClearAsync_HidesClearButton_WhenShowClearButtonIsTrue()
        {
            // Arrange
            var callback = EventCallback.Factory.Create<int>(this, _ => { });
            var item1 = new ComboBoxTestItem(1, "Apple");
            var cut = RenderComponent([item1], value: item1.Id, valueChanged: callback, showClearButton: true);

            // Sanity check: clear button is visible while a value is selected
            Assert.That(cut.Markup, Does.Contain("combo-box-clear"));

            var clearAsync = typeof(ComboBox<ComboBoxTestItem, int>).GetMethod("ClearAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Act
            await cut.InvokeAsync(async () =>
            {
                var task = (Task)clearAsync.Invoke(cut.Instance, null)!;
                await task;
            });
            cut.Render();

            // Assert
            Assert.That(cut.Markup, Does.Not.Contain("combo-box-clear"));
        }
    }
}
