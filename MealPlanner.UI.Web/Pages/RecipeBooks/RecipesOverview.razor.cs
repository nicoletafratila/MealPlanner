using BlazorBootstrap;
using Blazored.Modal.Services;
using Blazored.SessionStorage;
using Common.Constants;
using Common.Constants.Jobs;
using Common.Models;
using Common.Pagination;
using Common.Services.Jobs.Http;
using Common.UI;
using MealPlanner.Services.Http;
using MealPlanner.Shared.Models;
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
    public partial class RecipesOverview : IAsyncDisposable
    {
        private const string RecipeCategoryFilterIdStorageKey = "RecipeCategoryFilterId";
        private const string NameFilterStorageKey = "RecipeNameFilter";
        private const string NameFilterOperatorStorageKey = "RecipeNameFilterOperator";

        private ConfirmDialog _dialog = default!;
        private GridTemplate<RecipeModel>? _recipesGrid;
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

        [CascadingParameter(Name = "RefreshCurrentMealPlan")]
        private Func<Task>? RefreshCurrentMealPlan { get; set; }

        [CascadingParameter]
        private IModalService? ModalService { get; set; }

        [Inject]
        public IRecipeService RecipeService { get; set; } = default!;

        [Inject]
        public IMealPlanService MealPlanService { get; set; } = default!;

        [Inject]
        public IRecipeCategoryService RecipeCategoryService { get; set; } = default!;

        [Inject]
        public NavigationManager NavigationManager { get; set; } = default!;

        [Inject]
        public ISessionStorageService SessionStorage { get; set; } = default!;

        [Inject]
        public IServiceProvider ServiceProvider { get; set; } = default!;

        public PagedList<RecipeCategoryModel>? RecipeCategories { get; set; }

        public string? RecipeCategoryFilterId { get; set; }

        public string? NameFilter { get; set; }

        protected override async Task OnInitializedAsync()
        {
            var queryParameters = new QueryParameters<RecipeCategoryModel>
            {
                Filters = [],
                Sorting =
                [
                    new SortingModel
                    {
                        PropertyName = "DisplaySequence",
                        Direction = Common.Pagination.SortDirection.Ascending
                    }
                ],
                PageSize = int.MaxValue,
                PageNumber = 1
            };

            RecipeCategories = await RecipeCategoryService.SearchAsync(queryParameters);

            RecipeCategoryFilterId = await SessionStorage.GetItemAsync<string>(name: RecipeCategoryFilterIdStorageKey);
            NameFilter = await SessionStorage.GetItemAsync<string>(name: NameFilterStorageKey);

            var storedNameFilterOperator = await SessionStorage.GetItemAsync<int?>(name: NameFilterOperatorStorageKey);
            if (storedNameFilterOperator.HasValue)
                _nameFilterOperator = (BlazorBootstrap.FilterOperator)storedNameFilterOperator.Value;
        }

        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender)
            {
                var stored = await SessionStorage.GetItemAsync<QueryParameters<RecipeModel>>();
                var nameSort = stored?.Sorting?.FirstOrDefault(s => s.PropertyName == "Name");
                var direction = (BlazorBootstrap.SortDirection)(int)(nameSort?.Direction ?? Common.Pagination.SortDirection.Ascending);

                if (direction != _nameSortDirection)
                {
                    _nameSortDirection = direction;
                    _gridKey++;
                    StateHasChanged();
                }
            }

            if (!_categoryFilterCorrectionApplied && (!string.IsNullOrWhiteSpace(RecipeCategoryFilterId) || !string.IsNullOrWhiteSpace(NameFilter)))
            {
                _categoryFilterCorrectionApplied = true;
                _gridKey++;
                StateHasChanged();
            }
        }

        private async Task<GridSettings?> SettingsProviderAsync()
        {
            var qp = await SessionStorage.GetItemAsync<QueryParameters<RecipeModel>>();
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
            NavigationManager.NavigateTo("recipebooks/recipeedit/");
        }

        private void Update(RecipeModel item)
        {
            if (item is null)
                return;

            NavigationManager.NavigateTo($"recipebooks/recipeedit/{item.Id}");
        }

        private async Task DeleteAsync(RecipeModel item)
        {
            if (item is null)
                return;

            var options = new ConfirmDialogOptions
            {
                YesButtonText = Resources.RecipesOverview.DialogYesButton,
                YesButtonColor = ButtonColor.Success,
                NoButtonText = Resources.RecipesOverview.DialogNoButton,
                NoButtonColor = ButtonColor.Danger
            };

            var confirmation = await _dialog.ShowAsync(
                title: Resources.RecipesOverview.DeleteDialogTitle,
                message1: Resources.RecipesOverview.DeleteDialogMessage1,
                message2: Resources.RecipesOverview.DeleteDialogMessage2,
                confirmDialogOptions: options);

            if (!confirmation)
                return;

            await DeleteCoreAsync(item);
        }

        private async Task DeleteCoreAsync(RecipeModel item)
        {
            var response = await RecipeService.DeleteAsync(item.Id);
            if (response is null)
            {
                await ShowErrorAsync(Resources.RecipesOverview.DeleteFailedMessage);
                return;
            }

            if (!response.Succeeded)
            {
                await ShowErrorAsync(response.Message ?? Resources.RecipesOverview.DeleteFailed);
                return;
            }

            await ShowInfoAsync(Resources.RecipesOverview.DeleteSucceeded);

            if (_recipesGrid is not null)
                await _recipesGrid.RefreshDataAsync();
        }

        private async Task OnRecipeCategoryChangedAsync(ChangeEventArgs e)
        {
            await SessionStorage.SetItemAsync(RecipeCategoryFilterId, name: RecipeCategoryFilterIdStorageKey);

            var stored = await SessionStorage.GetItemAsync<QueryParameters<RecipeModel>>();
            var resetParameters = new QueryParameters<RecipeModel>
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

            if (!filterChanged || _recipesGrid is null)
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

            await _recipesGrid.ResetPageNumberAsync();
        }

        private async Task<GridDataProviderResult<RecipeModel>> DataProviderAsync(GridDataProviderRequest<RecipeModel> request)
        {
            if (request.PageSize > 0)
                _pageSize = request.PageSize;

            var filtersKey = GetFiltersKey(request.Filters);
            var filterCleared = !_firstLoad && _lastFiltersKey != "" && filtersKey == "";
            var filterApplied = !_firstLoad && _lastFiltersKey == "" && filtersKey != "";

            if (filterCleared)
            {
                var restoreParameters = new QueryParameters<RecipeModel>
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
                return new GridDataProviderResult<RecipeModel> { Data = [], TotalCount = 0 };
            }

            if (filterApplied)
            {
                var resetParameters = new QueryParameters<RecipeModel>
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

            var queryParameters = new QueryParameters<RecipeModel>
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

            var result = await RecipeService.SearchAsync(queryParameters)
                         ?? new PagedList<RecipeModel>([], new Metadata());

            var items = result.Items ?? [];

            if (!isFirstLoad)
            {
                var sessionParameters = new QueryParameters<RecipeModel>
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
            return new GridDataProviderResult<RecipeModel>
            {
                Data = items,
                TotalCount = result.Metadata?.TotalCount ?? 0
            };
        }

        private async Task AddToMealPlanAsync(RecipeModel recipe)
        {
            if (recipe is null)
                return;

            var mealPlan = await MealPlanService.GetCurrentAsync();

            if (mealPlan is null)
            {
                var newPlan = new MealPlanEditModel
                {
                    Name = MealPlanService.GetMenuName(Resources.RecipesOverview.MenuName),
                    Recipes = [recipe]
                };
                var createResponse = await MealPlanService.AddAsync(newPlan);
                if (createResponse is null || !createResponse.Succeeded)
                {
                    await ShowErrorAsync(createResponse?.Message ?? Resources.RecipesOverview.SaveFailedMessage);
                    return;
                }
                if (RefreshCurrentMealPlan is not null)
                    await RefreshCurrentMealPlan();
                await ShowInfoAsync(Resources.RecipesOverview.MealPlanCreatedAndRecipeAdded);
                return;
            }

            var mealPlanToAdd = await MealPlanService.GetEditAsync(mealPlan.Id);
            if (mealPlanToAdd is null)
            {
                await ShowErrorAsync(Resources.RecipesOverview.SaveFailedMessage);
                return;
            }

            mealPlanToAdd.Recipes ??= [];

            mealPlanToAdd.Recipes.Add(recipe);
            mealPlanToAdd.Recipes.SetIndexes();

            var response = await MealPlanService.UpdateAsync(mealPlanToAdd);
            if (response is null || !response.Succeeded)
            {
                await ShowErrorAsync(response?.Message ?? Resources.RecipesOverview.SaveFailedMessage);
                return;
            }

            await ShowInfoAsync(Resources.RecipesOverview.RecipeAdded);
        }

        private async Task ShareAllAsync()
        {
            var modal = ModalService?.Show<RecipeShareUserSelection>(Resources.RecipesOverview.ShareAllModalTitle);
            if (modal is null)
                return;

            var result = await modal.Result;
            if (!result.Confirmed || result.Data is not string targetUserId || string.IsNullOrWhiteSpace(targetUserId))
                return;

            var filters = await GetCurrentFiltersAsync();

            var response = await RecipeService.ShareAllAsync(targetUserId, filters);
            if (response is null)
            {
                await ShowErrorAsync(Resources.RecipesOverview.ShareAllFailedMessage);
                return;
            }

            if (!response.Succeeded || response.JobId is null)
            {
                await ShowErrorAsync(response.Message ?? Resources.RecipesOverview.ShareAllFailed);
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
                await ShowInfoAsync(Resources.RecipesOverview.ShareAllSucceeded);
            }
            else
            {
                await ShowErrorAsync(status.ErrorMessage ?? Resources.RecipesOverview.ShareAllFailed);
            }

            if (_recipesGrid is not null)
                await _recipesGrid.RefreshDataAsync();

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
            var stored = await SessionStorage.GetItemAsync<QueryParameters<RecipeModel>>();
            var filters = stored?.Filters?.ToList() ?? [];

            AddCustomFilters(filters);

            return filters.Count > 0 ? filters : null;
        }

        private void AddCustomFilters(List<Common.Pagination.FilterItem> filters)
        {
            if (!string.IsNullOrWhiteSpace(RecipeCategoryFilterId))
                filters.Add(new Common.Pagination.FilterItem("RecipeCategoryId", RecipeCategoryFilterId, Common.Pagination.FilterOperator.Equals, StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(NameFilter))
                filters.Add(new Common.Pagination.FilterItem("Name", NameFilter, (Common.Pagination.FilterOperator)(int)_nameFilterOperator, StringComparison.OrdinalIgnoreCase));
        }

        private async Task ShowErrorAsync(string message)
            => await MessageComponent!.ShowErrorAsync(message);

        private async Task ShowInfoAsync(string message)
            => await MessageComponent!.ShowInfoAsync(message);

        private string GetFiltersKey(IEnumerable<BlazorBootstrap.FilterItem>? filters)
        {
            if (filters == null) return "";
            return string.Join("|", filters
                .Where(f => !string.IsNullOrEmpty(f.Value))
                .OrderBy(f => f.PropertyName)
                .Select(f => $"{f.PropertyName}={f.Operator}:{f.Value}"));
        }
    }
}