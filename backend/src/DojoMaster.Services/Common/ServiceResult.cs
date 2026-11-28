namespace DojoMaster.Services.Common;

public static class HttpStatus
{
    public const int Ok = 200;
    public const int Created = 201;
    public const int NoContent = 204;
    public const int BadRequest = 400;
    public const int Unauthorized = 401;
    public const int Forbidden = 403;
    public const int NotFound = 404;
    public const int Conflict = 409;
}

public sealed record ServiceResult(
    bool IsSuccess,
    int StatusCode,
    ApiError? Error = null)
{
    public static ServiceResult Ok() => new(true, HttpStatus.Ok);

    public static ServiceResult NoContent() => new(true, HttpStatus.NoContent);

    public static ServiceResult Fail(int statusCode, string errorCode, string message) =>
        new(false, statusCode, new ApiError(errorCode, message));

    public static ServiceResult BadRequest(string errorCode, string message) =>
        Fail(HttpStatus.BadRequest, errorCode, message);

    public static ServiceResult Unauthorized(string errorCode, string message) =>
        Fail(HttpStatus.Unauthorized, errorCode, message);

    public static ServiceResult Forbidden(string message = "Você não tem permissão para acessar este recurso.") =>
        Fail(HttpStatus.Forbidden, "FORBIDDEN", message);

    public static ServiceResult NotFound(string errorCode, string message) =>
        Fail(HttpStatus.NotFound, errorCode, message);

    public static ServiceResult Conflict(string errorCode, string message) =>
        Fail(HttpStatus.Conflict, errorCode, message);
}

public sealed record ServiceResult<T>(
    bool IsSuccess,
    int StatusCode,
    T? Value = default,
    ApiError? Error = null,
    string? Location = null)
{
    public static ServiceResult<T> Ok(T value) =>
        new(true, HttpStatus.Ok, value);

    public static ServiceResult<T> Created(T value, string? location = null) =>
        new(true, HttpStatus.Created, value, null, location);

    public static ServiceResult<T> Fail(int statusCode, string errorCode, string message) =>
        new(false, statusCode, default, new ApiError(errorCode, message));

    public static ServiceResult<T> Fail(int statusCode, ApiError? error) =>
        new(false, statusCode, default, error);

    public static ServiceResult<T> BadRequest(string errorCode, string message) =>
        Fail(HttpStatus.BadRequest, errorCode, message);

    public static ServiceResult<T> Unauthorized(string errorCode, string message) =>
        Fail(HttpStatus.Unauthorized, errorCode, message);

    public static ServiceResult<T> UnauthorizedEmpty() =>
        new(false, HttpStatus.Unauthorized, default, null);

    public static ServiceResult<T> Forbidden(string message = "Você não tem permissão para acessar este recurso.") =>
        Fail(HttpStatus.Forbidden, "FORBIDDEN", message);

    public static ServiceResult<T> NotFound(string errorCode, string message) =>
        Fail(HttpStatus.NotFound, errorCode, message);

    public static ServiceResult<T> Conflict(string errorCode, string message) =>
        Fail(HttpStatus.Conflict, errorCode, message);
}
