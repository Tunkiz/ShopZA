using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using ShopZa.Infrastructure.Uploads;

namespace ShopZa.Api.Filters;

public sealed class UploadRateLimitFilter(UploadRateLimiter limiter) : IAsyncResourceFilter
{
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        if (!Guid.TryParse(context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            throw new InvalidOperationException("The upload session has no valid user ID.");

        if (!await limiter.AcquireAsync(userId, context.HttpContext.RequestAborted))
        {
            context.HttpContext.Response.Headers.RetryAfter = "60";
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Too many uploads"
            }) { StatusCode = StatusCodes.Status429TooManyRequests };
            return;
        }

        await next();
    }
}
