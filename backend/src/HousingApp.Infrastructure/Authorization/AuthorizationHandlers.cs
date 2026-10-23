using System.Security.Claims;
using HousingApp.Application;
using HousingApp.Application.Common.Interfaces;
using HousingApp.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace HousingApp.Infrastructure.Authorization;

public class SectionAccessRequirement : IAuthorizationRequirement
{
    public Guid SectionId { get; }

    public SectionAccessRequirement(Guid sectionId)
    {
        SectionId = sectionId;
    }
}

public class SupplyRequestAccessRequirement : IAuthorizationRequirement
{
    public Guid SupplyRequestId { get; }

    public SupplyRequestAccessRequirement(Guid supplyRequestId)
    {
        SupplyRequestId = supplyRequestId;
    }
}

public class SectionAccessHandler : AuthorizationHandler<SectionAccessRequirement>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IAssignmentAuthorizationService _authorizationService;

    public SectionAccessHandler(ICurrentUserService currentUser, IAssignmentAuthorizationService authorizationService)
    {
        _currentUser = currentUser;
        _authorizationService = authorizationService;
    }

    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, SectionAccessRequirement requirement)
    {
        if (_currentUser.UserId is null || _currentUser.Role is null)
        {
            return;
        }

        if (await _authorizationService.CanAccessSectionAsync(_currentUser.UserId.Value, _currentUser.Role.Value, requirement.SectionId))
        {
            context.Succeed(requirement);
        }
    }
}

public class SupplyRequestAccessHandler : AuthorizationHandler<SupplyRequestAccessRequirement>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IAssignmentAuthorizationService _authorizationService;

    public SupplyRequestAccessHandler(ICurrentUserService currentUser, IAssignmentAuthorizationService authorizationService)
    {
        _currentUser = currentUser;
        _authorizationService = authorizationService;
    }

    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, SupplyRequestAccessRequirement requirement)
    {
        if (_currentUser.UserId is null || _currentUser.Role is null)
        {
            return;
        }

        if (await _authorizationService.CanAccessSupplyRequestAsync(_currentUser.UserId.Value, _currentUser.Role.Value, requirement.SupplyRequestId))
        {
            context.Succeed(requirement);
        }
    }
}

public static class AuthorizationServiceCollectionExtensions
{
    public static IServiceCollection AddResourceAuthorization(this IServiceCollection services)
    {
        services.AddScoped<IAuthorizationHandler, SectionAccessHandler>();
        services.AddScoped<IAuthorizationHandler, SupplyRequestAccessHandler>();
        services.AddScoped<IAuthorizationHandler, OwnerAuthorizationHandler>();
        return services;
    }
}
