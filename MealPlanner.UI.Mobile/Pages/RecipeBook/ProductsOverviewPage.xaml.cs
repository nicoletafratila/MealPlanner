using CommunityToolkit.Maui.Extensions;
using Identity.Shared.Models;
using MealPlanner.UI.Mobile.ViewModels.RecipeBook;
using MealPlanner.UI.Mobile.Views.Controls;
using RecipeBook.Shared.Models;

namespace MealPlanner.UI.Mobile.Pages.RecipeBook
{
    public partial class ProductsOverviewPage : ContentPage
    {
        private readonly ProductsOverviewViewModel _vm;

        public ProductsOverviewPage(ProductsOverviewViewModel viewModel)
        {
            InitializeComponent();
            BindingContext = _vm = viewModel;
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            _vm.LoadCommand.Execute(null);
        }

        private async void OnSelectCategoryTapped(object? sender, TappedEventArgs e)
        {
            var items = _vm.Categories.Where(c => c.Id != Guid.Empty).Select(c => new SelectorItem(c, c.Name)).ToList();
            var popup = new SelectorPopup(
                items,
                RecipeBook.Resources.ProductsOverviewPage.AllCategoriesTitle,
                RecipeBook.Resources.ProductsOverviewPage.PlaceholderSearchCategories,
                RecipeBook.Resources.ProductsOverviewPage.EmptyCategoriesLabel);
            var result = await this.ShowPopupAsync<object>(popup);
            if (!result.WasDismissedByTappingOutsideOfPopup && result.Result is ProductCategoryModel category)
                _vm.SelectedCategory = category;
        }

        private async void OnShareAllTapped(object? sender, EventArgs e)
        {
            var users = await _vm.GetShareUsersAsync();
            if (users.Count == 0)
            {
                await this.DisplayAlertAsync(
                    RecipeBook.Resources.ProductsOverviewPage.ShareAllButton,
                    RecipeBook.Resources.ProductsOverviewPage.ShareAllNoUsersMessage,
                    RecipeBook.Resources.ProductsOverviewPage.OkButton);
                return;
            }

            var items = users.Select(u => new SelectorItem(u, DisplayName(u), u.Username)).ToList();
            var popup = new SelectorPopup(
                items,
                RecipeBook.Resources.ProductsOverviewPage.ShareAllButton,
                RecipeBook.Resources.ProductsOverviewPage.PlaceholderSearchUsers,
                RecipeBook.Resources.ProductsOverviewPage.EmptyUsersLabel);
            var result = await this.ShowPopupAsync<object>(popup);
            if (!result.WasDismissedByTappingOutsideOfPopup && result.Result is ApplicationUserListModel user)
                await _vm.ShareAllToUserAsync(user.UserId);
        }

        private static string DisplayName(ApplicationUserListModel user)
        {
            var fullName = string.Join(" ", new[] { user.FirstName, user.LastName }.Where(s => !string.IsNullOrWhiteSpace(s)));
            return string.IsNullOrWhiteSpace(fullName) ? user.Username : $"{fullName} ({user.Username})";
        }
    }
}
