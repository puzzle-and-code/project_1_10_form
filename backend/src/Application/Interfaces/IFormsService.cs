using FormBuilderWithAnalytics.src.Application.DTOs;

namespace FormBuilderWithAnalytics.src.Application.Interfaces
{
    public interface IFormsService
    {
        Task<FormCreatedDto> CreateDraftAsync(CreateFormDto dto, Guid ownerId);
        Task<FormDetailsDto?> PublishFormAsync(Guid formId, Guid ownerId);
        Task<FormDetailsDto?> CloseFormAsync(Guid formId, Guid ownerId);
        Task<bool> DeleteFormAsync(Guid formId, Guid ownerId);
        Task<List<FormListItemDto>> GetUserFormsAsync(Guid userId);
        Task<FormDetailsDto?> GetFormWithQuestionsAsync(Guid formId, Guid ownerId);
        Task<FormDto?> UpdateFormAsync(Guid formId, Guid ownerId, UpdateFormDto dto);
        Task<PublicFormDto?> GetPublicFormAsync(Guid formId);
        Task<string?> GetFormStatusAsync(Guid formId);
        Task<IReadOnlyList<FormResponseReportDto>?> GetResponsesAsync(Guid formId, Guid ownerId);
        Task<SubmitResponseResult> SubmitResponseAsync(Guid formId, List<SubmitAnswerItemDto>? answers, string? respondentName = null);
        Task<ExportResponsesResult> ExportResponsesExcelAsync(Guid formId, Guid ownerId);
    }

    public record SubmitResponseResult(
        CreateResponseResultDto? Data,
        string? ErrorMessage,
        bool IsNotFound = false,
        bool IsBadRequest = false);

    public record ExportResponsesResult(
        byte[]? Content,
        string? ErrorMessage,
        bool IsNotFound = false,
        bool IsBadRequest = false);
}