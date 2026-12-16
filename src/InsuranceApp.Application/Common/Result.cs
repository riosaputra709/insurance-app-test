using System.Text.Json;
using FluentValidation.Results;

namespace InsuranceApp.Application.Common;

public enum ErrorType
{
    Validation,
    Unauthorized,
    Forbidden,
    NotFound,
    Conflict,
    TooManyRequests,
    PayloadTooLarge
}

public sealed record Error(ErrorType Type, string Message, IReadOnlyDictionary<string, string[]>? ValidationErrors = null)
{
    public static Error Unauthorized(string message) => new(ErrorType.Unauthorized, message);
    public static Error NotFound(string message) => new(ErrorType.NotFound, message);
    public static Error Conflict(string message) => new(ErrorType.Conflict, message);
    public static Error TooManyRequests(string message) => new(ErrorType.TooManyRequests, message);
    public static Error PayloadTooLarge(string message) => new(ErrorType.PayloadTooLarge, message);

    public static Error Validation(string field, string message) =>
        new(ErrorType.Validation, "One or more validation errors occurred.",
            new Dictionary<string, string[]> { [CamelCase(field)] = [message] });

    /// <summary>Groups FluentValidation failures by field. Keys are camelCase, like the JSON body.</summary>
    public static Error Validation(ValidationResult result) =>
        new(ErrorType.Validation, "One or more validation errors occurred.",
            result.Errors
                .GroupBy(e => CamelCase(e.PropertyName))
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray()));

    private static string CamelCase(string name) => JsonNamingPolicy.CamelCase.ConvertName(name);
}

public class Result
{
    protected Result(Error? error) => Error = error;

    public Error? Error { get; }
    public bool IsSuccess => Error is null;

    public static Result Success() => new(null);
    public static Result Failure(Error error) => new(error);

    public static implicit operator Result(Error error) => Failure(error);
}

public sealed class Result<T> : Result
{
    private readonly T? _value;

    private Result(T value) : base(null) => _value = value;
    private Result(Error error) : base(error) { }

    public T Value => IsSuccess ? _value! : throw new InvalidOperationException("Result has no value on failure.");

    public static implicit operator Result<T>(T value) => new(value);
    public static implicit operator Result<T>(Error error) => new(error);
}
