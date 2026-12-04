using BlazorBootstrap;
using Blazored.Modal.Services;
using Blazored.SessionStorage;
using Common.Constants;
using Common.Constants.Jobs;
using Common.Models;
using Common.Pagination;
using Common.Services.Jobs.Http;
using Common.UI;
using MealPlanner.UI.Web.Services;
using MealPlanner.UI.Web.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using RecipeBook.Services.Http;
using RecipeBook.Shared.Constants;
using RecipeBook.Shared.Models;

namespace MealPlanner.UI.Web.Pages.RecipeBooks
{
    [Authorize]
    public partial class ProductsOverview : IAsyncDisposable
    {
        private const string ProductCategoryFilterIdStorageKey = "ProductCategoryFilterId";
        private const string NameFilterStorageKey = "ProductNameFilter";
        private const string NameFilterOperatorStorageKey = "ProductNameFilterOperator";

        private ConfirmDialog _dialog = default!;
        private GridTemplate<ProductModel>? _productsGrid;
        private string _tableGridClass = CssClasses.GridTemplateEmptyHorizontalClass;
        private BlazorBootstrap.SortDirection _nameSortDirection = BlazorBootstrap.SortDirection.Ascending;
        private int _gridKey = 0;
        private bool _firstLoad = true;
        private bool _categoryFilterCorrectionApplied;
        private int _pageBeforeFilter = 1;
        private string _lastFiltersKey = "";
        private int _pageSize = 20;
        private bool _isSharingAll;
        private int _shareAllPercent;
        private IJobProgressClient? _shareProgressClient;
        private BlazorBootstrap.FilterOperator _nameFilterOperator = BlazorBootstrap.FilterOperator.Contains;
        private CancellationTokenSource? _nameFilterDebounceCts;

        [CascadingParameter(Name = "MessageComponent")]
        private IMessageComponent? MessageComponent { get; set; }

        [CascadingParameter]
        private IModalService? ModalService { get; set; }

        [Inject]
        public IProductService ProductService { get; set; } = default!;

        [Inject]
        public IProductCategoryService ProductCategoryService { get; set; } = default!;

        [Inject]
        public NavigationManager NavigationManager { get; set; } = default!;

        [Inject]
        public ISessionStorageService SessionStorage { get; set; } = default!;

        [Inject]
        public IServiceProvider ServiceProvider { get; set; } = default!;

        public PagedList<ProductCategoryModel>? ProductCategories { get; set; }

        public string? ProductCategoryFilterId { get; set; }

        public string? NameFilter { get; set; }

        protected override async Task OnInitializedAsync()
        {
            var queryParameters = new QueryParameters<ProductCategoryModel>
            {
                Filters = [],
                Sorting =
                [
                    new SortingModel
                    {
                        PropertyName = "Name",
                        Direction = Common.Pagination.SortDirection.Ascending
                    }
                ],
                PageSize = int.MaxValue,
                PageNumber = 1
            };

            ProductCategories = await ProductCategoryService.SearchAsync(queryParameters);

            ProductCategoryFilterId = await SessionStorage.GetItemAsync<string>(name: ProductCategoryFilterIdStorageKey);
            NameFilter = await SessionStorage.GetItemAsync<string>(name: NameFilterStorageKey);

            var storedNameFilterOperator = await SessionStorage.GetItemAsync<int?>(name: NameFilterOperatorStorageKey);
            if (storedNameFilterOperator.HasValue)
                _nameFilterOperator = (BlazorBootstrap.FilterOperator)storedNameFilterOperator.Value;
        }

        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender)
            {
                var stored = await SessionStorage.GetItemAsync<QueryParameters<ProductModel>>();
                var nameSort = stored?.Sorting?.FirstOrDefault(s => s.PropertyName == "Name");
                var direction = (BlazorBootstrap.SortDirection)(int)(nameSort?.Direction ?? Common.Pagination.SortDirection.Ascending);

                if (direction != _nameSortDirection)
                {
                    _nameSortDirection = direction;
                    _gridKey++;
                    StateHasChanged();
                }
            }

