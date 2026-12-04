namespace FormBuilderWithAnalytics.src.Application.DTOs
{
    /// <summary>
    /// Ответ 201 на POST /api/forms: созданный черновик.
    /// </summary>
    public class FormCreatedDto
    {
        /// <summary>Id созданной формы.</summary>
        public Guid Id { get; set; }

        /// <summary>
        /// То же самое, что id. Оставлено для совместимости: текущий фронтенд
        /// читает именно это поле.
        /// </summary>
        public Guid FormId { get; set; }

        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }

        /// <summary>Всегда draft.</summary>
        public string Status { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
