using Common.Constants.Units;
using CommunityToolkit.Maui.Extensions;
using MealPlanner.UI.Mobile.ViewModels.RecipeBook;
using MealPlanner.UI.Mobile.Views.Controls;

namespace MealPlanner.UI.Mobile.Pages.RecipeBook
{
    public partial class UnitsOverviewPage : ContentPage
    {
        private readonly UnitsOverviewViewModel _vm;

        public UnitsOverviewPage(UnitsOverviewViewModel viewModel)
        {
            InitializeComponent();
            BindingContext = _vm = viewModel;
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            _vm.LoadCommand.Execute(null);
        }

        private async void OnSelectUnitTypeTapped(object? sender, TappedEventArgs e)
        {
            var items = Enum.GetValues<UnitType>().Select(t => new SelectorItem(t, t.ToString())).ToList();
            var popup = new SelectorPopup(
                items,
                RecipeBook.Resources.UnitsOverviewPage.AllTypesTitle,
                RecipeBook.Resources.UnitsOverviewPage.PlaceholderSearchTypes,
                RecipeBook.Resources.UnitsOverviewPage.EmptyTypesLabel);
            var result = await this.ShowPopupAsync<object>(popup);
            if (!result.WasDismissedByTappingOutsideOfPopup && result.Result is UnitType unitType)
                _vm.SelectedUnitType = unitType;
        }
    }
}
