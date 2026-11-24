using FluentValidation;

namespace MealPlanner.Api.Features.Shop.Commands.ShareAll
{
    /// <summary>
    /// Validates start-share-all-shops commands.
    /// </summary>
    public class StartShareAllCommandValidator : AbstractValidator<StartShareAllCommand>
    {
        public StartShareAllCommandValidator()
        {
            RuleFor(x => x.TargetUserId)
                .NotEmpty()
                .WithMessage(Resources.ShopMessages.UserIdRequired);
        }
    }
}
