using System.Collections.ObjectModel;
using Common.Pagination;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MealPlanner.Services.Http;
using MealPlanner.Shared.Models;
using MealPlanner.Shared.Resources;
using MealPlanner.UI.Mobile.Pages.MealPlans.Resources;
using MealPlanner.UI.Mobile.Services;
using RecipeBook.Services.Http;
using RecipeBook.Shared.Models;

namespace MealPlanner.UI.Mobile.ViewModels.MealPlans
{
    [QueryProperty(nameof(ShoppingListId), "id")]
    public partial class ShoppingListEditViewModel(
        IShoppingListService shoppingListService,
        IShopService shopService,
        IProductService productService,
        IMealPlanService mealPlanService,
        IRecipeService recipeService,
        ReferenceDataCacheService lookupDataService) : BaseViewModel
    {
        [ObservableProperty]
        private string _shoppingListId = string.Empty;

        [ObservableProperty]
        private ShoppingListEditModel _model = new();

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(PageTitle))]
        private bool _isNew;

        public string PageTitle => IsNew
            ? ShoppingListEditPage.NewPageTitle
            : ShoppingListEditPage.EditPageTitle;

        // Shop selection
        [ObservableProperty]
        private ObservableCollection<ShopModel> _shops = [];

        [ObservableProperty]
        private ShopModel? _selectedShop;

        // Product add
        [ObservableProperty]
        private ObservableCollection<ProductCategoryModel> _productCategories = [];

        [ObservableProperty]
        private ProductCategoryModel? _selectedProductCategory;

        [ObservableProperty]
        private ObservableCollection<ProductModel> _productsByCategory = [];

        [ObservableProperty]
        private ProductModel? _selectedProduct;

        [ObservableProperty]
        private ObservableCollection<UnitModel> _unitsForProduct = [];

        [ObservableProperty]
        private UnitModel? _selectedUnit;

        [ObservableProperty]
        private string _quantityText = string.Empty;

        [ObservableProperty]
        private ObservableCollection<ShoppingListProductEditModel> _shoppingListProducts = [];

        [ObservableProperty]
        private bool _isEditingExpanded = true;

        // All units for "add from meal plan/recipe" merging
        private IList<UnitModel> _allUnits = [];

        // Selected shop's product category display order
        private ShopEditModel? _shopDetails;

        private bool _isHandlingCollectedChange;

        private bool _hasLoaded;

        partial void OnShoppingListIdChanged(string value)
        {
            if (_hasLoaded) return;
            _hasLoaded = true;

            Guid.TryParse(value, out var id);
            IsNew = id == Guid.Empty;
            _ = LoadAsync();
        }

        partial void OnSelectedShopChanged(ShopModel? value)
        {
            if (value is not null) Model.ShopId = value.Id;
            _ = LoadShopDisplaySequenceAsync(value?.Id);
        }

        private async Task LoadShopDisplaySequenceAsync(Guid? shopId)
        {
            try
            {
                _shopDetails = shopId is null || shopId.Value == Guid.Empty
                    ? null
                    : await shopService.GetEditAsync(shopId.Value);
                ResequenceProducts();
            }
            catch { /* ignore */ }
        }

        private void ResequenceProducts()
        {
            if (_shopDetails is not null)
            {
                foreach (var item in ShoppingListProducts)
                {
                    var sequence = _shopDetails.GetDisplaySequence(item.Product?.ProductCategory?.Id);
                    item.DisplaySequence = sequence?.Value ?? 1;
                }
            }

            var ordered = ShoppingListProducts
                .OrderBy(p => p.Collected)
                .ThenBy(p => p.DisplaySequence)
                .ThenBy(p => p.Product?.Name)
                .ToList();

            for (var i = 0; i < ordered.Count; i++)
            {
                var currentIndex = ShoppingListProducts.IndexOf(ordered[i]);
                if (currentIndex != i)
                {
                    ShoppingListProducts.RemoveAt(currentIndex);
                    ShoppingListProducts.Insert(i, ordered[i]);
                }
            }
        }

        private void RepositionProduct(ShoppingListProductEditModel item)
        {
            if (_shopDetails is not null)
            {
                var sequence = _shopDetails.GetDisplaySequence(item.Product?.ProductCategory?.Id);
                item.DisplaySequence = sequence?.Value ?? 1;
            }

            var currentIndex = ShoppingListProducts.IndexOf(item);
            if (currentIndex < 0)
                return;

            var targetIndex = 0;
            for (var i = 0; i < ShoppingListProducts.Count; i++)
            {
                if (i == currentIndex)
                    continue;

                if (CompareOrder(ShoppingListProducts[i], item) <= 0)
                    targetIndex++;
            }

            if (targetIndex != currentIndex)
                ShoppingListProducts.Move(currentIndex, targetIndex);
        }

        private static int CompareOrder(ShoppingListProductEditModel a, ShoppingListProductEditModel b)
        {
            var byCollected = a.Collected.CompareTo(b.Collected);
            if (byCollected != 0)
                return byCollected;

            var bySequence = a.DisplaySequence.CompareTo(b.DisplaySequence);
            if (bySequence != 0)
                return bySequence;

            return string.Compare(a.Product?.Name, b.Product?.Name, StringComparison.Ordinal);
        }

        partial void OnSelectedProductCategoryChanged(ProductCategoryModel? value) =>
            _ = LoadProductsByCategoryAsync(value?.Id);

        partial void OnSelectedProductChanged(ProductModel? value) => RefreshUnitsForProduct(value);

        [RelayCommand]
        public async Task LoadAsync()
        {
            if (IsBusy) return;
            IsBusy = true;
            try
            {
                await lookupDataService.EnsureLoadedAsync();
                Shops = lookupDataService.Shops;
                ProductCategories = WithAllCategoriesOption(lookupDataService.ProductCategories);
                SelectedProductCategory = ProductCategories.FirstOrDefault();
                _allUnits = lookupDataService.Units;

                if (!IsNew)
                {
                    Guid.TryParse(ShoppingListId, out var id);
                    Model = await shoppingListService.GetEditAsync(id) ?? new();
                    Model.Products ??= [];
                    SelectedShop = Shops.FirstOrDefault(s => s.Id == Model.ShopId);
                }
                else
                {
                    Model.Products ??= [];
                }

                ShoppingListProducts = new ObservableCollection<ShoppingListProductEditModel>(Model.Products);
                ResequenceProducts();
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

        private static ObservableCollection<ProductCategoryModel> WithAllCategoriesOption(IEnumerable<ProductCategoryModel> categories)
        {
            var list = new List<ProductCategoryModel> { new() { Id = Guid.Empty, Name = Pages.RecipeBook.Resources.RecipeEditPage.AllCategoriesOption } };
            list.AddRange(categories);
            return new ObservableCollection<ProductCategoryModel>(list);
        }

        private async Task LoadProductsByCategoryAsync(Guid? categoryId)
        {
            try
            {
                var result = categoryId is null || categoryId.Value == Guid.Empty
                    ? await productService.SearchAsync(new QueryParameters<ProductModel>
                    {
                        PageSize = 500,
                        Sorting = DefaultSorting,
                        Filters = new[] { new FilterItem("ThumbnailOnly", true, FilterOperator.Equals) }
                    })
                    : await productService.SearchAsync(new QueryParameters<ProductModel>
                    {
                        PageSize = 500,
                        Sorting = DefaultSorting,
                        Filters = new[]
                        {
                            new FilterItem("ThumbnailOnly", true, FilterOperator.Equals),
                            new FilterItem("ProductCategoryId", categoryId.ToString(), FilterOperator.Equals)
                        }
                    });
                ProductsByCategory = result is not null
                    ? new ObservableCollection<ProductModel>(result.Items)
                    : [];
                SelectedProduct = null;
            }
            catch { /* ignore */ }
        }

        private void RefreshUnitsForProduct(ProductModel? product)
        {
            if (product?.BaseUnit is null)
            {
                UnitsForProduct = new ObservableCollection<UnitModel>(_allUnits);
            }
            else
            {
                var type = product.BaseUnit.UnitType;
                UnitsForProduct = new ObservableCollection<UnitModel>(
                    _allUnits.Where(u => u.UnitType == type));
            }
            SelectedUnit = UnitsForProduct.FirstOrDefault(u => u.Id == product?.BaseUnit?.Id);
            QuantityText = string.Empty;
        }

        [RelayCommand]
        private void ToggleEditing() => IsEditingExpanded = !IsEditingExpanded;

        [RelayCommand]
        private void AddProduct()
        {
            if (SelectedProduct is null || SelectedUnit is null) return;
            if (!decimal.TryParse(QuantityText, out var qty) || qty <= 0) return;

            var existing = ShoppingListProducts.FirstOrDefault(p => p.Product?.Id == SelectedProduct.Id);
            if (existing is not null)
            {
                existing.Quantity += qty;
                var index = ShoppingListProducts.IndexOf(existing);
                ShoppingListProducts[index] = existing;
            }
            else
            {
                var sequence = _shopDetails?.GetDisplaySequence(SelectedProduct.ProductCategory?.Id);
                ShoppingListProducts.Add(new ShoppingListProductEditModel
                {
                    ShoppingListId = Model.Id,
                    Product = SelectedProduct,
                    Quantity = qty,
                    UnitId = SelectedUnit.Id,
                    Unit = SelectedUnit,
                    Collected = false,
                    DisplaySequence = sequence?.Value ?? 1
                });
            }

            ResequenceProducts();
            QuantityText = string.Empty;
            SelectedProduct = null;
        }

        public async Task<IReadOnlyList<MealPlanModel>?> LoadMealPlansForSelectionAsync()
        {
            if (Model.ShopId == Guid.Empty)
            {
                SetError(MealPlannerSharedMessages.SelectShopFirst);
                return null;
            }

            try
            {
                var plans = await mealPlanService.SearchAsync(new QueryParameters<MealPlanModel> { PageSize = 200, Sorting = DefaultSorting });
                if (plans is null || plans.Items.Count == 0)
                {
                    SetError(MealPlannerSharedMessages.NoMealPlansFound);
                    return null;
                }
                return plans.Items;
            }
            catch (Exception ex)
            {
                SetError(ex.Message);
                return null;
            }
        }

        public async Task AddFromMealPlanAsync(MealPlanModel plan)
        {
            IsBusy = true;
            try
            {
                var products = await mealPlanService.GetShoppingListProductsAsync(plan.Id, Model.ShopId);
                if (products is not null) MergeProducts(products);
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

        public async Task<IReadOnlyList<RecipeModel>?> LoadRecipesForSelectionAsync()
        {
            if (Model.ShopId == Guid.Empty)
            {
                SetError(MealPlannerSharedMessages.SelectShopFirst);
                return null;
            }

            try
            {
                await lookupDataService.EnsureRecipesLoadedAsync();
                if (lookupDataService.Recipes.Count == 0)
                {
                    SetError(MealPlannerSharedMessages.NoRecipesFound);
                    return null;
                }
                return lookupDataService.Recipes;
            }
            catch (Exception ex)
            {
                SetError(ex.Message);
                return null;
            }
        }

        public async Task AddFromRecipeAsync(RecipeModel recipe)
        {
            IsBusy = true;
            try
            {
                var products = await recipeService.GetShoppingListProductsAsync(recipe.Id, Model.ShopId);
                if (products is not null) MergeProducts(products);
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

        private void MergeProducts(IList<ShoppingListProductEditModel> incoming)
        {
            foreach (var item in incoming)
            {
                var existing = ShoppingListProducts.FirstOrDefault(p => p.Product?.Id == item.Product?.Id);
                if (existing is not null)
                {
                    existing.Quantity += item.Quantity;
                    var index = ShoppingListProducts.IndexOf(existing);
                    ShoppingListProducts[index] = existing;
                }
                else
                {
                    item.ShoppingListId = Model.Id;
                    var sequence = _shopDetails?.GetDisplaySequence(item.Product?.ProductCategory?.Id);
                    item.DisplaySequence = sequence?.Value ?? 1;
                    ShoppingListProducts.Add(item);
                }
            }

            ResequenceProducts();
        }

        public async Task OnProductCollectedChangedAsync(ShoppingListProductEditModel item)
        {
            if (_isHandlingCollectedChange)
                return;

            _isHandlingCollectedChange = true;
            try
            {
                // Setting item.Collected also flips the bound CheckBox, which raises CheckedChanged
                // synchronously and re-enters this method before ToggleCollectedAsync's explicit call
                // runs. Yielding lets that native callback unwind before we mutate the bound
                // ObservableCollection, and the guard above collapses the resulting double invocation.
                await Task.Yield();
                RepositionProduct(item);
                await PersistCollectedAsync(item);
            }
            finally
            {
                _isHandlingCollectedChange = false;
            }
        }

        [RelayCommand]
        private async Task ToggleCollectedAsync(ShoppingListProductEditModel item)
        {
            if (item is null) return;

            item.Collected = !item.Collected;
            await OnProductCollectedChangedAsync(item);
        }

        private async Task PersistProductsAsync()
        {
            if (IsNew) return;

            try
            {
                Model.Products = ShoppingListProducts.ToList();
                var result = await shoppingListService.UpdateAsync(Model);
                if (result?.Succeeded != true) SetError(result?.Message);
            }
            catch (Exception ex)
            {
                SetError(ex.Message);
            }
        }

        // Toggling one item's Collected state doesn't need a full-list PUT; only that
        // product's row changed, so send a targeted PATCH instead of re-serializing the whole list.
        private async Task PersistCollectedAsync(ShoppingListProductEditModel item)
        {
            if (IsNew || item.Product is null) return;

            try
            {
                var result = await shoppingListService.UpdateProductCollectedAsync(Model.Id, item.Product.Id, item.Collected);
                if (result?.Succeeded != true) SetError(result?.Message);
            }
            catch (Exception ex)
            {
                SetError(ex.Message);
            }
        }

        [RelayCommand(AllowConcurrentExecutions = true)]
        private async Task SaveAsync()
        {
            if (IsBusy) return;
            ClearMessages();

            if (string.IsNullOrWhiteSpace(Model.Name))
            {
                SetError(MealPlannerSharedMessages.ShoppingListNameRequired);
                return;
            }

            if (Model.ShopId == Guid.Empty)
            {
                SetError(MealPlannerSharedMessages.SelectShopFirst);
                return;
            }

            if (ShoppingListProducts.Count == 0)
            {
                SetError(MealPlannerSharedMessages.ShoppingListRequiresProducts);
                return;
            }

            IsBusy = true;
            try
            {
                Model.Products = ShoppingListProducts.ToList();
                var result = IsNew ? await shoppingListService.AddAsync(Model) : await shoppingListService.UpdateAsync(Model);
                if (result?.Succeeded == true) await Shell.Current.GoToAsync("..");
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

        [RelayCommand(AllowConcurrentExecutions = true)]
        private async Task DeleteAsync()
        {
            if (IsNew) return;
            var confirm = await Shell.Current.DisplayAlertAsync("Delete", "Delete this shopping list?", "Delete", "Cancel");
            if (!confirm) return;
            IsBusy = true; ClearMessages();
            try
            {
                Guid.TryParse(ShoppingListId, out var deleteId);
                var result = await shoppingListService.DeleteAsync(deleteId);
                if (result?.Succeeded == true) await Shell.Current.GoToAsync("..");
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

        [RelayCommand(AllowConcurrentExecutions = true)]
        private async Task ExportAsync()
        {
            if (ShoppingListProducts.Count == 0) return;
            var text = string.Join(Environment.NewLine,
                ShoppingListProducts.Select(p => $"{p.Product?.Name} - {p.Quantity} {p.Unit?.Name}"));
            await Clipboard.SetTextAsync(text);
            await Shell.Current.DisplayAlertAsync(
                ShoppingListEditPage.ExportedTitle,
                ShoppingListEditPage.ExportedMessage,
                ShoppingListEditPage.OkButton);
        }

        [RelayCommand]
        private void RemoveProduct(ShoppingListProductEditModel product) =>
            ShoppingListProducts.Remove(product);
    }
}
