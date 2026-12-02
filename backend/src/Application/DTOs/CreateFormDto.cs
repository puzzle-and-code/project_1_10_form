using System.ComponentModel.DataAnnotations;

namespace FormBuilderWithAnalytics.src.Application.DTOs
{
    /// <summary>
    /// Тело запроса POST /api/forms — новый черновик формы. Проверка срабатывает
    /// автоматически ([ApiController]): при ошибках клиент получает 400 со
    /// списком сообщений по полям, форма в базе не создаётся.
    /// </summary>
    public class CreateFormDto : IValidatableObject
    {
        // Ограничения из задачи (и из колонок таблицы forms). Править только здесь.
        public const int MaxTitleLength = 200;
        public const int MaxDescriptionLength = 2000;

        /// <summary>
        /// Название формы. Обязательно; после удаления пробелов по краям
        /// должно быть от 1 до 200 символов.
        /// </summary>
        /// <example>Опрос студентов</example>
        public string? Title { get; set; }

        /// <summary>
        /// Описание формы, до 2000 символов. Можно не передавать.
        /// </summary>
        /// <example>Короткий опрос про учебу</example>
        public string? Description { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            var title = Title?.Trim();
            if (string.IsNullOrEmpty(title))
            {
                yield return new ValidationResult(
                    "Название формы обязательно.",
                    new[] { nameof(Title) });
            }
            else if (title.Length > MaxTitleLength)
            {
                yield return new ValidationResult(
                    $"Название не должно превышать {MaxTitleLength} символов.",
                    new[] { nameof(Title) });
            }

            if (Description != null && Description.Length > MaxDescriptionLength)
            {
                yield return new ValidationResult(
                    $"Описание не должно превышать {MaxDescriptionLength} символов.",
                    new[] { nameof(Description) });
            }
        }
    }
}
