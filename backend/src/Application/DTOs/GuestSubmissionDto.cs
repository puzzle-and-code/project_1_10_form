using System.Text.Json;

namespace FormBuilderWithAnalytics.src.Application.DTOs
{
    public class GuestSubmissionDto
    {
        public string? SubmissionId { get; set; }
        public string? RespondentName { get; set; }
        public List<GuestAnswerDto>? Answers { get; set; }
    }

    public class GuestAnswerDto
    {
        public Guid QuestionId { get; set; }
        public JsonElement Value { get; set; }
    }
}
