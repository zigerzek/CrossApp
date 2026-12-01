using FluentValidation;

namespace Api.Validation;

/// <summary>
/// Фільтр ендпоінта: знаходить аргумент типу <typeparamref name="T"/>, перевіряє його
/// зареєстрованим <see cref="IValidator{T}"/> і при помилках повертає 400 ValidationProblem
/// (RFC 9457 + словник errors). Обробник маршруту в такому разі навіть не викликається.
/// Підключення: <c>.AddEndpointFilter&lt;ValidationFilter&lt;SaveProductRequest&gt;&gt;()</c>.
/// </summary>
public sealed class ValidationFilter<T>(IValidator<T> validator) : IEndpointFilter where T : class
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        T? argument = context.Arguments.OfType<T>().FirstOrDefault();
        if (argument is null)
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["body"] = ["Тіло запиту обов'язкове."]
            });

        var result = await validator.ValidateAsync(argument, context.HttpContext.RequestAborted);
        if (result.IsValid)
            return await next(context);

        Dictionary<string, string[]> errors = result.Errors
            .GroupBy(e => e.PropertyName)
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray());
        return TypedResults.ValidationProblem(errors);
    }
}
