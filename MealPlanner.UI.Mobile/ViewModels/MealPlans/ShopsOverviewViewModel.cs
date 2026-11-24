using System.Collections.ObjectModel;
using Common.Constants.Jobs;
using Common.Models;
using Common.Pagination;
using Common.Services.Jobs.Http;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Identity.Services.Http;
using Identity.Shared.Models;
using MealPlanner.Services.Http;
using MealPlanner.Shared.Constants;
using MealPlanner.Shared.Models;
using MealPlanner.UI.Mobile.Services;

namespace MealPlanner.UI.Mobile.ViewModels.MealPlans
{
    public partial class ShopsOverviewViewModel(
        IShopService shopService,
        IApplicationUserService applicationUserService,
        ReferenceDataCacheService lookupDataService,
        IServiceProvider serviceProvider) : BaseViewModel
    {
        private const int PageSize = 100;

        [ObservableProperty]
        private ObservableCollection<ShopModel> _shops = [];

        [ObservableProperty]
        private string? _searchText;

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
            IsBusy = true;
            CurrentPage = 1;
            ClearMessages();
            try
            {
                var filters = BuildFilters();
                var result = await shopService.SearchAsync(new QueryParameters<ShopModel> { PageNumber = CurrentPage, PageSize = PageSize, Filters = filters, Sorting = DefaultSorting });
                if (result is not null)
                {
                    Shops = new ObservableCollection<ShopModel>(result.Items);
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
                var result = await shopService.SearchAsync(new QueryParameters<ShopModel> { PageNumber = CurrentPage, PageSize = PageSize, Filters = filters, Sorting = DefaultSorting });
                if (result is not null)
                {
                    foreach (var item in result.Items)
                    {
                        Shops.Add(item);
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
                var result = await shopService.ShareAllAsync(targetUserId, filters);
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

            await _shareProgressClient.ConnectAsync(jobId, ApiConfigNames.MealPlanner);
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
                lookupDataService.InvalidateShops();
                SetSuccess(Pages.MealPlans.Resources.ShopsOverviewPage.ShareAllSucceeded);
            }
            else
            {
                SetError(status.ErrorMessage ?? Pages.MealPlans.Resources.ShopsOverviewPage.ShareAllFailedMessage);
            }
        }

        [RelayCommand]
        private Task AddAsync() => Shell.Current.GoToAsync($"ShopEdit?id={Guid.Empty}");

        [RelayCommand]
        private Task EditAsync(ShopModel s) => Shell.Current.GoToAsync($"ShopEdit?id={s.Id}");

        [RelayCommand(AllowConcurrentExecutions = true)]
        private async Task DeleteAsync(ShopModel s)
        {
            if (IsBusy) return;
            IsBusy = true;
            ClearMessages();
            try
            {
                var result = await shopService.DeleteAsync(s.Id);
                if (result?.Succeeded == true)
                {
                    Shops.Remove(s);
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
