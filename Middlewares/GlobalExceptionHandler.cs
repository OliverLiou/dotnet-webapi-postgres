using Microsoft.AspNetCore.Diagnostics;
using DotnetWebapiPostgres.DTOs.Responses;

namespace DotnetWebapiPostgres.Middlewares
{
    public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
    {
        private static readonly ErrorResponse DefaultErrorResponse = new() { Message = "伺服器發生內部錯誤，請聯繫系統管理員。" };
        private readonly ILogger<GlobalExceptionHandler> _logger = logger;

        public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
        {
            _logger.LogError(
                exception,
                "Unhandled exception while processing {Method} {Path}",
                httpContext.Request.Method,
                httpContext.Request.Path);

            if (httpContext.Response.HasStarted)
                return false;

            httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;

            await httpContext.Response.WriteAsJsonAsync(DefaultErrorResponse, cancellationToken);
            return true;
        }
    }
}

