using Microsoft.Extensions.DependencyInjection;

namespace HousingApp.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<Services.AuthService>();
        services.AddScoped<Services.EmailLoginService>();
        services.AddScoped<Services.UserProfileService>();
        return services;
    }
}

public static class AuthorizationPolicies
{
    public const string Student = "RequireStudent";
    public const string RA = "RequireRA";
    public const string RD = "RequireRD";
    public const string HousingAdmin = "RequireHousingAdmin";
    public const string StaffOrAdmin = "RequireStaffOrAdmin";
    public const string AuthenticatedUser = "RequireAuthenticatedUser";
}

public static class AuthorizationRequirements
{
    public const string SectionAccess = "SectionAccess";
    public const string SupplyRequestAccess = "SupplyRequestAccess";
    public const string ConversationAccess = "ConversationAccess";
}
