using DojoMaster.Services.Common;
using Microsoft.AspNetCore.Mvc;

namespace DojoMaster.Api.Controllers;

[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected IActionResult FromResult(ServiceResult result)
    {
        if (result.IsSuccess)
        {
            return result.StatusCode switch
            {
                StatusCodes.Status204NoContent => NoContent(),
                StatusCodes.Status200OK => Ok(),
                _ => StatusCode(result.StatusCode)
            };
        }

        return result.Error is null
            ? StatusCode(result.StatusCode)
            : StatusCode(result.StatusCode, result.Error);
    }

    protected IActionResult FromResult<T>(ServiceResult<T> result)
    {
        if (result.IsSuccess)
        {
            return result.StatusCode switch
            {
                StatusCodes.Status201Created when !string.IsNullOrWhiteSpace(result.Location) =>
                    Created(result.Location, result.Value),
                StatusCodes.Status201Created => StatusCode(StatusCodes.Status201Created, result.Value),
                StatusCodes.Status204NoContent => NoContent(),
                StatusCodes.Status200OK => Ok(result.Value),
                _ => StatusCode(result.StatusCode, result.Value)
            };
        }

        return result.Error is null
            ? StatusCode(result.StatusCode)
            : StatusCode(result.StatusCode, result.Error);
    }

    protected string ResolveClientIp() =>
        HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";
}
