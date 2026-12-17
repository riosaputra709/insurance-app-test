using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace InsuranceApp.Api.Extensions;

/// <summary>
/// Returns 413 ProblemDetails before model binding when Content-Length is over the limit.
/// Without it, an oversized multipart body fails inside form binding and becomes a plain 400.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RejectLargeRequestAttribute(long maxBytes) : Attribute, IAsyncResourceFilter
{
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var http = context.HttpContext;
        if (http.Request.ContentLength > maxBytes)
        {
            var problem = http.RequestServices.GetRequiredService<ProblemDetailsFactory>()
                .CreateProblemDetails(http, StatusCodes.Status413PayloadTooLarge,
                    detail: $"The request is larger than {maxBytes / (1024 * 1024)} MB.");
            context.Result = new ObjectResult(problem) { StatusCode = StatusCodes.Status413PayloadTooLarge };
            return;
        }

        await next();
    }
}
