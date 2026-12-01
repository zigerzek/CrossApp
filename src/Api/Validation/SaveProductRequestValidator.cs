using Api.Contracts;
using FluentValidation;

namespace Api.Validation;

/// <summary>
/// Правила вхідного DTO (дод. завдання 2 — FluentValidation).
/// Ключі помилок збігаються з назвами властивостей (Sku, Name, Unit, Quantity),
/// тому Blazor-форма зможе показати повідомлення біля відповідного поля.
/// </summary>
public sealed class SaveProductRequestValidator : AbstractValidator<SaveProductRequest>
{
    public const int SkuMaxLength = 32;
    public const int NameMaxLength = 200;
    public const int UnitMaxLength = 20;
    public const int QuantityMax = 1_000_000;

    public SaveProductRequestValidator()
    {
        RuleFor(x => x.Sku)
            .NotEmpty().WithMessage("Артикул обов'язковий.")
            .MaximumLength(SkuMaxLength).WithMessage($"Артикул — до {SkuMaxLength} символів.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage($"Назва обов'язкова, до {NameMaxLength} символів.")
            .MaximumLength(NameMaxLength).WithMessage($"Назва обов'язкова, до {NameMaxLength} символів.");

        RuleFor(x => x.Unit)
            .NotEmpty().WithMessage($"Одиниця виміру обов'язкова, до {UnitMaxLength} символів.")
            .MaximumLength(UnitMaxLength).WithMessage($"Одиниця виміру обов'язкова, до {UnitMaxLength} символів.");

        RuleFor(x => x.Quantity)
            .GreaterThanOrEqualTo(0).WithMessage("Кількість не може бути від'ємною.")
            .LessThanOrEqualTo(QuantityMax).WithMessage($"Кількість не може перевищувати {QuantityMax}.");
    }
}
