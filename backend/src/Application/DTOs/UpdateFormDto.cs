using System.ComponentModel.DataAnnotations;

namespace FormBuilderWithAnalytics.src.Application.DTOs
{
    /// <summary>
    /// Тело запроса PATCH /api/forms/{id}. Оба поля необязательны —
    /// обновляется только то, что реально передано в JSON; поле,
    /// отсутствующее в теле запроса, в базе не меняется.
    ///
    /// Упрощение: раз поле не пришло и раз оно пришло как null — для
    /// этого простого случая не различаем (оба трактуются как
    /// "не обновлять"). Если позже понадобится явно затирать описание
    /// в null, можно будет перейти на JsonPatch или обёртку Optional&lt;T&gt;.
    /// </summary>
    public class UpdateFormDto : IValidatableObject
    {
        /// <summary>
        /// Новое название. Если передано — после удаления пробелов по краям
        /// должно быть от 1 до 200 символов (пустое и из одних пробелов не
        /// принимается). Если не передано — название не меняется.
        /// </summary>
        public string? Title { get; set; }

        /// <summary>Новое описание, до 2000 символов.</summary>
        public string? Description { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (Title != null)
            {
                var title = Title.Trim();
                if (title.Length == 0)
                {
                    yield return new ValidationResult(
                        "Название не может быть пустым.",
                        new[] { nameof(Title) });
                }
                else if (title.Length > CreateFormDto.MaxTitleLength)
                {
                    yield return new ValidationResult(
                        $"Название не должно превышать {CreateFormDto.MaxTitleLength} символов.",
                        new[] { nameof(Title) });
                }
            }

            if (Description != null && Description.Length > CreateFormDto.MaxDescriptionLength)
            {
                yield return new ValidationResult(
                    $"Описание не должно превышать {CreateFormDto.MaxDescriptionLength} символов.",
                    new[] { nameof(Description) });
            }
        }
    }
}
