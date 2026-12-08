using System.Collections.ObjectModel;
using Common.Pagination;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RecipeBook.Services.Http;
using RecipeBook.Shared.Models;

namespace MealPlanner.UI.Mobile.ViewModels.RecipeBook
{
    public partial class RecipeCategoriesViewModel(IRecipeCategoryService categoryService) : BaseViewModel
    {
        private const int PageSize = 200;

        [ObservableProperty]
        private ObservableCollection<RecipeCategoryModel> _categories = [];

        [ObservableProperty]
        private string? _searchText;

        [ObservableProperty]
        private int _currentPage = 1;

        [ObservableProperty]
        private bool _hasNextPage;

        [ObservableProperty]
        private bool _isLoadingMore;

        [RelayCommand(AllowConcurrentExecutions = true)]
        private async Task LoadAsync()
        {
            if (IsBusy) return;
            IsBusy = true;
            CurrentPage = 1;
            ClearMessages();
            try
            {
                var filters = BuildFilters();
                var result = await categoryService.SearchAsync(new QueryParameters<RecipeCategoryModel> { PageNumber = CurrentPage, PageSize = PageSize, Filters = filters });
                if (result is not null)
                {
                    Categories = new ObservableCollection<RecipeCategoryModel>(result.Items);
                    HasNextPage = result.Metadata.HasNextPage;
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

        [RelayCommand(AllowConcurrentExecutions = true)]
        private async Task NextPageAsync()
        {
            if (IsLoadingMore || IsBusy || !HasNextPage) return;
            IsLoadingMore = true;
            try
            {
                CurrentPage++;
                var filters = BuildFilters();
                var result = await categoryService.SearchAsync(new QueryParameters<RecipeCategoryModel> { PageNumber = CurrentPage, PageSize = PageSize, Filters = filters });
                if (result is not null)
                {
                    foreach (var item in result.Items)
                    {
                        Categories.Add(item);
                    }
                    HasNextPage = result.Metadata.HasNextPage;
                }
            }
            finally
            {
                IsLoadingMore = false;
            }
        }

        private FilterItem[]? BuildFilters() =>
            string.IsNullOrWhiteSpace(SearchText) ? null : [new FilterItem("Name", SearchText, FilterOperator.Contains, StringComparison.OrdinalIgnoreCase)];

        [RelayCommand]
        private Task AddAsync() => Shell.Current.GoToAsync($"RecipeCategoryEdit?id={Guid.Empty}");

        [RelayCommand]
        private Task EditAsync(RecipeCategoryModel cat) => Shell.Current.GoToAsync($"RecipeCategoryEdit?id={cat.Id}");

        [RelayCommand(AllowConcurrentExecutions = true)]
        private async Task MoveUpAsync(RecipeCategoryModel cat)
        {
            var index = Categories.IndexOf(cat);
            if (index <= 0) return;
            await ReorderAsync(list =>
            {
                list.RemoveAt(index);
                list.Insert(index - 1, cat);
            });
        }

        [RelayCommand(AllowConcurrentExecutions = true)]
        private async Task MoveDownAsync(RecipeCategoryModel cat)
        {
            var index = Categories.IndexOf(cat);
            if (index < 0 || index >= Categories.Count - 1) return;
            await ReorderAsync(list =>
            {
                list.RemoveAt(index);
                list.Insert(index + 1, cat);
            });
        }

        [RelayCommand(AllowConcurrentExecutions = true)]
        private async Task MoveToTopAsync(RecipeCategoryModel cat)
        {
            var index = Categories.IndexOf(cat);
            if (index <= 0) return;
            await ReorderAsync(list =>
            {
                list.Remove(cat);
                list.Insert(0, cat);
            });
        }

        [RelayCommand(AllowConcurrentExecutions = true)]
        private async Task MoveToBottomAsync(RecipeCategoryModel cat)
        {
            var index = Categories.IndexOf(cat);
            if (index < 0 || index >= Categories.Count - 1) return;
            await ReorderAsync(list =>
            {
                list.Remove(cat);
                list.Add(cat);
            });
        }

        private async Task ReorderAsync(Action<IList<RecipeCategoryModel>> reorder)
        {
            if (IsBusy) return;
            var list = Categories.ToList();
            reorder(list);
            for (var i = 0; i < list.Count; i++)
                list[i].DisplaySequence = i + 1;
            Categories = new ObservableCollection<RecipeCategoryModel>(list);

            IsBusy = true;
            ClearMessages();
            try
            {
                var result = await categoryService.UpdateAsync(list);
                if (result?.Succeeded != true)
                    SetError(result?.Message);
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
        private async Task DeleteAsync(RecipeCategoryModel cat)
        {
            if (IsBusy) return;
            IsBusy = true;
            ClearMessages();
            try
            {
                var result = await categoryService.DeleteAsync(cat.Id);
                if (result?.Succeeded == true) Categories.Remove(cat);
                else SetError(result?.Message);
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
