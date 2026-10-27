using System.Security.Claims;
using System.Threading.RateLimiting;
using System.Net;
using FluentValidation;
using FluentValidation.AspNetCore;
using HousingApp.Api.Extensions;
using HousingApp.Api.Messaging;
using HousingApp.Api.Middleware;
using HousingApp.Application;
using HousingApp.Application.Services;
using HousingApp.Application.Validators;
using HousingApp.Infrastructure;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.OpenApi.Models;

if (args.Length > 0 &&
    string.Equals(args[0], "bootstrap-owner", StringComparison.OrdinalIgnoreCase))
{
    var exitCode = await RunOwnerBootstrapAsync(args);
    Environment.Exit(exitCode);
}

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 1_048_576;
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    foreach (var configuredProxy in builder.Configuration.GetSection("ReverseProxy:KnownProxies").Get<string[]>() ?? [])
    {
        if (IPAddress.TryParse(configuredProxy, out var proxyAddress))
        {
            options.KnownProxies.Add(proxyAddress);
        }
    }
});

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "FindMyRA Housing API",
        Version = "v1",
        Description = "University housing communication and request management API."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme.",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHealthChecks()
    .AddNpgSql(builder.Configuration.GetConnectionString("DefaultConnection")!);

builder.Services.AddFluentValidationAutoValidation();
builder.Services.AddValidatorsFromAssemblyContaining<DevLoginRequestValidator>();

builder.Services.AddSignalR();
builder.Services.AddSingleton<MessagingConnections>();
builder.Services.AddScoped<IChatChangePublisher, ChatChangePublisher>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
    {
        // Auth runs before this limiter so authenticated callers partition by user id.
        var partitionKey = context.User.Identity?.IsAuthenticated == true
            ? context.User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? context.User.FindFirstValue("sub")
                ?? context.Connection.RemoteIpAddress?.ToString()
                ?? "anonymous"
            : context.Connection.RemoteIpAddress?.ToString() ?? "anonymous";

        var permitLimit = builder.Configuration.GetValue("RateLimit:PermitLimit", 100);
        var windowSeconds = builder.Configuration.GetValue("RateLimit:WindowSeconds", 60);

        return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permitLimit,
            Window = TimeSpan.FromSeconds(windowSeconds),
            QueueLimit = 0
        });
    });
});

var app = builder.Build();

await app.Services.InitializeDatabaseAsync();

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Authenticate before the global limiter so user partitions apply without weakening anonymous IP limits.
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllers();
app.MapHub<MessagingHub>("/hubs/messaging");
app.MapHealthChecks("/health");

app.Run();

static async Task<int> RunOwnerBootstrapAsync(string[] args)
{
    string? email = null;
    var confirmed = false;
    foreach (var arg in args.Skip(1))
    {
        if (arg.StartsWith("--email=", StringComparison.OrdinalIgnoreCase))
        {
            email = arg["--email=".Length..];
        }
        else if (string.Equals(arg, "--confirm", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(arg, "--i-understand", StringComparison.OrdinalIgnoreCase))
        {
            confirmed = true;
        }
    }

    if (string.IsNullOrWhiteSpace(email))
    {
        Console.Error.WriteLine("Usage: dotnet run --project backend/src/HousingApp.Api -- bootstrap-owner --email=owner@example.com --confirm");
        return 1;
    }

    var builder = WebApplication.CreateBuilder(args);
    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(builder.Configuration);
    await using var app = builder.Build();
    await app.Services.InitializeDatabaseAsync();

    using var scope = app.Services.CreateScope();
    var bootstrap = scope.ServiceProvider.GetRequiredService<OwnerBootstrapService>();
    var result = await bootstrap.BootstrapAsync(email, confirmed);
    Console.WriteLine(result.Message);
    if (result.Succeeded)
    {
        Console.WriteLine($"OwnerUserId={result.UserId}");
        Console.WriteLine($"OwnerEmail={result.Email}");
        return 0;
    }

    return 2;
}

public partial class Program;
