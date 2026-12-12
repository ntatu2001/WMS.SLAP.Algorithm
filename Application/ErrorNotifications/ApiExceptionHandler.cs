using Microsoft.AspNetCore.Diagnostics;
using WMS.SLAP.Algorithm.Application.Exceptions;
using WMS.SLAP.Algorithm.Domain.Exceptions;

namespace WMS.SLAP.Algorithm.Application.ErrorNotifications
{
    /// <summary>
    /// Turns exceptions into JSON <see cref="ErrorResponse"/> bodies with a meaningful status code:
    /// 400 for invalid scheduling input, 404 for missing entities, 500 for anything unexpected.
    /// </summary>
    public class ApiExceptionHandler : IExceptionHandler
    {
        private readonly ILogger<ApiExceptionHandler> _logger;
        private readonly IHostEnvironment _environment;

        public ApiExceptionHandler(ILogger<ApiExceptionHandler> logger, IHostEnvironment environment)
        {
            _logger = logger;
            _environment = environment;
        }

        public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
        {
            (int status, ErrorResponse body) = exception switch
            {
                SchedulingException ex => (StatusCodes.Status400BadRequest, new ErrorResponse(ex.Code, ex.Message, ex.Detail ?? string.Empty)),
                EntityNotFoundException ex => (StatusCodes.Status404NotFound, new ErrorResponse(ex)),
                _ => (StatusCodes.Status500InternalServerError, new ErrorResponse(
                        "Unexpected",
                        "Đã xảy ra lỗi không mong muốn khi xử lý yêu cầu.",
                        _environment.IsDevelopment() ? exception.Message : string.Empty))
            };

            if (status >= 500)
                _logger.LogError(exception, "Unhandled error while processing {Path}", httpContext.Request.Path);
            else
                _logger.LogInformation("Request {Path} rejected: {Message}", httpContext.Request.Path, exception.Message);

            httpContext.Response.StatusCode = status;
            await httpContext.Response.WriteAsJsonAsync(body, cancellationToken);
            return true;
        }
    }
}
