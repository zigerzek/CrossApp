using Core;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Api.Infrastructure;

/// <summary>
/// Дод. завдання 3: окремий обробник, що перетворює <see cref="DomainException"/>
/// (порушення бізнес-правила, наприклад дубль SKU) на 409 Conflict у форматі ProblemDetails.
/// Повідомлення DomainException формує наш код, тому його безпечно показати клієнту.
/// </summary>
public sealed class DomainExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<DomainExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not DomainException domain)
            return false; // не наш виняток — передаємо наступному обробнику

        logger.LogWarning("Конфлікт бізнес-правила: {Message}", domain.Message);
        httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Конфлікт із поточним станом каталогу.",
                Detail = domain.Message,
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.10"
            }
        });
    }
}
