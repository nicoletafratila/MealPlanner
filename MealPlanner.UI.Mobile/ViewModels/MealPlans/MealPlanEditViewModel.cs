using System.Collections.ObjectModel;
using Common.Pagination;
using Common.Services.Pdf;
using CommunityToolkit.Maui.Storage;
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
    public partial class MealPlanEditViewModel(
        IMealPlanService mealPlanService,
        IRecipeCategoryService recipeCategoryService,
        IShoppingListService shoppingListService,
        IPdfBuilder<MealPlanEditModel> mealPlanPdfBuilder,
        IFileSaver fileSaver,
        ReferenceDataCacheService lookupDataService) : BaseViewModel, IQueryAttributable
    {
        private static readonly List<SortingModel> DisplaySequenceSorting =
            [new SortingModel { PropertyName = "DisplaySequence", Direction = SortDirection.Ascending }];

        [ObservableProperty]
        private string _mealPlanId = string.Empty;

        [ObservableProperty]
        private MealPlanEditModel _model = new();

        [ObservableProperty]
        private ObservableCollection<RecipeCategoryModel> _categories = [];

        [ObservableProperty]
        private ObservableCollection<RecipeModel> _allRecipes = [];

        [ObservableProperty]
        private ObservableCollection<RecipeModel> _filteredRecipes = [];

        [ObservableProperty]
        private ObservableCollection<ShopModel> _shops = [];

        [ObservableProperty]
        private RecipeCategoryModel? _selectedCategory;

        [ObservableProperty]
        private RecipeModel? _selectedRecipe;

        [ObservableProperty]
        private ObservableCollection<RecipeModel> _planRecipes = [];

        [ObservableProperty]
        private string _preselectedRecipeId = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(PageTitle))]
        private bool _isNew;

        public string PageTitle => IsNew ? MealPlanEditPage.NewPageTitle : MealPlanEditPage.EditPageTitle;

        private bool _hasLoaded;

        public void ApplyQueryAttributes(IDictionary<string, object> query)
        {
            if (_hasLoaded) return;
            _hasLoaded = true;

            if (query.TryGetValue("id", out var idObj))
                MealPlanId = idObj?.ToString() ?? string.Empty;

            if (query.TryGetValue("recipeId", out var recipeIdObj))
                PreselectedRecipeId = recipeIdObj?.ToString() ?? string.Empty;

            Guid.TryParse(MealPlanId, out var id);
            IsNew = id == Guid.Empty;
            _ = LoadAsync();
        }

        partial void OnSelectedCategoryChanged(RecipeCategoryModel? value)
        {
            if (value is null || value.Id == Guid.Empty)
                FilteredRecipes = AllRecipes;
            else
                FilteredRecipes = new ObservableCollection<RecipeModel>(
                    AllRecipes.Where(r => r.RecipeCategoryId == value.Id.ToString()));
            SelectedRecipe = null;
        }

        [RelayCommand(AllowConcurrentExecutions = true)]
        private async Task LoadAsync()
        {
            if (IsBusy) return;
            IsBusy = true;
            try
            {
                var catTask = recipeCategoryService.SearchAsync(new QueryParameters<RecipeCategoryModel> { PageSize = 200, Sorting = DisplaySequenceSorting });
                await Task.WhenAll(catTask, lookupDataService.EnsureLoadedAsync(), lookupDataService.EnsureRecipesLoadedAsync());

                var categoryResult = await catTask;
                if (categoryResult is not null)
                {
                    var all = new List<RecipeCategoryModel> { new() { Id = Guid.Empty, Name = Pages.RecipeBook.Resources.RecipeEditPage.AllCategoriesOption } };
                    all.AddRange(categoryResult.Items);
                    Categories = new ObservableCollection<RecipeCategoryModel>(all);
                    SelectedCategory = Categories.FirstOrDefault();
                }

                AllRecipes = lookupDataService.Recipes;
                FilteredRecipes = AllRecipes;
                Shops = lookupDataService.Shops;

                if (!IsNew)
                {
                    Guid.TryParse(MealPlanId, out var id);
                    Model = await mealPlanService.GetEditAsync(id) ?? new();
                }
                else
                {
                    Model = new MealPlanEditModel { Name = mealPlanService.GetMenuName(MealPlanEditPage.MenuName) };
                }
                Model.Recipes ??= [];

                if (Guid.TryParse(PreselectedRecipeId, out var preselectedId))
                {
                    var recipe = AllRecipes.FirstOrDefault(r => r.Id == preselectedId);
                    if (recipe != null && Model.Recipes.All(r => r.Id != recipe.Id))
                        Model.Recipes.Add(recipe);
                }

                PlanRecipes = new ObservableCollection<RecipeModel>(Model.Recipes);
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

        [RelayCommand]
        private void AddRecipe()
        {
            if (SelectedRecipe is null) return;
            PlanRecipes.Add(SelectedRecipe);
            SelectedRecipe = null;
        }

        [RelayCommand]
        private void RemoveRecipe(RecipeModel recipe) => PlanRecipes.Remove(recipe);

        [RelayCommand(AllowConcurrentExecutions = true)]
        private async Task SaveAsync()
        {
            if (IsBusy) return;
            ClearMessages();

            if (string.IsNullOrWhiteSpace(Model.Name))
            {
                SetError(MealPlannerSharedMessages.MealPlanNameRequired);
                return;
            }

            if (PlanRecipes.Count == 0)
            {
                SetError(MealPlannerSharedMessages.MealPlanRequiresRecipes);
                return;
            }

            IsBusy = true;
            try
            {
                Model.Recipes = PlanRecipes.ToList();
                var result = IsNew ? await mealPlanService.AddAsync(Model) : await mealPlanService.UpdateAsync(Model);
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
            var confirm = await Shell.Current.DisplayAlertAsync("Delete", "Delete this meal plan?", "Delete", "Cancel");
            if (!confirm) return;
            IsBusy = true; ClearMessages();
            try
            {
                Guid.TryParse(MealPlanId, out var deleteId);
                var result = await mealPlanService.DeleteAsync(deleteId);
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
        private async Task PrintAsync()
        {
            if (IsBusy) return;
            IsBusy = true;
            ClearMessages();
            try
            {
                Model.Recipes = PlanRecipes.ToList();
                var pdfBytes = mealPlanPdfBuilder.Build(Model);
                var fileName = $"{SanitizeFileName(Model.Name)}.pdf";

                using var stream = new MemoryStream(pdfBytes);
                var result = await fileSaver.SaveAsync(fileName, stream, CancellationToken.None);
                if (!result.IsSuccessful)
                    SetError(result.Exception?.Message);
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

        private static string SanitizeFileName(string name)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var sanitized = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
            return string.IsNullOrWhiteSpace(sanitized) ? "MealPlan" : sanitized;
        }

        [RelayCommand(AllowConcurrentExecutions = true)]
        private async Task MakeShoppingListAsync()
        {
            if (IsNew || PlanRecipes.Count == 0) return;
            if (Shops.Count == 0)
            {
                SetError(MealPlannerSharedMessages.NoShopsAvailable); return;
            }

            var shopNames = Shops.Select(s => s.Name).ToArray();
            var picked = await Shell.Current.DisplayActionSheetAsync("Select shop", "Cancel", null, shopNames);
            if (picked is null || picked == "Cancel") return;

            var shop = Shops.FirstOrDefault(s => s.Name == picked);
            if (shop is null) return;

            IsBusy = true; ClearMessages();
            try
            {
                Guid.TryParse(MealPlanId, out var mealPlanGuid);
                var list = await shoppingListService.MakeShoppingListAsync(new ShoppingListCreateModel { MealPlanId = mealPlanGuid, ShopId = shop.Id });
                if (list is not null)
                    await Shell.Current.GoToAsync($"ShoppingListEdit?id={list.Id}");
                else
                    SetError(MealPlannerSharedMessages.ShoppingListGenerateFailed);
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
