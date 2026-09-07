using FluentValidation;
using HousingApp.Application.DTOs.Auth;

namespace HousingApp.Application.Validators;

public class DevLoginRequestValidator : AbstractValidator<DevLoginRequest>
{
    public DevLoginRequestValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
    }
}

public class RefreshTokenRequestValidator : AbstractValidator<RefreshTokenRequest>
{
    public RefreshTokenRequestValidator()
    {
        RuleFor(x => x.RefreshToken).NotEmpty().MaximumLength(512);
    }
}

public class EmailCodeRequestValidator : AbstractValidator<EmailCodeRequest>
{
    public EmailCodeRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(256).EmailAddress();
    }
}

public class EmailCodeVerifyRequestValidator : AbstractValidator<EmailCodeVerifyRequest>
{
    public EmailCodeVerifyRequestValidator()
    {
        RuleFor(x => x.ChallengeId).NotEmpty();
        RuleFor(x => x.Email).NotEmpty().MaximumLength(256).EmailAddress();
        RuleFor(x => x.Code).Matches("^[0-9]{6}$");
    }
}
