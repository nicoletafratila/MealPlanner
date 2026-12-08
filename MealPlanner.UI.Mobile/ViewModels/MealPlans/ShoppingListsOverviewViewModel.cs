using System.Collections.ObjectModel;
using Common.Pagination;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MealPlanner.Services.Http;
using MealPlanner.Shared.Models;
using MealPlanner.UI.Mobile.Extensions;
using MealPlanner.UI.Mobile.Pages.MealPlans.Resources;

namespace MealPlanner.UI.Mobile.ViewModels.MealPlans
{
    public partial class ShoppingListsOverviewViewModel(IShoppingListService shoppingListService) : BaseViewModel
    {
        private static readonly List<SortingModel> CreatedAtDescendingSorting =
            [new SortingModel { PropertyName = "CreatedAt", Direction = SortDirection.Descending }];

        [ObservableProperty]
        private ObservableCollection<ShoppingListModel> _shoppingLists = [];

        [ObservableProperty]
        private string? _searchText;

        [ObservableProperty]
        private DateTime? _createdAfterFilter;

        [ObservableProperty]
        private DateTime _createdAfterPickerDate = DateTime.Today;

        [RelayCommand(AllowConcurrentExecutions = true)]
        private async Task LoadAsync()
        {
            if (IsBusy) return;
            IsBusy = true;
            ClearMessages();
            try
            {
                var filters = BuildFilters();
                var result = await shoppingListService.SearchAsync(new QueryParameters<ShoppingListModel> { Filters = filters.Count > 0 ? filters : null, Sorting = CreatedAtDescendingSorting });
                if (result is not null)
                {
                    ShoppingLists.Replace(result.Items);
                }
            }
            catch (Exception ex)
            {
                SetError(ex.Message);
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand(AllowConcurrentExecutions = true)]
        private async Task SearchAsync() => await LoadAsync();

        partial void OnSearchTextChanged(string? value) => DebounceSearch(SearchCommand, value);

        partial void OnCreatedAfterPickerDateChanged(DateTime value)
        {
            CreatedAfterFilter = value.Date;
            SearchCommand.Execute(null);
        }

        [RelayCommand]
        private void ClearCreatedAfterFilter()
        {
            CreatedAfterFilter = null;
            SearchCommand.Execute(null);
        }

        private List<FilterItem> BuildFilters()
        {
            var filters = new List<FilterItem>();
            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                filters.Add(new FilterItem("Name", SearchText, FilterOperator.Contains, StringComparison.OrdinalIgnoreCase));
            }
            if (CreatedAfterFilter.HasValue)
            {
                filters.Add(new FilterItem("CreatedAt", CreatedAfterFilter.Value.Date, FilterOperator.GreaterThanOrEquals));
            }
            return filters;
        }

        [RelayCommand]
        private Task AddAsync() => Shell.Current.GoToAsync($"ShoppingListEdit?id={Guid.Empty}");

        [RelayCommand]
        private Task EditAsync(ShoppingListModel sl) => Shell.Current.GoToAsync($"ShoppingListEdit?id={sl.Id}");

        [RelayCommand(AllowConcurrentExecutions = true)]
        private async Task ExportAsync(ShoppingListModel sl)
        {
            if (IsBusy) return;
            IsBusy = true;
            ClearMessages();
            try
            {
                var data = await shoppingListService.GetEditAsync(sl.Id);
                var text = data?.Products is { Count: > 0 }
                    ? string.Join(Environment.NewLine, data.Products.Select(p => $"{p.Product?.Name} - {p.Quantity} {p.Unit?.Name}"))
                    : string.Empty;

                await Clipboard.SetTextAsync(text);
                await Shell.Current.DisplayAlertAsync(
                    ShoppingListsOverviewPage.ExportedTitle,
                    ShoppingListsOverviewPage.ExportedMessage,
                    ShoppingListsOverviewPage.OkButton);
            }
            catch (Exception ex)
            {
                SetError(ex.Message);
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand(AllowConcurrentExecutions = true)]
        private async Task DeleteAsync(ShoppingListModel sl)
        {
            if (IsBusy) return;
            IsBusy = true;
            ClearMessages();
            try
            {
                var result = await shoppingListService.DeleteAsync(sl.Id);
                if (result?.Succeeded == true)
                {
                    ShoppingLists.Remove(sl);
                }
                else
                {
                    SetError(result?.Message);
                }
            }
            catch (Exception ex)
            {
                SetError(ex.Message);
            }
            finally
            {
                IsBusy = false;
            }
        }
    }
}
