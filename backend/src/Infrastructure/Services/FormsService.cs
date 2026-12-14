using System.Text.Json;
using AuthService.Infrastructure.Persistence;
using ClosedXML.Excel;
using FormBuilderWithAnalytics.src.Application.DTOs;
using FormBuilderWithAnalytics.src.Application.Interfaces;
using FormBuilderWithAnalytics.src.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace FormBuilderWithAnalytics.src.Infrastructure.Services
{
    public class FormsService : IFormsService
    {
        private readonly AppDbContext _context;

        public FormsService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<FormCreatedDto> CreateDraftAsync(CreateFormDto dto, Guid ownerId)
        {
            // Название уже проверено в CreateFormDto (не пустое, до 200 символов),
            // поэтому подмены на "Без названия" больше нет.
            var now = DateTime.UtcNow;
            var form = new Form
            {
                OwnerId = ownerId,
                Title = dto.Title!.Trim(),
                Description = dto.Description ?? string.Empty,
                Status = FormStatuses.Draft,
                CreatedAt = now,
                UpdatedAt = now
            };

            _context.Forms.Add(form);
            await _context.SaveChangesAsync();

            return new FormCreatedDto
            {
                Id = form.Id,
                FormId = form.Id,
                Title = form.Title,
                Description = form.Description,
                Status = form.Status,
                CreatedAt = form.CreatedAt,
                UpdatedAt = form.UpdatedAt
            };
        }

        public async Task<List<FormListItemDto>> GetUserFormsAsync(Guid userId)
        {
            // Только свои и неудалённые формы; недавно изменённые — сверху.
            // Id в конце сортировки нужен, чтобы порядок был стабильным при равных датах.
            return await _context.Forms
                .AsNoTracking()
                .Where(f => f.OwnerId == userId && f.DeletedAt == null)
                .OrderByDescending(f => f.UpdatedAt)
                .ThenByDescending(f => f.CreatedAt)
                .ThenBy(f => f.Id)
                .Select(f => new FormListItemDto
                {
                    Id = f.Id,
                    Title = f.Title,
                    Status = f.Status,
                    ResponsesCount = f.Responses.Count(),
                    UpdatedAt = f.UpdatedAt
                })
                .ToListAsync();
        }

        public async Task<FormDetailsDto?> PublishFormAsync(Guid formId, Guid ownerId)
        {
            var form = await OwnedForm(formId, ownerId);
            if (form == null || string.Equals(form.Status, FormStatuses.Closed, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            if (!form.Questions.Any(question => question.DeletedAt == null))
            {
                throw new InvalidOperationException("Добавьте хотя бы один вопрос перед публикацией.");
            }

            form.Status = FormStatuses.Published;
            form.PublishedAt ??= DateTime.UtcNow;
            form.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return await GetFormWithQuestionsAsync(formId, ownerId);
        }

        public async Task<FormDetailsDto?> CloseFormAsync(Guid formId, Guid ownerId)
        {
            var form = await OwnedForm(formId, ownerId);
            if (form == null || !string.Equals(form.Status, FormStatuses.Published, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            form.Status = FormStatuses.Closed;
            form.ClosedAt = DateTime.UtcNow;
            form.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return await GetFormWithQuestionsAsync(formId, ownerId);
        }

        public async Task<bool> DeleteFormAsync(Guid formId, Guid ownerId)
        {
            var form = await _context.Forms
                .FirstOrDefaultAsync(item => item.Id == formId && item.OwnerId == ownerId && item.DeletedAt == null);
            if (form == null)
            {
                return false;
            }

            var now = DateTime.UtcNow;
            form.DeletedAt = now;
            form.UpdatedAt = now;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<string?> GetFormStatusAsync(Guid formId)
        {
            return await _context.Forms
                .AsNoTracking()
                .Where(item => item.Id == formId && item.DeletedAt == null)
                .Select(item => item.Status)
                .FirstOrDefaultAsync();
        }

        public async Task<IReadOnlyList<FormResponseReportDto>?> GetResponsesAsync(Guid formId, Guid ownerId)
        {
            var exists = await _context.Forms.AnyAsync(item => item.Id == formId && item.OwnerId == ownerId && item.DeletedAt == null);
            if (!exists)
            {
                return null;
            }

            var responses = await _context.Responses
                .AsNoTracking()
                .Where(item => item.FormId == formId)
                .Include(item => item.Answers)
                    .ThenInclude(answer => answer.Question)
                .Include(item => item.Answers)
                    .ThenInclude(answer => answer.Option)
                .OrderBy(item => item.SubmittedAt)
                .ToListAsync();

            return responses.Select(item => new FormResponseReportDto
            {
                ResponseId = item.Id,
                RespondentName = item.RespondentName ?? string.Empty,
                SubmittedAt = item.SubmittedAt,
                Answers = item.Answers
                    .GroupBy(answer => answer.QuestionId)
                    .Select(group =>
                    {
                        var question = group.First().Question;
                        var values = group.Select(answer =>
                            answer.Option?.Text
                            ?? answer.ValueText
                            ?? answer.ValueNumber?.ToString()
                            ?? string.Empty);
                        return new ReportAnswerDto
                        {
                            QuestionId = group.Key,
                            QuestionText = question?.Text ?? string.Empty,
                            SortOrder = question?.SortOrder ?? 0,
                            Value = string.Join(", ", values.Where(value => value.Length > 0))
                        };
                    })
                    .OrderBy(answer => answer.SortOrder)
                    .ToList()
            }).ToList();
        }

        public async Task<ExportResponsesResult> ExportResponsesExcelAsync(Guid formId, Guid ownerId)
        {
            var form = await _context.Forms
                .AsNoTracking()
                .Where(f => f.Id == formId && f.OwnerId == ownerId && f.DeletedAt == null)
                .Include(f => f.Questions.Where(q => q.DeletedAt == null))
                .FirstOrDefaultAsync();

            if (form == null)
            {
                return new ExportResponsesResult(null, "Форма не найдена.", IsNotFound: true);
            }

            if (!string.Equals(form.Status, FormStatuses.Closed, StringComparison.OrdinalIgnoreCase))
            {
                return new ExportResponsesResult(
                    null,
                    "Выгрузка ответов доступна только для завершённой формы (статус closed).",
                    IsBadRequest: true);
            }

            var orderedQuestions = form.Questions
                .OrderBy(q => q.SortOrder)
                .ToList();

            var responses = await _context.Responses
                .AsNoTracking()
                .Where(r => r.FormId == formId)
                .Include(r => r.Answers)
                    .ThenInclude(a => a.Question)
                .Include(r => r.Answers)
                    .ThenInclude(a => a.Option)
                .OrderBy(r => r.SubmittedAt)
                .ToListAsync();

            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Responses");

            worksheet.Cell(1, 1).Value = "ResponseId";
            worksheet.Cell(1, 2).Value = "RespondentName";
            worksheet.Cell(1, 3).Value = "SubmittedAt";

            for (var i = 0; i < orderedQuestions.Count; i++)
            {
                worksheet.Cell(1, 4 + i).Value = orderedQuestions[i].Text;
            }

            for (var rowIndex = 0; rowIndex < responses.Count; rowIndex++)
            {
                var response = responses[rowIndex];
                var excelRow = rowIndex + 2;

                worksheet.Cell(excelRow, 1).Value = response.Id.ToString();
                worksheet.Cell(excelRow, 2).Value = response.RespondentName ?? string.Empty;
                worksheet.Cell(excelRow, 3).Value = response.SubmittedAt.ToString("yyyy-MM-dd HH:mm:ss 'UTC'");

                var answersByQuestion = response.Answers
                    .GroupBy(a => a.QuestionId)
                    .ToDictionary(
                        g => g.Key,
                        g => string.Join(", ", g
                            .Select(a => a.Option?.Text
                                      ?? a.ValueText
                                      ?? a.ValueNumber?.ToString()
                                      ?? string.Empty)
                            .Where(v => v.Length > 0)));

                for (var qIndex = 0; qIndex < orderedQuestions.Count; qIndex++)
                {
                    var questionId = orderedQuestions[qIndex].Id;
                    answersByQuestion.TryGetValue(questionId, out var cellValue);
                    worksheet.Cell(excelRow, 4 + qIndex).Value = cellValue ?? string.Empty;
                }
            }

            worksheet.Columns().AdjustToContents();

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return new ExportResponsesResult(stream.ToArray(), null);
        }

        private Task<Form?> OwnedForm(Guid formId, Guid ownerId)
        {
            return _context.Forms
                .Include(item => item.Questions)
                .FirstOrDefaultAsync(item => item.Id == formId && item.OwnerId == ownerId && item.DeletedAt == null);
        }

        public async Task<FormDetailsDto?> GetFormWithQuestionsAsync(Guid formId, Guid ownerId)
        {
            var form = await _context.Forms
                .Where(f => f.Id == formId && f.OwnerId == ownerId && f.DeletedAt == null)
                .Include(f => f.Questions.Where(q => q.DeletedAt == null))
                    .ThenInclude(q => q.Options.Where(o => o.DeletedAt == null))
                .FirstOrDefaultAsync();

            if (form == null)
            {
                return null;
            }

            return new FormDetailsDto
            {
                Id = form.Id,
                Title = form.Title,
                Description = form.Description,
                Status = form.Status,
                CreatedAt = form.CreatedAt,
                Questions = form.Questions
                    .OrderBy(q => q.SortOrder)
                    .Select(q => new QuestionDto
                    {
                        Id = q.Id,
                        Text = q.Text,
                        Type = q.Type,
                        IsRequired = q.IsRequired,
                        SortOrder = q.SortOrder,
                        Options = q.Options
                            .OrderBy(o => o.SortOrder)
                            .Select(o => new OptionDto
                            {
                                Id = o.Id,
                                Text = o.Text,
                                SortOrder = o.SortOrder
                            })
                            .ToList()
                    })
                    .ToList()
            };
        }

        public async Task<FormDto?> UpdateFormAsync(Guid formId, Guid ownerId, UpdateFormDto dto)
        {
            var form = await _context.Forms
                .FirstOrDefaultAsync(f => f.Id == formId && f.OwnerId == ownerId && f.DeletedAt == null);

            if (form == null)
            {
                return null;
            }

            if (dto.Title != null)
            {
                form.Title = dto.Title.Trim();
            }

            if (dto.Description != null)
            {
                form.Description = dto.Description;
            }

            form.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            return new FormDto
            {
                Id = form.Id,
                Title = form.Title,
                Description = form.Description,
                Status = form.Status,
                CreatedAt = form.CreatedAt,
                UpdatedAt = form.UpdatedAt
            };
        }

        public async Task<PublicFormDto?> GetPublicFormAsync(Guid formId)
        {
            var form = await _context.Forms
                .AsNoTracking()
                .Where(f => f.Id == formId
                            && f.DeletedAt == null
                            && f.Status == FormStatuses.Published)
                .Include(f => f.Questions.Where(q => q.DeletedAt == null))
                    .ThenInclude(q => q.Options.Where(o => o.DeletedAt == null))
                .FirstOrDefaultAsync();

            if (form == null)
            {
                return null;
            }

            return new PublicFormDto
            {
                Id = form.Id,
                Title = form.Title,
                Description = form.Description,
                Questions = form.Questions
                    .OrderBy(q => q.SortOrder)
                    .Select(q => new QuestionDto
                    {
                        Id = q.Id,
                        Text = q.Text,
                        Type = q.Type,
                        IsRequired = q.IsRequired,
                        SortOrder = q.SortOrder,
                        Options = q.Options
                            .OrderBy(o => o.SortOrder)
                            .Select(o => new OptionDto
                            {
                                Id = o.Id,
                                Text = o.Text,
                                SortOrder = o.SortOrder
                            })
                            .ToList()
                    })
                    .ToList()
            };
        }

        public async Task<SubmitResponseResult> SubmitResponseAsync(Guid formId, List<SubmitAnswerItemDto>? answers, string? respondentName = null)
        {
            var form = await _context.Forms
                .AsNoTracking()
                .Where(f => f.Id == formId && f.DeletedAt == null)
                .Include(f => f.Questions.Where(q => q.DeletedAt == null))
                    .ThenInclude(q => q.Options.Where(o => o.DeletedAt == null))
                .FirstOrDefaultAsync();

            if (form == null)
            {
                return new SubmitResponseResult(null, "Форма не найдена.", IsNotFound: true);
            }

            if (string.Equals(form.Status, FormStatuses.Closed, StringComparison.OrdinalIgnoreCase))
            {
                return new SubmitResponseResult(null, "Сбор ответов по этой форме завершён.", IsBadRequest: true);
            }

            if (!string.Equals(form.Status, FormStatuses.Published, StringComparison.OrdinalIgnoreCase))
            {
                return new SubmitResponseResult(null, "Форма недоступна для заполнения.", IsNotFound: true);
            }

            if (answers == null)
            {
                return new SubmitResponseResult(null, "Тело запроса должно содержать массив ответов.", IsBadRequest: true);
            }

            var activeQuestions = form.Questions.ToDictionary(q => q.Id);
            var answersByQuestion = new Dictionary<Guid, List<SubmitAnswerItemDto>>();

            foreach (var item in answers)
            {
                if (item.QuestionId == Guid.Empty || !activeQuestions.TryGetValue(item.QuestionId, out var question))
                {
                    return new SubmitResponseResult(
                        null,
                        $"Вопрос '{item.QuestionId}' не принадлежит форме или был удалён.",
                        IsBadRequest: true);
                }

                if (!answersByQuestion.TryGetValue(question.Id, out var list))
                {
                    list = new List<SubmitAnswerItemDto>();
                    answersByQuestion[question.Id] = list;
                }
                list.Add(item);
            }

            var answersToInsert = new List<Answer>();
            var responseId = Guid.NewGuid();
            var submittedAt = DateTime.UtcNow;

            foreach (var question in form.Questions.OrderBy(q => q.SortOrder))
            {
                answersByQuestion.TryGetValue(question.Id, out var submittedItems);
                var validOptions = question.Options.ToDictionary(o => o.Id);

                switch (question.Type)
                {
                    case QuestionTypes.ShortText:
                        {
                            if (submittedItems is { Count: > 1 })
                            {
                                return new SubmitResponseResult(
                                    null,
                                    $"Для текстового вопроса '{question.Text}' передано несколько ответов.",
                                    IsBadRequest: true);
                            }

                            var first = submittedItems?.FirstOrDefault();
                            var text = first?.ValueText;

                            if (string.IsNullOrWhiteSpace(text))
                            {
                                if (question.IsRequired)
                                {
                                    return new SubmitResponseResult(
                                        null,
                                        $"Обязательный вопрос '{question.Text}' не заполнен.",
                                        IsBadRequest: true);
                                }
                                break;
                            }

                            if (text.Length > 1500)
                            {
                                return new SubmitResponseResult(
                                    null,
                                    $"Ответ на вопрос '{question.Text}' превышает 1500 символов.",
                                    IsBadRequest: true);
                            }

                            answersToInsert.Add(new Answer
                            {
                                ResponseId = responseId,
                                QuestionId = question.Id,
                                ValueText = text
                            });
                            break;
                        }

                    case QuestionTypes.Number:
                        {
                            if (submittedItems is { Count: > 1 })
                            {
                                return new SubmitResponseResult(
                                    null,
                                    $"Для числового вопроса '{question.Text}' передано несколько ответов.",
                                    IsBadRequest: true);
                            }

                            var first = submittedItems?.FirstOrDefault();

                            // Если в числовой вопрос передана нецелая строка (например, "abc" или "3.14")
                            if (first?.ValueText != null)
                            {
                                if (!int.TryParse(first.ValueText.Trim(), out var parsedFromText))
                                {
                                    return new SubmitResponseResult(
                                        null,
                                        $"Для числового вопроса '{question.Text}' ожидается целое число.",
                                        IsBadRequest: true);
                                }

                                answersToInsert.Add(new Answer
                                {
                                    ResponseId = responseId,
                                    QuestionId = question.Id,
                                    ValueNumber = parsedFromText
                                });
                                break;
                            }

                            if (first?.ValueNumber == null || first.ValueNumber.Value.ValueKind == JsonValueKind.Null)
                            {
                                if (question.IsRequired)
                                {
                                    return new SubmitResponseResult(
                                        null,
                                        $"Обязательный числовой вопрос '{question.Text}' не заполнен.",
                                        IsBadRequest: true);
                                }
                                break;
                            }

                            var el = first.ValueNumber.Value;
                            if (el.ValueKind != JsonValueKind.Number || !el.TryGetInt32(out var numValue))
                            {
                                return new SubmitResponseResult(
                                    null,
                                    $"Некорректное целое число для вопроса '{question.Text}'.",
                                    IsBadRequest: true);
                            }

                            answersToInsert.Add(new Answer
                            {
                                ResponseId = responseId,
                                QuestionId = question.Id,
                                ValueNumber = numValue
                            });
                            break;
                        }

                    case QuestionTypes.SingleChoice:
                        {
                            var selectedIds = new List<Guid>();
                            if (submittedItems != null)
                            {
                                foreach (var item in submittedItems)
                                {
                                    if (item.OptionId.HasValue)
                                    {
                                        selectedIds.Add(item.OptionId.Value);
                                    }
                                    if (item.OptionIds != null)
                                    {
                                        selectedIds.AddRange(item.OptionIds);
                                    }
                                }
                            }

                            if (selectedIds.Count == 0)
                            {
                                if (question.IsRequired)
                                {
                                    return new SubmitResponseResult(
                                        null,
                                        $"Для обязательного вопроса '{question.Text}' нужно выбрать вариант.",
                                        IsBadRequest: true);
                                }
                                break;
                            }

                            if (selectedIds.Count != 1)
                            {
                                return new SubmitResponseResult(
                                    null,
                                    $"Для вопроса '{question.Text}' допускается ровно один вариант.",
                                    IsBadRequest: true);
                            }

                            var optionId = selectedIds[0];
                            if (optionId == Guid.Empty || !validOptions.ContainsKey(optionId))
                            {
                                return new SubmitResponseResult(
                                    null,
                                    $"Вариант '{optionId}' не существует или недоступен для вопроса '{question.Text}'.",
                                    IsBadRequest: true);
                            }

                            answersToInsert.Add(new Answer
                            {
                                ResponseId = responseId,
                                QuestionId = question.Id,
                                OptionId = optionId
                            });
                            break;
                        }

                    case QuestionTypes.MultiChoice:
                        {
                            var selectedIds = new List<Guid>();
                            if (submittedItems != null)
                            {
                                foreach (var item in submittedItems)
                                {
                                    if (item.OptionId.HasValue)
                                    {
                                        selectedIds.Add(item.OptionId.Value);
                                    }
                                    if (item.OptionIds != null)
                                    {
                                        selectedIds.AddRange(item.OptionIds);
                                    }
                                }
                            }

                            var distinctOptionIds = selectedIds.Distinct().ToList();

                            if (distinctOptionIds.Count == 0)
                            {
                                if (question.IsRequired)
                                {
                                    return new SubmitResponseResult(
                                        null,
                                        $"Для обязательного вопроса '{question.Text}' нужно выбрать хотя бы один вариант.",
                                        IsBadRequest: true);
                                }
                                break;
                            }

                            foreach (var optionId in distinctOptionIds)
                            {
                                if (optionId == Guid.Empty || !validOptions.ContainsKey(optionId))
                                {
                                    return new SubmitResponseResult(
                                        null,
                                        $"Вариант '{optionId}' не существует или недоступен для вопроса '{question.Text}'.",
                                        IsBadRequest: true);
                                }

                                answersToInsert.Add(new Answer
                                {
                                    ResponseId = responseId,
                                    QuestionId = question.Id,
                                    OptionId = optionId
                                });
                            }
                            break;
                        }
                }
            }

            var response = new Response
            {
                Id = responseId,
                FormId = form.Id,
                SubmittedAt = submittedAt,
                RespondentName = string.IsNullOrWhiteSpace(respondentName) ? null : respondentName.Trim(),
                Answers = answersToInsert
            };

            _context.Responses.Add(response);
            await _context.SaveChangesAsync();

            var responsesCount = await _context.Responses
                .CountAsync(r => r.FormId == form.Id);

            return new SubmitResponseResult(
                new CreateResponseResultDto
                {
                    ResponseId = response.Id,
                    SubmittedAt = response.SubmittedAt,
                    ResponsesCount = responsesCount
                },
                null);
        }
    }
}