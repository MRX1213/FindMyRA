using Microsoft.Extensions.DependencyInjection;

namespace HousingApp.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<Services.AuthService>();
        services.AddScoped<Services.EmailLoginService>();
        services.AddScoped<Services.HousingCatalogService>();
        services.AddScoped<Services.UserProfileService>();
        services.AddScoped<Services.CatalogSectionMappingService>();
        services.AddScoped<Services.OwnerBootstrapService>();
        services.AddScoped<Services.OwnerUserAdminService>();
        services.AddScoped<Services.HousingConfirmationService>();
        services.AddScoped<Services.SessionRevocationService>();
        services.AddScoped<Services.ISupplyCatalogEligibilityService, Services.SupplyCatalogEligibilityService>();
        services.AddScoped<Common.Interfaces.INotificationDispatchService, Services.NotificationDispatchService>();
        services.AddScoped<Common.Interfaces.INotificationInboxService, Services.NotificationInboxService>();
        services.AddScoped<Common.Interfaces.IDevicePushTokenService, Services.DevicePushTokenService>();
        return services;
    }
}

public static class AuthorizationPolicies
{
    public const string Student = "RequireStudent";
    public const string RA = "RequireRA";
    public const string RD = "RequireRD";
    public const string HousingAdmin = "RequireHousingAdmin";
    public const string Owner = "RequireOwner";
    public const string StaffOrAdmin = "RequireStaffOrAdmin";
    public const string AuthenticatedUser = "RequireAuthenticatedUser";
}

public static class AuthorizationRequirements
{
    public const string SectionAccess = "SectionAccess";
    public const string SupplyRequestAccess = "SupplyRequestAccess";
    public const string ConversationAccess = "ConversationAccess";
}
