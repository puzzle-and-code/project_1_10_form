using System.Text.Json;
using FormBuilderWithAnalytics.src.Application.DTOs;
using FormBuilderWithAnalytics.src.Application.Interfaces;
using FormBuilderWithAnalytics.src.Domain.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FormBuilderWithAnalytics.src.Api.Controllers;

[ApiController]
[Route("api/public/forms")]
[AllowAnonymous]
public class PublicFormsController : ControllerBase
{
    private readonly IFormsService _formsService;

    public PublicFormsController(IFormsService formsService)
    {
        _formsService = formsService;
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id)
    {
        var unavailable = await Unavailable(id);
        if (unavailable != null)
        {
            return unavailable;
        }

        var form = await _formsService.GetPublicFormAsync(id);
        if (form == null)
        {
            return NotFound(new { message = "Форма не найдена или ещё не опубликована." });
        }

        return Ok(new
        {
            id = form.Id,
            title = form.Title,
            description = form.Description,
            status = FormStatuses.Published,
            questions = form.Questions
        });
    }

    [HttpPost("{id:guid}/responses")]
    public async Task<IActionResult> Submit(Guid id, [FromBody] GuestSubmissionDto? body)
    {
        var unavailable = await Unavailable(id);
        if (unavailable != null)
        {
            return unavailable;
        }

        var name = body?.RespondentName?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 200)
        {
            return BadRequest(new { message = "Укажите ФИО респондента, до 200 символов." });
        }

        var result = await _formsService.SubmitResponseAsync(id, MapAnswers(body?.Answers), name);
        if (result.IsNotFound)
        {
            return NotFound(new { message = result.ErrorMessage });
        }

        if (result.IsBadRequest)
        {
            return BadRequest(new { message = result.ErrorMessage });
        }

        return Ok(result.Data);
    }

    private async Task<IActionResult?> Unavailable(Guid id)
    {
        var status = await _formsService.GetFormStatusAsync(id);
        if (status == null)
        {
            return NotFound(new { message = "Форма не найдена или ещё не опубликована." });
        }

        if (string.Equals(status, FormStatuses.Closed, StringComparison.OrdinalIgnoreCase))
        {
            return StatusCode(StatusCodes.Status410Gone, new { message = "Сбор ответов по этой форме завершён." });
        }

        if (!string.Equals(status, FormStatuses.Published, StringComparison.OrdinalIgnoreCase))
        {
            return NotFound(new { message = "Форма не найдена или ещё не опубликована." });
        }

        return null;
    }

    private static List<SubmitAnswerItemDto> MapAnswers(List<GuestAnswerDto>? answers)
    {
        var mapped = new List<SubmitAnswerItemDto>();
        if (answers == null)
        {
            return mapped;
        }

        foreach (var answer in answers)
        {
            var item = new SubmitAnswerItemDto { QuestionId = answer.QuestionId };
            var value = answer.Value;
            if (value.ValueKind == JsonValueKind.Number)
            {
                item.ValueNumber = value;
            }
            else if (value.ValueKind == JsonValueKind.Array)
            {
                item.OptionIds = value.EnumerateArray()
                    .Select(element => element.ValueKind == JsonValueKind.String ? element.GetString() : null)
                    .Where(text => Guid.TryParse(text, out _))
                    .Select(text => Guid.Parse(text!))
                    .ToList();
            }
            else if (value.ValueKind == JsonValueKind.String)
            {
                var text = value.GetString();
                item.ValueText = text;
                if (Guid.TryParse(text, out var optionId))
                {
                    item.OptionId = optionId;
                }
            }

            mapped.Add(item);
        }

        return mapped;
    }
}
