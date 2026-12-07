namespace BokaTid.Api.Services;

public enum ResultStatus
{
    Ok,
    Created,
    BadRequest,
    Unauthorized,
    NotFound,
    Forbidden,
    Conflict
}

/// <summary>
/// Resultat från service-lagret. Controllern översätter status till HTTP-statuskod,
/// så att affärsreglerna kan testas utan HTTP.
/// </summary>
public record ServiceResult<T>(ResultStatus Status, T? Value = default, string? Error = null)
{
    public bool IsSuccess => Status is ResultStatus.Ok or ResultStatus.Created;

    public static ServiceResult<T> Ok(T value) => new(ResultStatus.Ok, value);
    public static ServiceResult<T> Created(T value) => new(ResultStatus.Created, value);
    public static ServiceResult<T> BadRequest(string error) => new(ResultStatus.BadRequest, Error: error);
    public static ServiceResult<T> Unauthorized(string error) => new(ResultStatus.Unauthorized, Error: error);
    public static ServiceResult<T> NotFound(string error = "Resursen hittades inte.") => new(ResultStatus.NotFound, Error: error);
    public static ServiceResult<T> Forbidden(string error = "Du har inte behörighet.") => new(ResultStatus.Forbidden, Error: error);
    public static ServiceResult<T> Conflict(string error) => new(ResultStatus.Conflict, Error: error);
}
