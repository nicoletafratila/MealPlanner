using BlazorBootstrap;
using Blazored.Modal.Services;
using Blazored.SessionStorage;
using Common.Constants;
using Common.Pagination;
using Common.Services.Jobs.Http;
using Common.Constants.Jobs;
using Common.UI;
using MealPlanner.Services.Http;
using MealPlanner.Shared.Constants;
using MealPlanner.Shared.Models;
using MealPlanner.UI.Web.Pages.RecipeBooks;
using MealPlanner.UI.Web.Services;
using MealPlanner.UI.Web.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Common.Models;

namespace MealPlanner.UI.Web.Pages.MealPlans
{
    [Authorize]
    public partial class ShopsOverview : IAsyncDisposable
    {
        private ConfirmDialog _dialog = default!;
        private GridTemplate<ShopModel>? _shopsGrid;
        private string _tableGridClass = CssClasses.GridTemplateEmptyClass + " grid-additional-columns";
        private BlazorBootstrap.SortDirection _nameSortDirection = BlazorBootstrap.SortDirection.Ascending;
        private int _gridKey = 0;
        private bool _firstLoad = true;
        private bool _isSharingAll;
        private int _shareAllPercent;
        private IJobProgressClient? _shareProgressClient;

        [CascadingParameter(Name = "MessageComponent")]
        private IMessageComponent? MessageComponent { get; set; }

        [CascadingParameter]
        private IModalService? ModalService { get; set; }

        [Inject]
        public IShopService ShopService { get; set; } = default!;

        [Inject]
        public NavigationManager NavigationManager { get; set; } = default!;

        [Inject]
        public ISessionStorageService SessionStorage { get; set; } = default!;

        [Inject]
        public IServiceProvider ServiceProvider { get; set; } = default!;

        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (!firstRender) return;

            var stored = await SessionStorage.GetItemAsync<QueryParameters<ShopModel>>();
            var nameSort = stored?.Sorting?.FirstOrDefault(s => s.PropertyName == "Name");
            var direction = (BlazorBootstrap.SortDirection)(int)(nameSort?.Direction ?? Common.Pagination.SortDirection.Ascending);

            if (direction != _nameSortDirection)
            {
                _nameSortDirection = direction;
                _gridKey++;
                StateHasChanged();
            }
        }

        private async Task<GridSettings?> SettingsProviderAsync()
        {
            var qp = await SessionStorage.GetItemAsync<QueryParameters<ShopModel>>();
            if (qp is null)
                return null;

            return new GridSettings
            {
                PageNumber = qp.PageNumber,
                PageSize = qp.PageSize,
                Filters = qp.Filters?
                    .Select(f => new BlazorBootstrap.FilterItem(f.PropertyName, f.Value?.ToString() ?? string.Empty, (BlazorBootstrap.FilterOperator)(int)f.Operator, f.StringComparison))
                    .ToList()
            };
        }

        private void New()
        {
            NavigationManager.NavigateTo("mealplans/shopedit/");
        }

        private void Update(ShopModel item)
        {
            if (item is null)
                return;

            NavigationManager.NavigateTo($"mealplans/shopedit/{item.Id}");
        }

        private async Task DeleteAsync(ShopModel item)
        {
            if (item is null)
                return;

            var options = new ConfirmDialogOptions
            {
                YesButtonText = Resources.ShopsOverview.DialogYesButton,
                YesButtonColor = ButtonColor.Success,
                NoButtonText = Resources.ShopsOverview.DialogNoButton,
                NoButtonColor = ButtonColor.Danger
            };

            var confirmation = await _dialog.ShowAsync(
                title: Resources.ShopsOverview.DeleteDialogTitle,
                message1: Resources.ShopsOverview.DeleteDialogMessage1,
                message2: Resources.ShopsOverview.DeleteDialogMessage2,
                confirmDialogOptions: options);

            if (!confirmation)
                return;

            await DeleteCoreAsync(item);
        }

        private async Task DeleteCoreAsync(ShopModel item)
        {
            var response = await ShopService.DeleteAsync(item.Id);
            if (response is null)
            {
                await ShowErrorAsync(Resources.ShopsOverview.DeleteFailedMessage);
                return;
            }

            if (!response.Succeeded)
            {
                await ShowErrorAsync(response.Message ?? Resources.ShopsOverview.DeleteFailed);
                return;
            }

            await ShowInfoAsync(Resources.ShopsOverview.DeleteSucceeded);

            if (_shopsGrid is not null)
                await _shopsGrid.RefreshDataAsync();
        }

