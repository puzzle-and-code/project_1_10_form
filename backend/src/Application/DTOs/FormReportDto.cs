namespace FormBuilderWithAnalytics.src.Application.DTOs
{
    public class FormResponseReportDto
    {
        public Guid ResponseId { get; set; }
        public string RespondentName { get; set; } = string.Empty;
        public DateTime SubmittedAt { get; set; }
        public List<ReportAnswerDto> Answers { get; set; } = new();
    }

    public class ReportAnswerDto
    {
        public Guid QuestionId { get; set; }
        public string QuestionText { get; set; } = string.Empty;
        public int SortOrder { get; set; }
        public string Value { get; set; } = string.Empty;
    }
}
