using InsuranceApp.Application.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace InsuranceApp.Api.Extensions;

public static class ResultExtensions
{
    /// <summary>Turns an application error into an RFC 7807 ProblemDetails response.</summary>
    public static IActionResult ToProblem(this ControllerBase controller, Error error)
    {
        if (error.Type == ErrorType.Validation)
        {
            var modelState = new ModelStateDictionary();
            foreach (var (field, messages) in error.ValidationErrors ?? new Dictionary<string, string[]>())
                foreach (var message in messages)
                    modelState.AddModelError(field, message);

            return controller.ValidationProblem(modelState);
        }

        var status = error.Type switch
        {
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.TooManyRequests => StatusCodes.Status429TooManyRequests,
            ErrorType.PayloadTooLarge => StatusCodes.Status413PayloadTooLarge,
            _ => StatusCodes.Status400BadRequest
        };

        return controller.Problem(detail: error.Message, statusCode: status);
    }
}
