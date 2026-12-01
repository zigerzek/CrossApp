using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Api.Infrastructure;

/// <summary>
/// Останній рубіж: будь-який інший виняток стає ProblemDetails без stack trace,
/// шляхів із диска й тексту внутрішнього винятку. Деталі пишуться лише в лог сервера.
/// <list type="bullet">
/// <item>BadHttpRequestException (порожнє тіло, кривий JSON, "quantity":"abc", не той Content-Type) → 400/415;</item>
/// <item>ArgumentException (інваріант домену з Goods.Create) → 400;</item>
/// <item>усе інше → 500 з загальним текстом.</item>
/// </list>
/// </summary>
public sealed class ApiExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        (int status, string title, string? detail) = exception switch
        {
            BadHttpRequestException bad => (bad.StatusCode, "Некоректний запит.",
                bad.StatusCode == StatusCodes.Status415UnsupportedMediaType
                    ? "Очікується Content-Type: application/json."
                    : "Тіло запиту відсутнє або не є коректним JSON потрібної структури (перевірте типи полів)."),
            ArgumentException arg => (StatusCodes.Status400BadRequest, "Дані порушують правила домену.", arg.Message),
            _ => (StatusCodes.Status500InternalServerError, "Внутрішня помилка сервера.",
                "Сталася неочікувана помилка. Повторіть запит пізніше або зверніться до адміністратора.")
        };

        if (status >= 500)
            logger.LogError(exception, "Необроблений виняток для {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
        else
            logger.LogInformation("Відхилено запит {Method} {Path}: {Status}", httpContext.Request.Method, httpContext.Request.Path, status);

        httpContext.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails { Status = status, Title = title, Detail = detail }
        });
    }
}
