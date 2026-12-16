using CustomerImport.Application.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace CustomerImport.Api.Errors;

/// <summary>
/// Tüm istisnaları RFC 7807 (ProblemDetails) yanıtına çevirir. İç ayrıntılar (yığın izi, SQL)
/// istemciye sızdırılmaz; ayrıntılar yalnızca sunucu günlüğüne yazılır.
/// </summary>
public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title, detail) = exception switch
        {
            ImportValidationException validation => (StatusCodes.Status400BadRequest, "Geçersiz istek", validation.Message),
            ImportJobNotFoundException notFound => (StatusCodes.Status404NotFound, "Kayıt bulunamadı", notFound.Message),
            _ => (StatusCodes.Status500InternalServerError, "Sunucu hatası", "Beklenmeyen bir hata oluştu.")
        };

        if (status == StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "İstek işlenirken beklenmeyen hata oluştu");
        }

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path
        };

        httpContext.Response.StatusCode = status;
        httpContext.Response.ContentType = "application/problem+json";
        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
        return true;
    }
}
