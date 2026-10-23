using System.Text;
using HousingApp.Application;
using HousingApp.Application.Common.Interfaces;
using HousingApp.Application.Services;
using HousingApp.Domain.Enums;
using HousingApp.Infrastructure.Authorization;
using HousingApp.Infrastructure.Data;
using HousingApp.Infrastructure.Data.Seed;
using HousingApp.Infrastructure.Identity;
using HousingApp.Infrastructure.Notifications;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;

namespace HousingApp.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddSingleton(TimeProvider.System);
        services.AddDbContext<HousingDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("DefaultConnection")));

        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<HousingDbContext>());
        services.AddScoped<IIdentityProvider, DevIdentityProvider>();
        services.AddScoped<ITokenService, JwtTokenService>();
        services.AddScoped<CurrentUserTokenValidationEvents>();
        services.AddSingleton<ILoginCodeProtector, LoginCodeProtector>();
        services.AddSingleton<ILoginCodeEmailSender, SmtpLoginCodeEmailSender>();
        services.AddSingleton<LoginCodeEmailQueue>();
        services.AddSingleton<ILoginCodeEmailQueue>(provider => provider.GetRequiredService<LoginCodeEmailQueue>());
        services.AddHostedService<LoginCodeEmailWorker>();
        services.AddOptions<PushNotificationOptions>()
            .Bind(configuration.GetSection(PushNotificationOptions.SectionName));
        services.AddSingleton<FirebaseAdminFcmClient>();
        services.AddSingleton<IFcmClient>(sp => sp.GetRequiredService<FirebaseAdminFcmClient>());
        services.AddSingleton<IPushNotificationProvider>(sp =>
        {
            var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<PushNotificationOptions>>().Value;
            if (options.Enabled &&
                string.Equals(options.Provider, "Fcm", StringComparison.OrdinalIgnoreCase))
            {
                return ActivatorUtilities.CreateInstance<FcmPushNotificationProvider>(sp);
            }

            return ActivatorUtilities.CreateInstance<DisabledPushNotificationProvider>(sp);
        });
        services.AddHostedService<NotificationOutboxWorker>();
        services.AddOptions<EmailLoginOptions>()
            .Bind(configuration.GetSection(EmailLoginOptions.SectionName))
            .Validate(options => options.AllowedDomains.Length > 0, "At least one school email domain is required.")
            .Validate(options => options.CodeHashKey.Length >= 32, "Email login code hash key must be at least 32 characters.")
            .ValidateOnStart();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<IAssignmentAuthorizationService, AssignmentAuthorizationService>();
        services.AddScoped<IAuditService, AuditService>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                var key = configuration["JWT:SigningKey"] ?? throw new InvalidOperationException("JWT signing key is required.");
                options.EventsType = typeof(CurrentUserTokenValidationEvents);
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = configuration["JWT:Issuer"],
                    ValidAudience = configuration["JWT:Audience"],
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
                    ClockSkew = TimeSpan.FromMinutes(1)
                };
            });

        services.AddOptions<HousingApp.Application.Options.HousingConfirmationOptions>()
            .Bind(configuration.GetSection(HousingApp.Application.Options.HousingConfirmationOptions.SectionName));

        services.AddAuthorization(options =>
        {
            options.AddPolicy(AuthorizationPolicies.Student, policy => policy.RequireRole(UserRole.Student.ToString()));
            options.AddPolicy(AuthorizationPolicies.RA, policy => policy.RequireRole(UserRole.RA.ToString()));
            options.AddPolicy(AuthorizationPolicies.RD, policy => policy.RequireRole(UserRole.RD.ToString()));
            options.AddPolicy(AuthorizationPolicies.HousingAdmin, policy => policy.RequireRole(UserRole.HousingAdmin.ToString()));
            options.AddOwnerAuthorization();
            options.AddPolicy(AuthorizationPolicies.StaffOrAdmin, policy =>
                policy.RequireRole(UserRole.RA.ToString(), UserRole.RD.ToString(), UserRole.HousingAdmin.ToString()));
            options.AddPolicy(AuthorizationPolicies.AuthenticatedUser, policy => policy.RequireAuthenticatedUser());
        });

        services.AddResourceAuthorization();

        return services;
    }

    public static async Task InitializeDatabaseAsync(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<HousingDbContext>();

        if (dbContext.Database.IsRelational())
        {
            await dbContext.Database.MigrateAsync();
        }
        else
        {
            await dbContext.Database.EnsureCreatedAsync();
        }

        var environment = scope.ServiceProvider.GetRequiredService<IHostEnvironment>();
        if (environment.IsDevelopment())
        {
            DevelopmentSeedData.Seed(dbContext);
        }
    }
}
