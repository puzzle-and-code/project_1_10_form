namespace FormBuilderWithAnalytics.src.Application.DTOs
{
    /// <summary>
    /// Одна форма в ответе GET /api/forms.
    /// </summary>
    public class FormListItemDto
    {
        public Guid Id { get; set; }
        public string Title { get; set; } = string.Empty;

        /// <summary>draft, published или closed.</summary>
        public string Status { get; set; } = string.Empty;

        /// <summary>Сколько ответов уже отправлено на форму.</summary>
        public int ResponsesCount { get; set; }

        /// <summary>Когда форму последний раз меняли (UTC).</summary>
        public DateTime UpdatedAt { get; set; }
    }
}
