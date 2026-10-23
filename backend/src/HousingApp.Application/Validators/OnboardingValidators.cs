using FluentValidation;
using HousingApp.Application.DTOs.Users;

namespace HousingApp.Application.Validators;

public class UpdateOnboardingRequestValidator : AbstractValidator<UpdateOnboardingRequest>
{
    public UpdateOnboardingRequestValidator()
    {
        RuleFor(x => x.FirstName)
            .MaximumLength(100)
            .When(x => x.FirstName is not null);
        RuleFor(x => x.LastName)
            .MaximumLength(100)
            .When(x => x.LastName is not null);
        RuleFor(x => x.ClassStanding)
            .MaximumLength(32)
            .When(x => x.ClassStanding is not null);
        RuleFor(x => x.Housing!.HouseCode)
            .MaximumLength(64)
            .When(x => x.Housing?.HouseCode is not null);
        RuleFor(x => x.Housing!.FloorCode)
            .MaximumLength(64)
            .When(x => x.Housing?.FloorCode is not null);
        RuleFor(x => x.Housing!.RoomCode)
            .MaximumLength(64)
            .When(x => x.Housing?.RoomCode is not null);
        RuleFor(x => x.Housing!.BedLocationCode)
            .MaximumLength(64)
            .When(x => x.Housing?.BedLocationCode is not null);
    }
}
