using CommunityToolkit.Maui.Extensions;
using MealPlanner.Shared.Models;
using MealPlanner.UI.Mobile.ViewModels.MealPlans;
using MealPlanner.UI.Mobile.Views.Controls;
using RecipeBook.Shared.Models;

namespace MealPlanner.UI.Mobile.Pages.MealPlans
{
    public partial class ShoppingListEditPage : ContentPage
    {
        private readonly ShoppingListEditViewModel _vm;

        public ShoppingListEditPage(ShoppingListEditViewModel viewModel)
        {
            InitializeComponent();
            BindingContext = _vm = viewModel;
        }

        private async void OnSelectShopTapped(object? sender, TappedEventArgs e)
        {
            var items = _vm.Shops
                .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                .Select(s => new SelectorItem(s, s.Name, imageUrl: s.ThumbnailUrl ?? "shopplaceholder.jpg"))
                .ToList();
            var popup = new SelectorPopup(
                items,
                MealPlans.Resources.ShoppingListEditPage.SelectShopTitle,
                MealPlans.Resources.ShoppingListEditPage.PlaceholderSearchShops,
                MealPlans.Resources.ShoppingListEditPage.EmptyShopsLabel);
            var result = await this.ShowPopupAsync<object>(popup);
            if (!result.WasDismissedByTappingOutsideOfPopup && result.Result is ShopModel shop)
                _vm.SelectedShop = shop;
        }

        private async void OnSelectProductCategoryTapped(object? sender, TappedEventArgs e)
        {
            var items = _vm.ProductCategories.Select(c => new SelectorItem(c, c.Name)).ToList();
            var popup = new SelectorPopup(
                items,
                MealPlans.Resources.ShoppingListEditPage.ProductCategoryTitle,
                MealPlans.Resources.ShoppingListEditPage.PlaceholderSearchProductCategories,
                MealPlans.Resources.ShoppingListEditPage.EmptyProductCategoriesLabel);
            var result = await this.ShowPopupAsync<object>(popup);
            if (!result.WasDismissedByTappingOutsideOfPopup && result.Result is ProductCategoryModel category)
                _vm.SelectedProductCategory = category;
        }

        private async void OnSelectProductTapped(object? sender, TappedEventArgs e)
        {
            var items = _vm.ProductsByCategory.Select(p => new SelectorItem(p, p.Name, p.ProductCategoryName, p.ThumbnailUrl)).ToList();
            var popup = new SelectorPopup(
                items,
                MealPlans.Resources.ShoppingListEditPage.SelectProductTitle,
                MealPlans.Resources.ShoppingListEditPage.PlaceholderSearchProducts,
                MealPlans.Resources.ShoppingListEditPage.EmptyProductsSearchLabel);
            var result = await this.ShowPopupAsync<object>(popup);
            if (!result.WasDismissedByTappingOutsideOfPopup && result.Result is ProductModel product)
                _vm.SelectedProduct = product;
        }

        private async void OnSelectUnitTapped(object? sender, TappedEventArgs e)
        {
            var items = _vm.UnitsForProduct.Select(u => new SelectorItem(u, u.Name)).ToList();
            var popup = new SelectorPopup(
                items,
                MealPlans.Resources.ShoppingListEditPage.UnitTitle,
                MealPlans.Resources.ShoppingListEditPage.PlaceholderSearchUnits,
                MealPlans.Resources.ShoppingListEditPage.EmptyUnitsLabel);
            var result = await this.ShowPopupAsync<object>(popup);
            if (!result.WasDismissedByTappingOutsideOfPopup && result.Result is UnitModel unit)
                _vm.SelectedUnit = unit;
        }

        private async void OnAddFromMealPlanClicked(object? sender, EventArgs e)
        {
            var plans = await _vm.LoadMealPlansForSelectionAsync();
            if (plans is null || plans.Count == 0) return;

            var items = plans.Select(p => new SelectorItem(p, p.Name)).ToList();
            var popup = new SelectorPopup(
                items,
                MealPlans.Resources.ShoppingListEditPage.SelectMealPlanTitle,
                MealPlans.Resources.ShoppingListEditPage.PlaceholderSearchMealPlans,
                MealPlans.Resources.ShoppingListEditPage.EmptyMealPlansLabel);
            var result = await this.ShowPopupAsync<object>(popup);
            if (!result.WasDismissedByTappingOutsideOfPopup && result.Result is MealPlanModel plan)
                await _vm.AddFromMealPlanAsync(plan);
        }

        private async void OnAddFromRecipeClicked(object? sender, EventArgs e)
        {
            var recipes = await _vm.LoadRecipesForSelectionAsync();
            if (recipes is null || recipes.Count == 0) return;

            var items = recipes.Select(r => new SelectorItem(r, r.Name, r.RecipeCategoryName, r.ThumbnailUrl)).ToList();
            var popup = new SelectorPopup(
                items,
                MealPlans.Resources.ShoppingListEditPage.SelectRecipeTitle,
                MealPlans.Resources.ShoppingListEditPage.PlaceholderSearchRecipes,
                MealPlans.Resources.ShoppingListEditPage.EmptyRecipesLabel);
            var result = await this.ShowPopupAsync<object>(popup);
            if (!result.WasDismissedByTappingOutsideOfPopup && result.Result is RecipeModel recipe)
                await _vm.AddFromRecipeAsync(recipe);
        }

        private async void OnProductCollectedChanged(object? sender, CheckedChangedEventArgs e)
        {
            if (sender is not CheckBox { BindingContext: ShoppingListProductEditModel item })
                return;

            await _vm.OnProductCollectedChangedAsync(item);
        }
    }
}
