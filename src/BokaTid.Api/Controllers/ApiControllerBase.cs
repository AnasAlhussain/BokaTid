using BokaTid.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace BokaTid.Api.Controllers;

[ApiController]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    /// <summary>Översätter ett ServiceResult till rätt HTTP-svar. Fel returneras som ProblemDetails.</summary>
    protected ActionResult<T> ToActionResult<T>(ServiceResult<T> result, string? createdAtAction = null,
        Func<T, object>? routeValues = null)
    {
        return result.Status switch
        {
            ResultStatus.Ok => Ok(result.Value),
            ResultStatus.Created when createdAtAction is not null && routeValues is not null
                => CreatedAtAction(createdAtAction, routeValues(result.Value!), result.Value),
            ResultStatus.Created => StatusCode(StatusCodes.Status201Created, result.Value),
            ResultStatus.BadRequest => Problem(result.Error, statusCode: StatusCodes.Status400BadRequest),
            ResultStatus.Unauthorized => Problem(result.Error, statusCode: StatusCodes.Status401Unauthorized),
            ResultStatus.NotFound => Problem(result.Error, statusCode: StatusCodes.Status404NotFound),
            ResultStatus.Forbidden => Problem(result.Error, statusCode: StatusCodes.Status403Forbidden),
            ResultStatus.Conflict => Problem(result.Error, statusCode: StatusCodes.Status409Conflict),
            _ => Problem(statusCode: StatusCodes.Status500InternalServerError),
        };
    }
}
