using MealPlanner.UI.Mobile.ViewModels.RecipeBook;
using RecipeBook.Shared.Models;

namespace MealPlanner.UI.Mobile.Pages.RecipeBook
{
    public partial class RecipeCategoriesOverviewPage : ContentPage
    {
        private readonly RecipeCategoriesViewModel _vm;

        public RecipeCategoriesOverviewPage(RecipeCategoriesViewModel viewModel)
        {
            InitializeComponent();
            BindingContext = _vm = viewModel;
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            _vm.LoadCommand.Execute(null);
        }

        private async void OnReorderMenuTapped(object? sender, EventArgs e)
        {
            if (sender is not Button { CommandParameter: RecipeCategoryModel category }) return;

            var choice = await this.DisplayActionSheetAsync(
                RecipeBook.Resources.RecipeCategoriesOverviewPage.ReorderMenuLabel,
                RecipeBook.Resources.RecipeCategoriesOverviewPage.CancelButton,
                null,
                RecipeBook.Resources.RecipeCategoriesOverviewPage.MoveUpAction,
                RecipeBook.Resources.RecipeCategoriesOverviewPage.MoveDownAction,
                RecipeBook.Resources.RecipeCategoriesOverviewPage.MoveToTopAction,
                RecipeBook.Resources.RecipeCategoriesOverviewPage.MoveToBottomAction);

            if (choice == RecipeBook.Resources.RecipeCategoriesOverviewPage.MoveUpAction)
                _vm.MoveUpCommand.Execute(category);
            else if (choice == RecipeBook.Resources.RecipeCategoriesOverviewPage.MoveDownAction)
                _vm.MoveDownCommand.Execute(category);
            else if (choice == RecipeBook.Resources.RecipeCategoriesOverviewPage.MoveToTopAction)
                _vm.MoveToTopCommand.Execute(category);
            else if (choice == RecipeBook.Resources.RecipeCategoriesOverviewPage.MoveToBottomAction)
                _vm.MoveToBottomCommand.Execute(category);
        }
    }
}
