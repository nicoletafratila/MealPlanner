using FluentValidation;
using RecipeBook.Api.Features.Product.Resources;

namespace RecipeBook.Api.Features.Product.Commands.ShareAll
{
    /// <summary>
    /// Validates start-share-all-products commands.
    /// </summary>
    public class StartShareAllCommandValidator : AbstractValidator<StartShareAllCommand>
    {
        public StartShareAllCommandValidator()
        {
            RuleFor(x => x.TargetUserId)
                .NotEmpty()
                .WithMessage(ProductMessages.UserIdRequired);
        }
    }
}
