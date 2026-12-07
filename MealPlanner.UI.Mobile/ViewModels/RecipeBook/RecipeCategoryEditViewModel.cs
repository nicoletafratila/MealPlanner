using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RecipeBook.Services.Http;
using RecipeBook.Shared.Models;
using RecipeBook.Shared.Resources;

namespace MealPlanner.UI.Mobile.ViewModels.RecipeBook
{
    [QueryProperty(nameof(CategoryId), "id")]
    public partial class RecipeCategoryEditViewModel(IRecipeCategoryService categoryService) : BaseViewModel
    {
        [ObservableProperty]
        private string _categoryId = string.Empty;

        [ObservableProperty]
        private RecipeCategoryEditModel _model = new();

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(PageTitle))]
        private bool _isNew;

        public string PageTitle => IsNew
            ? Pages.RecipeBook.Resources.RecipeCategoryEditPage.NewPageTitle
            : Pages.RecipeBook.Resources.RecipeCategoryEditPage.EditPageTitle;

        partial void OnCategoryIdChanged(string value)
        {
            Guid.TryParse(value, out var id);
            IsNew = id == Guid.Empty;
            if (!IsNew) _ = LoadAsync();
        }

        [RelayCommand(AllowConcurrentExecutions = true)]
        private async Task LoadAsync()
        {
            if (IsBusy) return;
            IsBusy = true;
            try
            {
                Guid.TryParse(CategoryId, out var id);
                Model = await categoryService.GetEditAsync(id) ?? new();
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
            var confirm = await Shell.Current.DisplayAlertAsync(
                Pages.RecipeBook.Resources.RecipeCategoryEditPage.DeleteConfirmTitle,
                Pages.RecipeBook.Resources.RecipeCategoryEditPage.DeleteConfirmMessage,
                Pages.RecipeBook.Resources.RecipeCategoryEditPage.DeleteButton,
                Pages.RecipeBook.Resources.RecipeCategoryEditPage.CancelButton);
            if (!confirm) return;
            IsBusy = true; ClearMessages();
            try
            {
                Guid.TryParse(CategoryId, out var deleteId);
                var result = await categoryService.DeleteAsync(deleteId);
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
        private async Task SaveAsync()
        {
            if (IsBusy) return;
            ClearMessages();

            if (string.IsNullOrWhiteSpace(Model.Name))
            {
                SetError(RecipeBookSharedMessages.RecipeCategoryNameRequired);
                return;
            }

            if (Model.DisplaySequence < 0)
            {
                SetError(RecipeBookSharedMessages.CategoryDisplaySequenceRequired);
                return;
            }

            IsBusy = true;
            try
            {
                var result = IsNew
                    ? await categoryService.AddAsync(Model)
                    : await categoryService.UpdateAsync(Model);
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
    }
}