            if (!_categoryFilterCorrectionApplied && (!string.IsNullOrWhiteSpace(ProductCategoryFilterId) || !string.IsNullOrWhiteSpace(NameFilter)))
            {
                _categoryFilterCorrectionApplied = true;
                _gridKey++;
                StateHasChanged();
            }
        }

        private async Task<GridSettings?> SettingsProviderAsync()
        {
            var qp = await SessionStorage.GetItemAsync<QueryParameters<ProductModel>>();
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
            NavigationManager.NavigateTo("recipebooks/productedit/");
        }

        private void Update(ProductModel item)
        {
            if (item is null)
                return;

            NavigationManager.NavigateTo($"recipebooks/productedit/{item.Id}");
        }

        private async Task DeleteAsync(ProductModel item)
        {
            if (item is null)
                return;

            var options = new ConfirmDialogOptions
            {
                YesButtonText = Resources.ProductsOverview.DialogYesButton,
                YesButtonColor = ButtonColor.Success,
                NoButtonText = Resources.ProductsOverview.DialogNoButton,
                NoButtonColor = ButtonColor.Danger
            };

            var confirmation = await _dialog.ShowAsync(
                title: Resources.ProductsOverview.DeleteDialogTitle,
                message1: Resources.ProductsOverview.DeleteDialogMessage1,
                message2: Resources.ProductsOverview.DeleteDialogMessage2,
                confirmDialogOptions: options);

            if (!confirmation)
                return;

            await DeleteCoreAsync(item);
        }

        private async Task DeleteCoreAsync(ProductModel item)
        {
            var response = await ProductService.DeleteAsync(item.Id);
            if (response is null)
            {
                await ShowErrorAsync(Resources.ProductsOverview.DeleteFailedMessage);
                return;
            }

            if (!response.Succeeded)
            {
                await ShowErrorAsync(response.Message ?? Resources.ProductsOverview.DeleteFailed);
                return;
            }

            await ShowInfoAsync(Resources.ProductsOverview.DeleteSucceeded);

            if (_productsGrid is not null)
                await _productsGrid.RefreshDataAsync();
        }

        private async Task OnProductCategoryChangedAsync(ChangeEventArgs e)
        {
            await SessionStorage.SetItemAsync(ProductCategoryFilterId, name: ProductCategoryFilterIdStorageKey);

            var stored = await SessionStorage.GetItemAsync<QueryParameters<ProductModel>>();
            var resetParameters = new QueryParameters<ProductModel>
            {
                Filters = stored?.Filters,
                Sorting = stored?.Sorting ?? [],
                PageNumber = 1,
                PageSize = _pageSize
            };
            await SessionStorage.SetItemAsync(resetParameters);

            _gridKey++;
            StateHasChanged();
        }

        private async Task OnNameFilterChangedAsync(FilterEventArgs e)
        {
            var filterChanged = NameFilter != e.Text || _nameFilterOperator != e.FilterOperator;

            NameFilter = e.Text;
            _nameFilterOperator = e.FilterOperator;

            await SessionStorage.SetItemAsync(NameFilter, name: NameFilterStorageKey);
            await SessionStorage.SetItemAsync((int)_nameFilterOperator, name: NameFilterOperatorStorageKey);

            if (!filterChanged || _productsGrid is null)
                return;

            _nameFilterDebounceCts?.Cancel();
            _nameFilterDebounceCts?.Dispose();
            var cts = new CancellationTokenSource();
            _nameFilterDebounceCts = cts;

            try
            {
                await Task.Delay(300, cts.Token);
            }
            catch (TaskCanceledException)
            {
                return;
            }

            await _productsGrid.ResetPageNumberAsync();
        }

        private async Task<GridDataProviderResult<ProductModel>> DataProviderAsync(
            GridDataProviderRequest<ProductModel> request)
        {
            if (request.PageSize > 0)
                _pageSize = request.PageSize;

            var filtersKey = GetFiltersKey(request.Filters);
            var filterCleared = !_firstLoad && _lastFiltersKey != "" && filtersKey == "";
            var filterApplied = !_firstLoad && _lastFiltersKey == "" && filtersKey != "";

            if (filterCleared)
            {
                var restoreParameters = new QueryParameters<ProductModel>
                {
                    Filters = [],
                    Sorting = request.Sorting?
                        .Select(s => new SortingModel { PropertyName = s.SortString, Direction = (Common.Pagination.SortDirection)(int)s.SortDirection })
                        .ToList() ?? [],
                    PageNumber = _pageBeforeFilter,
                    PageSize = _pageSize
                };
                await SessionStorage.SetItemAsync(restoreParameters);
                _lastFiltersKey = filtersKey;
                _firstLoad = true;
                _gridKey++;
                StateHasChanged();
                return new GridDataProviderResult<ProductModel> { Data = [], TotalCount = 0 };
            }

            if (filterApplied)
            {
                var resetParameters = new QueryParameters<ProductModel>
                {
                    Filters = request.Filters?
                        .Select(f => new Common.Pagination.FilterItem(f.PropertyName, f.Value, (Common.Pagination.FilterOperator)(int)f.Operator, f.StringComparison))
                        .ToList(),
                    Sorting = request.Sorting?
                        .Select(s => new SortingModel { PropertyName = s.SortString, Direction = (Common.Pagination.SortDirection)(int)s.SortDirection })
                        .ToList() ?? [],
                    PageNumber = 1,
                    PageSize = _pageSize
                };
                await SessionStorage.SetItemAsync(resetParameters);
            }

            _lastFiltersKey = filtersKey;

            if (filtersKey == "")
                _pageBeforeFilter = request.PageNumber;

            var filters = request.Filters?
                .Select(f => new Common.Pagination.FilterItem(f.PropertyName, f.Value, (Common.Pagination.FilterOperator)(int)f.Operator, f.StringComparison))
                .ToList() ?? [];

            AddCustomFilters(filters);

            var queryParameters = new QueryParameters<ProductModel>
            {
                Filters = filters,
                Sorting = request.Sorting?
                    .Select(s => new SortingModel { PropertyName = s.SortString, Direction = (Common.Pagination.SortDirection)(int)s.SortDirection })
                    .ToList() ?? [],
                PageNumber = request.PageNumber,
                PageSize = request.PageSize
            };

            var isFirstLoad = _firstLoad;
            _firstLoad = false;

            var result = await ProductService.SearchAsync(queryParameters)
                         ?? new PagedList<ProductModel>([], new Metadata());

            var items = result.Items ?? [];

            if (!isFirstLoad)
            {
                var sessionParameters = new QueryParameters<ProductModel>
                {
                    Filters = request.Filters?
                        .Select(f => new Common.Pagination.FilterItem(f.PropertyName, f.Value, (Common.Pagination.FilterOperator)(int)f.Operator, f.StringComparison))
                        .ToList(),
                    Sorting = queryParameters.Sorting,
                    PageNumber = request.PageNumber,
                    PageSize = _pageSize
                };
                await SessionStorage.SetItemAsync(sessionParameters);
            }

            _tableGridClass = items.Count == 0
                ? CssClasses.GridTemplateEmptyHorizontalClass
                : CssClasses.GridTemplateWithItemsHorizontalClass;

            StateHasChanged();
            return new GridDataProviderResult<ProductModel>
            {
                Data = items,
                TotalCount = result.Metadata?.TotalCount ?? 0
            };
        }

        private void AddCustomFilters(List<Common.Pagination.FilterItem> filters)
        {
            if (!string.IsNullOrWhiteSpace(ProductCategoryFilterId))
                filters.Add(new Common.Pagination.FilterItem("ProductCategoryId", ProductCategoryFilterId, Common.Pagination.FilterOperator.Equals, StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(NameFilter))
                filters.Add(new Common.Pagination.FilterItem("Name", NameFilter, (Common.Pagination.FilterOperator)(int)_nameFilterOperator, StringComparison.OrdinalIgnoreCase));
        }

        private string GetFiltersKey(IEnumerable<BlazorBootstrap.FilterItem>? filters)
        {
            if (filters == null) return "";
            return string.Join("|", filters
                .Where(f => !string.IsNullOrEmpty(f.Value))
                .OrderBy(f => f.PropertyName)
                .Select(f => $"{f.PropertyName}={f.Operator}:{f.Value}"));
        }

        private async Task ShareAllAsync()
        {
            var modal = ModalService?.Show<ProductShareUserSelection>(Resources.ProductsOverview.ShareAllModalTitle);
            if (modal is null)
                return;

            var result = await modal.Result;
            if (!result.Confirmed || result.Data is not string targetUserId || string.IsNullOrWhiteSpace(targetUserId))
                return;

            var filters = await GetCurrentFiltersAsync();

            var response = await ProductService.ShareAllAsync(targetUserId, filters);
            if (response is null)
            {
                await ShowErrorAsync(Resources.ProductsOverview.ShareAllFailedMessage);
                return;
            }

            if (!response.Succeeded || response.JobId is null)
            {
                await ShowErrorAsync(response.Message ?? Resources.ProductsOverview.ShareAllFailed);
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

            await _shareProgressClient.ConnectAsync(jobId, ApiConfigNames.RecipeBook);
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
                await ShowInfoAsync(Resources.ProductsOverview.ShareAllSucceeded);
            }
            else
            {
                await ShowErrorAsync(status.ErrorMessage ?? Resources.ProductsOverview.ShareAllFailed);
            }

            if (_productsGrid is not null)
                await _productsGrid.RefreshDataAsync();

            StateHasChanged();
        }

        public async ValueTask DisposeAsync()
        {
            _nameFilterDebounceCts?.Cancel();
            _nameFilterDebounceCts?.Dispose();

            if (_shareProgressClient is not null)
            {
                _shareProgressClient.ProgressReceived -= OnShareProgressReceived;
                await _shareProgressClient.DisposeAsync();
            }
        }

        private async Task<List<Common.Pagination.FilterItem>?> GetCurrentFiltersAsync()
        {
            var stored = await SessionStorage.GetItemAsync<QueryParameters<ProductModel>>();
            var filters = stored?.Filters?.ToList() ?? [];

            AddCustomFilters(filters);

            return filters.Count > 0 ? filters : null;
        }

        private async Task ShowErrorAsync(string message)
            => await MessageComponent!.ShowErrorAsync(message);

        private async Task ShowInfoAsync(string message)
            => await MessageComponent!.ShowInfoAsync(message);
    }
}