        private async Task ShareAllAsync()
        {
            var modal = ModalService?.Show<RecipeShareUserSelection>(Resources.ShopsOverview.ShareAllModalTitle);
            if (modal is null)
                return;

            var result = await modal.Result;
            if (!result.Confirmed || result.Data is not string targetUserId || string.IsNullOrWhiteSpace(targetUserId))
                return;

            var filters = await GetCurrentFiltersAsync();

            var response = await ShopService.ShareAllAsync(targetUserId, filters);
            if (response is null)
            {
                await ShowErrorAsync(Resources.ShopsOverview.ShareAllFailedMessage);
                return;
            }

            if (!response.Succeeded || response.JobId is null)
            {
                await ShowErrorAsync(response.Message ?? Resources.ShopsOverview.ShareAllFailed);
                return;
            }

            await StartTrackingJobAsync(response.JobId.Value);
        }

        private async Task StartTrackingJobAsync(Guid jobId)
        {
            _isSharingAll = true;
            _shareAllPercent = 0;
            StateHasChanged();

            _shareProgressClient = ServiceProvider.GetRequiredService<IJobProgressClient>();
            _shareProgressClient.ProgressReceived += OnShareProgressReceived;

            await _shareProgressClient.ConnectAsync(jobId, ApiConfigNames.MealPlanner);
        }

        private void OnShareProgressReceived(JobStatusModel status)
        {
            _ = InvokeAsync(async () =>
            {
                _shareAllPercent = status.PercentComplete;

                if (status.Status is JobStatus.Completed or JobStatus.Failed)
                {
                    await StopTrackingJobAsync(status);
                    return;
                }

                StateHasChanged();
            });
        }

        private async Task StopTrackingJobAsync(JobStatusModel status)
        {
            _isSharingAll = false;

            if (_shareProgressClient is not null)
            {
                _shareProgressClient.ProgressReceived -= OnShareProgressReceived;
                await _shareProgressClient.DisposeAsync();
                _shareProgressClient = null;
            }

            if (status.Status == JobStatus.Completed)
            {
                await ShowInfoAsync(Resources.ShopsOverview.ShareAllSucceeded);
            }
            else
            {
                await ShowErrorAsync(status.ErrorMessage ?? Resources.ShopsOverview.ShareAllFailed);
            }

            if (_shopsGrid is not null)
                await _shopsGrid.RefreshDataAsync();

            StateHasChanged();
        }

        public async ValueTask DisposeAsync()
        {
            if (_shareProgressClient is not null)
            {
                _shareProgressClient.ProgressReceived -= OnShareProgressReceived;
                await _shareProgressClient.DisposeAsync();
            }
        }

        private async Task<List<Common.Pagination.FilterItem>?> GetCurrentFiltersAsync()
        {
            var stored = await SessionStorage.GetItemAsync<QueryParameters<ShopModel>>();
            var filters = stored?.Filters?.ToList() ?? [];

            return filters.Count > 0 ? filters : null;
        }

        private async Task<GridDataProviderResult<ShopModel>> DataProviderAsync(
            GridDataProviderRequest<ShopModel> request)
        {
            var queryParameters = new QueryParameters<ShopModel>
            {
                Filters = request.Filters?
                    .Select(f => new Common.Pagination.FilterItem(f.PropertyName, f.Value, (Common.Pagination.FilterOperator)(int)f.Operator, f.StringComparison))
                    .ToList(),
                Sorting = request.Sorting?
                    .Select(s => new SortingModel { PropertyName = s.SortString, Direction = (Common.Pagination.SortDirection)(int)s.SortDirection })
                    .ToList() ?? [],
                PageNumber = request.PageNumber,
                PageSize = request.PageSize,
            };

            var isFirstLoad = _firstLoad;
            _firstLoad = false;

            var result = await ShopService.SearchAsync(queryParameters)
                         ?? new PagedList<ShopModel>([], new Metadata());

            var items = result.Items ?? [];

            if (!isFirstLoad)
                await SessionStorage.SetItemAsync(queryParameters);

            _tableGridClass = (items.Count == 0
                ? CssClasses.GridTemplateEmptyClass
                : CssClasses.GridTemplateWithItemsClass) + " grid-additional-columns";

            StateHasChanged();

            return new GridDataProviderResult<ShopModel>
            {
                Data = items,
                TotalCount = result.Metadata?.TotalCount ?? 0
            };
        }

        private async Task ShowErrorAsync(string message)
            => await MessageComponent!.ShowErrorAsync(message);

        private async Task ShowInfoAsync(string message)
            => await MessageComponent!.ShowInfoAsync(message);
    }
}