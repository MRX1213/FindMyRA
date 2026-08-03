using HousingApp.Application.Common.Models;
using Microsoft.AspNetCore.Mvc;

namespace HousingApp.Api.Extensions;

public static class ControllerExtensions
{
    public static ActionResult NotFoundError(string code, string message, HttpContext httpContext) =>
        new NotFoundObjectResult(new ApiError
        {
            Code = code,
            Message = message,
            TraceId = httpContext.TraceIdentifier
        });

    public static ActionResult UnauthorizedError(string code, string message, HttpContext httpContext) =>
        new UnauthorizedObjectResult(new ApiError
        {
            Code = code,
            Message = message,
            TraceId = httpContext.TraceIdentifier
        });

    public static ActionResult ForbiddenError(string code, string message, HttpContext httpContext) =>
        new ObjectResult(new ApiError
        {
            Code = code,
            Message = message,
            TraceId = httpContext.TraceIdentifier
        })
        {
            StatusCode = StatusCodes.Status403Forbidden
        };

    public static ActionResult ConflictError(string code, string message, HttpContext httpContext) =>
        new ConflictObjectResult(new ApiError
        {
            Code = code,
            Message = message,
            TraceId = httpContext.TraceIdentifier
        });

    public static ActionResult TooManyRequestsError(string code, string message, HttpContext httpContext) =>
        new ObjectResult(new ApiError
        {
            Code = code,
            Message = message,
            TraceId = httpContext.TraceIdentifier
        })
        {
            StatusCode = StatusCodes.Status429TooManyRequests
        };

    public static ActionResult BadRequestError(string code, string message, HttpContext httpContext) =>
        new BadRequestObjectResult(new ApiError
        {
            Code = code,
            Message = message,
            TraceId = httpContext.TraceIdentifier
        });
}
