using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace FormBuilderWithAnalytics.src.Application.DTOs
{
    /// <summary>
    /// Данные для регистрации. Корректность полей проверяется автоматически
    /// ещё до вызова метода контроллера ([ApiController]): если что-то не
    /// прошло валидацию, клиент сразу получает 400 со списком ошибок по полям.
    /// </summary>
    public class RegisterDto : IValidatableObject
    {
        /// <summary>
        /// Логин: 3–255 символов, латиница, цифры и . _ @ -
        /// Символ @ оставлен, чтобы старые аккаунты с email могли войти.
        /// </summary>
        [JsonPropertyName("login")]
        [Required(ErrorMessage = "Логин обязателен")]
        [StringLength(255, MinimumLength = 3, ErrorMessage = "Логин должен быть от 3 до 255 символов")]
        [RegularExpression(
            @"^[a-zA-Z0-9._@-]+$",
            ErrorMessage = "Логин может содержать латиницу, цифры и символы . _ @ -")]
        public string Login { get; set; } = string.Empty;

        /// <summary>
        /// Пароль: от 8 до 72 символов (72 — предел, который учитывает BCrypt),
        /// хотя бы одна буква и одна цифра, без пробельных символов и без кириллицы.
        /// </summary>
        [JsonPropertyName("password")]
        [Required(ErrorMessage = "Пароль обязателен")]
        [StringLength(72, MinimumLength = 8, ErrorMessage = "Пароль должен быть от 8 до 72 символов")]
        public string Password { get; set; } = string.Empty;

        /// <summary>
        /// Имя для шапки. Лимит 100 символов совпадает с колонкой
        /// display_name в таблице users.
        /// </summary>
        [JsonPropertyName("display_name")]
        [Required(ErrorMessage = "Имя обязательно")]
        [StringLength(100, ErrorMessage = "Имя не должно превышать 100 символов")]
        public string DisplayName { get; set; } = string.Empty;

        // Кириллица: основной блок, дополнение, расширенные блоки (те же, что проверяет фронтенд).
        private static readonly Regex CyrillicRegex =
            new(@"[\u0400-\u052F\u1C80-\u1C8F\u2DE0-\u2DFF\uA640-\uA69F]", RegexOptions.Compiled);

        /// <summary>
        /// Правила состава пароля. Длина и обязательность проверяются атрибутами
        /// выше; сюда доходим, только если они прошли.
        /// </summary>
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            var key = new[] { nameof(Password) };

            if (Password.Any(char.IsWhiteSpace))
            {
                yield return new ValidationResult("Пароль не должен содержать пробельные символы.", key);
            }

            if (CyrillicRegex.IsMatch(Password))
            {
                yield return new ValidationResult("Пароль не должен содержать кириллицу.", key);
            }

            if (!Password.Any(char.IsLetter))
            {
                yield return new ValidationResult("Пароль должен содержать хотя бы одну букву.", key);
            }

            if (!Password.Any(c => c >= '0' && c <= '9'))
            {
                yield return new ValidationResult("Пароль должен содержать хотя бы одну цифру.", key);
            }
        }
    }
}
