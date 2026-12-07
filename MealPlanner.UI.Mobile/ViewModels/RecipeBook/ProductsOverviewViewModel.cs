using System.Collections.ObjectModel;
using Common.Constants.Jobs;
using Common.Models;
using Common.Pagination;
using Common.Services.Jobs.Http;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Identity.Services.Http;
using Identity.Shared.Models;
using MealPlanner.UI.Mobile.Pages.RecipeBook.Resources;
using MealPlanner.UI.Mobile.Services;
using RecipeBook.Services.Http;
using RecipeBook.Shared.Constants;
using RecipeBook.Shared.Models;

namespace MealPlanner.UI.Mobile.ViewModels.RecipeBook
{
    public partial class ProductsOverviewViewModel(
        IProductService productService,
        ReferenceDataCacheService lookupDataService,
        IApplicationUserService applicationUserService,
        IServiceProvider serviceProvider) : BaseViewModel
    {
        [ObservableProperty]
        private ObservableCollection<ProductModel> _products = [];

        [ObservableProperty]
        private ObservableCollection<ProductCategoryModel> _categories = [];

        [ObservableProperty]
        private string? _searchText;

        [ObservableProperty]
        private ProductCategoryModel? _selectedCategory;

        [ObservableProperty]
        private int _currentPage = 1;

        [ObservableProperty]
        private bool _hasNextPage;

        [ObservableProperty]
        private bool _isLoadingMore;

        [ObservableProperty]
        private bool _isSharingAll;

        [ObservableProperty]
        private int _shareAllPercent;

        private IJobProgressClient? _shareProgressClient;

        [RelayCommand(AllowConcurrentExecutions = true)]
        private async Task LoadAsync()
        {
            if (IsBusy) return;
            IsBusy = true; CurrentPage = 1; ClearMessages();
            try
            {
                var filters = BuildFilters();
                var productsTask = productService.SearchAsync(new QueryParameters<ProductModel> { PageNumber = CurrentPage, PageSize = 20, Filters = filters, Sorting = DefaultSorting });
                await Task.WhenAll(lookupDataService.EnsureLoadedAsync(), productsTask);

                var allCategories = new List<ProductCategoryModel> { new() { Id = Guid.Empty, Name = ProductsOverviewPage.AllCategoriesTitle } };
                allCategories.AddRange(lookupDataService.ProductCategories);
                Categories = new ObservableCollection<ProductCategoryModel>(allCategories);

                if (await productsTask is { } result)
                {
                    Products = new ObservableCollection<ProductModel>(result.Items);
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

        [RelayCommand]
        private void ClearCategory() => SelectedCategory = null;

        partial void OnSelectedCategoryChanged(ProductCategoryModel? value) =>
          SearchCommand.Execute(null);

        [RelayCommand(AllowConcurrentExecutions = true)]
        private async Task NextPageAsync()
        {
            if (IsLoadingMore || IsBusy || !HasNextPage) return;
            IsLoadingMore = true;
            try
            {
                CurrentPage++;
                await AppendPageAsync();
            }
            finally
            {
                IsLoadingMore = false;
            }
        }

        private async Task AppendPageAsync()
        {
            var filters = BuildFilters();
            var result = await productService.SearchAsync(new QueryParameters<ProductModel> { PageNumber = CurrentPage, PageSize = 20, Filters = filters, Sorting = DefaultSorting });
            if (result is not null)
            {
                foreach (var item in result.Items)
                {
                    Products.Add(item);
                }
                HasNextPage = result.Metadata.HasNextPage;
            }
        }

        private FilterItem[]? BuildFilters()
        {
            var filters = new List<FilterItem>();
            if (!string.IsNullOrWhiteSpace(SearchText))
                filters.Add(new FilterItem("Name", SearchText, FilterOperator.Contains, StringComparison.OrdinalIgnoreCase));
            if (SelectedCategory is not null && SelectedCategory.Id != Guid.Empty)
                filters.Add(new FilterItem("ProductCategoryId", SelectedCategory.Id.ToString(), FilterOperator.Equals));
            return filters.Count > 0 ? filters.ToArray() : null;
        }

        [RelayCommand]
        private Task AddAsync() => Shell.Current.GoToAsync("ProductEdit?id=0");

        [RelayCommand]
        private Task EditAsync(ProductModel p) => Shell.Current.GoToAsync($"ProductEdit?id={p.Id}");

        [RelayCommand(AllowConcurrentExecutions = true)]
        private async Task DeleteAsync(ProductModel p)
        {
            if (IsBusy) return;
            IsBusy = true;
            ClearMessages();
            try
            {
                var result = await productService.DeleteAsync(p.Id);
                if (result?.Succeeded == true) Products.Remove(p);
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

        public async Task<List<ApplicationUserListModel>> GetShareUsersAsync()
            => (await applicationUserService.ListAsync())?.ToList() ?? [];

        public async Task ShareAllToUserAsync(string targetUserId)
        {
            if (IsBusy || string.IsNullOrWhiteSpace(targetUserId)) return;
            ClearMessages();
            IsBusy = true;
            try
            {
                var filters = BuildFilters();
                var result = await productService.ShareAllAsync(targetUserId, filters);
                if (result?.Succeeded == true && result.JobId is { } jobId)
                {
                    await StartTrackingJobAsync(jobId);
                }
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

        private async Task StartTrackingJobAsync(Guid jobId)
        {
            IsSharingAll = true;
            ShareAllPercent = 0;

            _shareProgressClient = serviceProvider.GetRequiredService<IJobProgressClient>();
            _shareProgressClient.ProgressReceived += OnShareProgressReceived;

            await _shareProgressClient.ConnectAsync(jobId, ApiConfigNames.RecipeBook);
        }

        private void OnShareProgressReceived(JobStatusModel status)
        {
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                ShareAllPercent = status.PercentComplete;

                if (status.Status is JobStatus.Completed or JobStatus.Failed)
                    await StopTrackingJobAsync(status);
            });
        }

        private async Task StopTrackingJobAsync(JobStatusModel status)
        {
            IsSharingAll = false;

            if (_shareProgressClient is not null)
            {
                _shareProgressClient.ProgressReceived -= OnShareProgressReceived;
                await _shareProgressClient.DisposeAsync();
                _shareProgressClient = null;
            }

            if (status.Status == JobStatus.Completed)
            {
                lookupDataService.InvalidateProducts();
                SetSuccess(ProductsOverviewPage.ShareAllSucceeded);
            }
            else
            {
                SetError(status.ErrorMessage ?? ProductsOverviewPage.ShareAllFailedMessage);
            }
        }
    }
}
