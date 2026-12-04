using BlazorBootstrap;
using Blazored.SessionStorage;
using Common.Constants;
using Common.Pagination;
using Common.UI;
using MealPlanner.Services.Http;
using MealPlanner.Shared.Models;
using MealPlanner.UI.Web.Services;
using MealPlanner.UI.Web.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace MealPlanner.UI.Web.Pages.MealPlans
{
    [Authorize]
    public partial class ShoppingListsOverview
    {
        private const string CreatedAfterFilterStorageKey = "ShoppingListsOverviewCreatedAfterFilter";

        private ConfirmDialog _dialog = default!;
        private GridTemplate<ShoppingListModel>? _shoppingListsGrid;
        private string _tableGridClass = CssClasses.GridTemplateEmptyClass + " grid-additional-columns";
        private BlazorBootstrap.SortDirection _createdAtSortDirection = BlazorBootstrap.SortDirection.Descending;
        private int _gridKey = 0;
        private bool _firstLoad = true;
        private bool showCopiedMessage;

        private DateTime? CreatedAfterFilter { get; set; }

        private string CreatedAtSortIconClass => _createdAtSortDirection switch
        {
            BlazorBootstrap.SortDirection.Ascending => "bi bi-sort-alpha-down",
            BlazorBootstrap.SortDirection.Descending => "bi bi-sort-alpha-down-alt",
            _ => "bi bi-arrow-down-up"
        };

        [CascadingParameter(Name = "MessageComponent")]
        private IMessageComponent? MessageComponent { get; set; }

        [Inject]
        public IShoppingListService ShoppingListService { get; set; } = default!;

        [Inject]
        public NavigationManager NavigationManager { get; set; } = default!;

        [Inject]
        public ISessionStorageService SessionStorage { get; set; } = default!;

        [Inject]
        public IJSRuntime JS { get; set; } = default!;

        protected override async Task OnInitializedAsync()
        {
            CreatedAfterFilter = await SessionStorage.GetItemAsync<DateTime?>(name: CreatedAfterFilterStorageKey);
        }

        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (!firstRender) return;

            var stored = await SessionStorage.GetItemAsync<QueryParameters<ShoppingListModel>>();
            var createdAtSort = stored?.Sorting?.FirstOrDefault(s => s.PropertyName == "CreatedAt");
            var direction = (BlazorBootstrap.SortDirection)(int)(createdAtSort?.Direction ?? Common.Pagination.SortDirection.Descending);

            var sortChanged = direction != _createdAtSortDirection;
            if (sortChanged)
                _createdAtSortDirection = direction;

            if (sortChanged || CreatedAfterFilter.HasValue)
            {
                _gridKey++;
                StateHasChanged();
            }
        }

        private async Task OnCreatedAtSortClickedAsync()
        {
            _createdAtSortDirection = _createdAtSortDirection switch
            {
                BlazorBootstrap.SortDirection.Ascending => BlazorBootstrap.SortDirection.Descending,
                BlazorBootstrap.SortDirection.Descending => BlazorBootstrap.SortDirection.None,
                _ => BlazorBootstrap.SortDirection.Ascending
            };

            var stored = await SessionStorage.GetItemAsync<QueryParameters<ShoppingListModel>>();
            var resetParameters = new QueryParameters<ShoppingListModel>
            {
                Filters = stored?.Filters,
                Sorting = [new SortingModel { PropertyName = "CreatedAt", Direction = (Common.Pagination.SortDirection)(int)_createdAtSortDirection }],
                PageNumber = 1,
                PageSize = stored?.PageSize ?? new QueryParameters<ShoppingListModel>().PageSize
            };
            await SessionStorage.SetItemAsync(resetParameters);

            _gridKey++;
        }

        private async Task OnCreatedAfterDateChangedAsync(ChangeEventArgs e)
        {
            CreatedAfterFilter = DateTime.TryParse(e.Value?.ToString(), out var date) ? date : null;
            await OnCreatedAfterFilterChangedAsync();
        }

        private async Task OnCreatedAfterFilterChangedAsync()
        {
            await SessionStorage.SetItemAsync(CreatedAfterFilter, CreatedAfterFilterStorageKey);

            var stored = await SessionStorage.GetItemAsync<QueryParameters<ShoppingListModel>>();
            var resetParameters = new QueryParameters<ShoppingListModel>
            {
                Filters = stored?.Filters,
                Sorting = stored?.Sorting ?? [],
                PageNumber = 1,
                PageSize = stored?.PageSize ?? new QueryParameters<ShoppingListModel>().PageSize
            };
            await SessionStorage.SetItemAsync(resetParameters);

            _gridKey++;
            StateHasChanged();
        }

        private async Task<GridSettings?> SettingsProviderAsync()
        {
            var qp = await SessionStorage.GetItemAsync<QueryParameters<ShoppingListModel>>();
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
            NavigationManager.NavigateTo("mealplans/shoppinglistedit/");
        }

        private void Update(ShoppingListModel item)
        {
            if (item is null)
                return;

            NavigationManager.NavigateTo($"mealplans/shoppinglistedit/{item.Id}");
        }

        private async Task DeleteAsync(ShoppingListModel item)
        {
            if (item is null)
                return;

            var options = new ConfirmDialogOptions
            {
                YesButtonText = Resources.ShoppingListsOverview.DialogYesButton,
                YesButtonColor = ButtonColor.Success,
                NoButtonText = Resources.ShoppingListsOverview.DialogNoButton,
                NoButtonColor = ButtonColor.Danger
            };

            var confirmation = await _dialog.ShowAsync(
                title: Resources.ShoppingListsOverview.DeleteDialogTitle,
                message1: Resources.ShoppingListsOverview.DeleteDialogMessage1,
                message2: Resources.ShoppingListsOverview.DeleteDialogMessage2,
                confirmDialogOptions: options);

            if (!confirmation)
                return;

            await DeleteCoreAsync(item);
        }

        private async Task DeleteCoreAsync(ShoppingListModel item)
        {
            var response = await ShoppingListService.DeleteAsync(item.Id);
            if (response is null)
            {
                await ShowErrorAsync(Resources.ShoppingListsOverview.DeleteFailedMessage);
                return;
            }

            if (!response.Succeeded)
            {
                await ShowErrorAsync(response.Message ?? Resources.ShoppingListsOverview.DeleteFailed);
                return;
            }

            await ShowInfoAsync(Resources.ShoppingListsOverview.DeleteSucceeded);

            if (_shoppingListsGrid is not null)
                await _shoppingListsGrid.RefreshDataAsync();
        }

        private async Task<GridDataProviderResult<ShoppingListModel>> DataProviderAsync(
            GridDataProviderRequest<ShoppingListModel> request)
        {
            var filters = request.Filters?
                .Select(f => new Common.Pagination.FilterItem(f.PropertyName, f.Value, (Common.Pagination.FilterOperator)(int)f.Operator, f.StringComparison))
                .ToList() ?? [];

            AddCustomFilters(filters);

            var queryParameters = new QueryParameters<ShoppingListModel>
            {
                Filters = filters,
                Sorting = request.Sorting?
                    .Select(s => new SortingModel { PropertyName = s.SortString, Direction = (Common.Pagination.SortDirection)(int)s.SortDirection })
                    .ToList() ?? [],
                PageNumber = request.PageNumber,
                PageSize = request.PageSize,
            };

            var isFirstLoad = _firstLoad;
            _firstLoad = false;

            var result = await ShoppingListService.SearchAsync(queryParameters)
                         ?? new PagedList<ShoppingListModel>([], new Metadata());

            var items = result.Items ?? [];

            if (!isFirstLoad)
            {
                var sessionParameters = new QueryParameters<ShoppingListModel>
                {
                    Filters = request.Filters?
                        .Select(f => new Common.Pagination.FilterItem(f.PropertyName, f.Value, (Common.Pagination.FilterOperator)(int)f.Operator, f.StringComparison))
                        .ToList(),
                    Sorting = queryParameters.Sorting,
                    PageNumber = request.PageNumber,
                    PageSize = request.PageSize
                };
                await SessionStorage.SetItemAsync(sessionParameters);
            }

            _tableGridClass = (items.Count == 0
                ? CssClasses.GridTemplateEmptyClass
                : CssClasses.GridTemplateWithItemsClass) + " grid-additional-columns";

            StateHasChanged();

            return new GridDataProviderResult<ShoppingListModel>
            {
                Data = items,
                TotalCount = result.Metadata?.TotalCount ?? 0
            };
        }

        private void AddCustomFilters(List<Common.Pagination.FilterItem> filters)
        {
            if (CreatedAfterFilter.HasValue)
                filters.Add(new Common.Pagination.FilterItem("CreatedAt", CreatedAfterFilter.Value.Date, Common.Pagination.FilterOperator.GreaterThanOrEquals));
        }

        private async Task Export(ShoppingListModel model)
        {
            var text = string.Empty;

            if (model != null)
            {
                var data = await ShoppingListService.GetEditAsync(model.Id);
                if (data is not null && data.Products != null && data.Products.Any())
                {
                    text = string.Join(
                        Environment.NewLine,
                        data.Products.Select(p => p.Product!.Name + " - " + p.Quantity + " " + p.Unit!.Name)
                    );
                }
            }

            try
            {
                await JS.InvokeVoidAsync("copyTextToClipboard", text);
            }
            catch (JSDisconnectedException)
            {
            }

            showCopiedMessage = true;
            StateHasChanged();

            await Task.Delay(2000);

            showCopiedMessage = false;
            StateHasChanged();
        }

        private async Task ShowErrorAsync(string message)
            => await MessageComponent!.ShowErrorAsync(message);

        private async Task ShowInfoAsync(string message)
            => await MessageComponent!.ShowInfoAsync(message);
    }
}