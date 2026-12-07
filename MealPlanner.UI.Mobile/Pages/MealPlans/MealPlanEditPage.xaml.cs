using CommunityToolkit.Maui.Extensions;
using MealPlanner.Shared.Models;
using MealPlanner.UI.Mobile.ViewModels.MealPlans;
using MealPlanner.UI.Mobile.Views.Controls;
using RecipeBook.Shared.Models;

namespace MealPlanner.UI.Mobile.Pages.MealPlans
{
    public partial class MealPlanEditPage : ContentPage
    {
        public MealPlanEditPage(MealPlanEditViewModel viewModel)
        {
            InitializeComponent();
            BindingContext = viewModel;
        }

        private async void OnSelectRecipeTapped(object? sender, TappedEventArgs e)
        {
            if (BindingContext is not MealPlanEditViewModel viewModel)
                return;

            var items = viewModel.FilteredRecipes.Select(r => new SelectorItem(r, r.Name, r.RecipeCategoryName, r.ThumbnailUrl)).ToList();
            var popup = new SelectorPopup(
                items,
                MealPlans.Resources.MealPlanEditPage.SelectRecipeTitle,
                MealPlans.Resources.MealPlanEditPage.PlaceholderSearchRecipes,
                MealPlans.Resources.MealPlanEditPage.EmptyRecipesSearchLabel);
            var result = await this.ShowPopupAsync<object>(popup);
            if (!result.WasDismissedByTappingOutsideOfPopup && result.Result is RecipeModel recipe)
                viewModel.SelectedRecipe = recipe;
        }

        private async void OnSelectCategoryTapped(object? sender, TappedEventArgs e)
        {
            if (BindingContext is not MealPlanEditViewModel viewModel)
                return;

            var items = viewModel.Categories.Select(c => new SelectorItem(c, c.Name)).ToList();
            var popup = new SelectorPopup(
                items,
                MealPlans.Resources.MealPlanEditPage.FilterByCategoryTitle,
                MealPlans.Resources.MealPlanEditPage.PlaceholderSearchCategories,
                MealPlans.Resources.MealPlanEditPage.EmptyCategoriesLabel);
            var result = await this.ShowPopupAsync<object>(popup);
            if (!result.WasDismissedByTappingOutsideOfPopup && result.Result is RecipeCategoryModel category)
                viewModel.SelectedCategory = category;
        }

        private async void OnMakeShoppingListClicked(object? sender, EventArgs e)
        {
            if (BindingContext is not MealPlanEditViewModel viewModel)
                return;

            var shops = viewModel.GetShopsForSelection();
            if (shops is null || shops.Count == 0)
                return;

            var items = shops
                .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                .Select(s => new SelectorItem(s, s.Name, imageUrl: s.ThumbnailUrl ?? "shopplaceholder.jpg"))
                .ToList();
            var popup = new SelectorPopup(
                items,
                MealPlans.Resources.MealPlanEditPage.SelectShopTitle,
                MealPlans.Resources.MealPlanEditPage.PlaceholderSearchShops,
                MealPlans.Resources.MealPlanEditPage.EmptyShopsLabel);
            var result = await this.ShowPopupAsync<object>(popup);
            if (!result.WasDismissedByTappingOutsideOfPopup && result.Result is ShopModel shop)
                await viewModel.MakeShoppingListAsync(shop);
        }
    }
}
