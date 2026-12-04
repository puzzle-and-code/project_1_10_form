using FormBuilderWithAnalytics.src.Application.DTOs;
using FormBuilderWithAnalytics.src.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace FormBuilderWithAnalytics.src.Api.Controllers
{
    [ApiController]
    [Route("api/forms")]
    [Authorize]
    public class CreationFormsController : ControllerBase
        {
            private readonly IFormsService _formsService;

            public CreationFormsController(IFormsService formsService)
            {
                _formsService = formsService;
            }

            /// <summary>
            /// Создаёт черновик формы текущего пользователя.
            /// </summary>
            /// <remarks>
            /// Название обязательно (после удаления пробелов по краям от 1 до 200
            /// символов), описание — до 2000 символов. Старый адрес
            /// POST /api/forms/draft работает так же и оставлен для совместимости.
            ///
            /// Пример тела:
            ///
            ///     { "title": "Опрос студентов", "description": "Короткий опрос про учебу" }
            /// </remarks>
            /// <param name="dto">Название и описание новой формы.</param>
            /// <response code="201">Черновик создан; в теле id формы (поле id).</response>
            /// <response code="400">Название пустое или длиннее 200 символов, либо описание длиннее 2000; форма не создана.</response>
            /// <response code="401">Нет или недействителен access-токен.</response>
            [HttpPost]
            [HttpPost("draft")]
            [Produces("application/json")]
            [ProducesResponseType(typeof(FormCreatedDto), StatusCodes.Status201Created)]
            [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
            [ProducesResponseType(StatusCodes.Status401Unauthorized)]
            public async Task<IActionResult> CreateDraft([FromBody] CreateFormDto dto)
            {
                // Достаем ID пользователя из JWT-токена
                var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier)
                                  ?? User.FindFirstValue("sub");

                if (userIdClaim == null || !Guid.TryParse(userIdClaim, out Guid ownerId))
                {
                    return Unauthorized(new { message = "Не удалось определить ID пользователя из токена." });
                }

                var created = await _formsService.CreateDraftAsync(dto, ownerId);

                // Location указывает на чтение формы: GET /api/forms/{id}.
                return Created($"/api/forms/{created.Id}", created);
            }

            /// <summary>
            /// Список своих форм.
            /// </summary>
            /// <remarks>
            /// Только свои неудалённые формы. У каждой: id, название, статус
            /// (draft / published / closed), число ответов и дата изменения.
            /// Сначала идут недавно изменённые.
            /// </remarks>
            /// <response code="200">Массив форм (пустой, если форм нет).</response>
            /// <response code="401">Нет или недействителен access-токен.</response>
            [HttpGet]
            [Produces("application/json")]
            [ProducesResponseType(typeof(List<FormListItemDto>), StatusCodes.Status200OK)]
            [ProducesResponseType(StatusCodes.Status401Unauthorized)]
            public async Task<IActionResult> GetMyForms()
            {
                var userClaim = User.FindFirstValue(ClaimTypes.NameIdentifier)
                                ?? User.FindFirstValue("sub");

                if (userClaim == null || !Guid.TryParse(userClaim, out var ownerId))
                {
                    return Unauthorized(new { message = "Не удалось определить ID пользователя из токена." });
                }

                return Ok(await _formsService.GetUserFormsAsync(ownerId));
            }

            [HttpGet("{id}")]
            public async Task<IActionResult> GetFormById(Guid id)
            {
                // 1. Достаем ID пользователя из JWT-токена
                var userClaim = User.FindFirstValue(ClaimTypes.NameIdentifier)
                                ?? User.FindFirstValue("sub");

                if (userClaim == null || !Guid.TryParse(userClaim, out var ownerId))
                {
                    return Unauthorized(new { message = "Не удалось определить ID пользователя из токена." });
                }

                try
                {
                    // 2. Запрашиваем форму с вопросами и вариантами через сервис
                   
                    var formDto = await _formsService.GetFormWithQuestionsAsync(id, ownerId);

                    if (formDto == null)
                    {
                      
                        return NotFound(new { message = "Форма не найдена." });
                    }

                    return Ok(formDto);
                }
                catch (Exception ex)
                {
                    var innerMessage = ex.InnerException?.Message ?? ex.Message;
                    return BadRequest(new { Error = innerMessage });
                }
            }
    }
}
