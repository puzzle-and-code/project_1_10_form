using System.Security.Claims;
using FormBuilderWithAnalytics.src.Application.DTOs;
using FormBuilderWithAnalytics.src.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FormBuilderWithAnalytics.src.Api.Controllers;

[ApiController]
[Route("api/forms")]
[Authorize]
[Produces("application/json")]
public class FormsController : ControllerBase
{
    private readonly IFormsService _formsService;

    public FormsController(IFormsService formsService)
    {
        _formsService = formsService;
    }

    /// <summary>
    /// Меняет название и/или описание своей формы.
    /// </summary>
    /// <remarks>
    /// Обновляется только то, что передано. Название, если передано, после
    /// удаления пробелов по краям должно быть от 1 до 200 символов: пустое
    /// название не сохраняется, старое остаётся. Описание — до 2000 символов.
    /// </remarks>
    /// <response code="200">Форма обновлена и возвращена.</response>
    /// <response code="400">Название пустое/слишком длинное или описание слишком длинное; форма не изменена.</response>
    /// <response code="401">Нет или недействителен access-токен.</response>
    /// <response code="404">Формы нет, она удалена или принадлежит другому пользователю.</response>
    [HttpPatch("{id:guid}")]
    [ProducesResponseType(typeof(FormDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Patch(Guid id, [FromBody] UpdateFormDto dto)
    {
        var userClaim = User.FindFirstValue(ClaimTypes.NameIdentifier)
                        ?? User.FindFirstValue("sub");

        if (userClaim == null || !Guid.TryParse(userClaim, out var ownerId))
        {
            return Unauthorized(new { message = "Не удалось определить ID пользователя из токена." });
        }

        var updated = await _formsService.UpdateFormAsync(id, ownerId, dto);
        if (updated == null)
        {
            return NotFound();
        }

        return Ok(updated);
    }

    [HttpPost("{id:guid}/publish")]
    public async Task<IActionResult> Publish(Guid id)
    {
        if (!TryGetOwnerId(out var ownerId, out var unauthorized))
        {
            return unauthorized!;
        }

        try
        {
            var updated = await _formsService.PublishFormAsync(id, ownerId);
            if (updated == null)
            {
                return NotFound(new { message = "Форма не найдена." });
            }

            return Ok(updated);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("{id:guid}/close")]
    public async Task<IActionResult> Close(Guid id)
    {
        if (!TryGetOwnerId(out var ownerId, out var unauthorized))
        {
            return unauthorized!;
        }

        var updated = await _formsService.CloseFormAsync(id, ownerId);
        if (updated == null)
        {
            return NotFound(new { message = "Опубликованная форма не найдена." });
        }

        return Ok(updated);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        if (!TryGetOwnerId(out var ownerId, out var unauthorized))
        {
            return unauthorized!;
        }

        var deleted = await _formsService.DeleteFormAsync(id, ownerId);
        if (!deleted)
        {
            return NotFound(new { message = "Форма не найдена." });
        }

        return NoContent();
    }

    [HttpGet("{id:guid}/responses")]
    public async Task<IActionResult> Responses(Guid id)
    {
        if (!TryGetOwnerId(out var ownerId, out var unauthorized))
        {
            return unauthorized!;
        }

        var report = await _formsService.GetResponsesAsync(id, ownerId);
        if (report == null)
        {
            return NotFound(new { message = "Форма не найдена." });
        }

        return Ok(report);
    }

    /// <summary>
    /// Выгружает ответы завершённой формы в файл .xlsx. Файл содержит ответы только этой формы.
    /// </summary>
    /// <remarks>
    /// Доступно только владельцу формы в статусе closed. Если ответов нет,
    /// скачивается файл только с заголовками колонок.
    /// </remarks>
    [HttpGet("{id:guid}/responses.xlsx")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ExportResponsesExcel(Guid id)
    {
        if (!TryGetOwnerId(out var ownerId, out var unauthorized))
        {
            return unauthorized!;
        }

        var result = await _formsService.ExportResponsesExcelAsync(id, ownerId);
        if (result.IsNotFound)
        {
            return NotFound(new { message = result.ErrorMessage });
        }

        if (result.IsBadRequest || result.Content == null)
        {
            return BadRequest(new { message = result.ErrorMessage ?? "Не удалось сформировать файл." });
        }

        return File(
            result.Content,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"form-{id}-responses.xlsx");
    }

    private bool TryGetOwnerId(out Guid ownerId, out IActionResult? unauthorized)
    {
        ownerId = Guid.Empty;
        var userClaim = User.FindFirstValue(ClaimTypes.NameIdentifier)
                        ?? User.FindFirstValue("sub");
        if (userClaim == null || !Guid.TryParse(userClaim, out ownerId))
        {
            unauthorized = Unauthorized(new { message = "Не удалось определить ID пользователя из токена." });
            return false;
        }

        unauthorized = null;
        return true;
    }

    [HttpGet("{id:guid}/public")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PublicFormDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPublic(Guid id)
    {
        var form = await _formsService.GetPublicFormAsync(id);
        if (form == null)
        {
            return NotFound();
        }

        return Ok(form);
    }

    [HttpPost("{id:guid}/responses")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(CreateResponseResultDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SubmitResponse(Guid id, [FromBody] List<SubmitAnswerItemDto> answers)
    {
        var result = await _formsService.SubmitResponseAsync(id, answers);

        if (result.IsNotFound)
        {
            return NotFound(new { message = result.ErrorMessage });
        }

        if (result.IsBadRequest)
        {
            return BadRequest(new { message = result.ErrorMessage });
        }

        return CreatedAtAction(nameof(GetPublic), new { id }, result.Data);
    }
}