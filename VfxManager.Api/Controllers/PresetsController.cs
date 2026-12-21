using Microsoft.AspNetCore.Mvc;
using VfxManager.Core.Interfaces;
using VfxManager.Core.Models;

namespace VfxManager.Api.Controllers;

/// <summary>
/// MVC API-контроллер управления каталогом пресетов спецэффектов.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class PresetsController : ControllerBase
{
    private readonly IVfxCatalogFacade _facade;

    /// <summary>
    /// Инициализирует контроллер с фасадом каталога спецэффектов.
    /// </summary>
    /// <param name="facade">Фасад бизнес-логики каталога.</param>
    public PresetsController(IVfxCatalogFacade facade)
    {
        _facade = facade ?? throw new ArgumentNullException(nameof(facade));
    }

    /// <summary>
    /// Возвращает список пресетов с возможностью поиска и фильтрации.
    /// </summary>
    /// <param name="search">Строка поиска по названию, тегам и заметкам.</param>
    /// <param name="category">Фильтр по категории.</param>
    /// <param name="engine">Фильтр по движку.</param>
    /// <param name="platform">Фильтр по целевой платформе.</param>
    /// <param name="cancellationToken">Токен отмены запроса.</param>
    /// <returns>Отфильтрованный список пресетов.</returns>
    [HttpGet]
    public async Task<ActionResult<List<VfxPreset>>> GetAll(
        [FromQuery] string? search,
        [FromQuery] VfxCategory? category,
        [FromQuery] EngineType? engine,
        [FromQuery] TargetPlatform? platform,
        CancellationToken cancellationToken)
    {
        var filter = new PresetFilter
        {
            SearchText = search,
            Category = category,
            Engine = engine,
            Platform = platform
        };

        var items = await _facade.GetPresetsAsync(filter, cancellationToken);
        return Ok(items);
    }

    /// <summary>
    /// Возвращает один пресет по его идентификатору.
    /// </summary>
    /// <param name="id">Идентификатор пресета.</param>
    /// <param name="cancellationToken">Токен отмены запроса.</param>
    /// <returns>Найденный пресет либо 404 NotFound.</returns>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<VfxPreset>> GetById(int id, CancellationToken cancellationToken)
    {
        var item = await _facade.GetPresetByIdAsync(id, cancellationToken);
        return item is null ? NotFound(new { error = $"Пресет #{id} не найден." }) : Ok(item);
    }

    /// <summary>
    /// Создаёт новый пресет спецэффекта после валидации.
    /// </summary>
    /// <param name="preset">Данные нового пресета.</param>
    /// <param name="cancellationToken">Токен отмены запроса.</param>
    /// <returns>Созданный пресет либо 400 BadRequest при ошибках валидации.</returns>
    [HttpPost]
    public async Task<ActionResult<VfxPreset>> Create([FromBody] VfxPreset preset, CancellationToken cancellationToken)
    {
        var result = await _facade.CreatePresetAsync(preset, cancellationToken);
        if (!result.IsSuccess)
        {
            return BadRequest(new { error = result.ErrorMessage, errors = result.ValidationErrors });
        }

        return CreatedAtAction(nameof(GetById), new { id = result.Data!.Id }, result.Data);
    }

    /// <summary>
    /// Обновляет существующий пресет спецэффекта.
    /// </summary>
    /// <param name="id">Идентификатор обновляемого пресета.</param>
    /// <param name="preset">Новые данные пресета.</param>
    /// <param name="cancellationToken">Токен отмены запроса.</param>
    /// <returns>Обновлённый пресет либо ошибку.</returns>
    [HttpPut("{id:int}")]
    public async Task<ActionResult<VfxPreset>> Update(int id, [FromBody] VfxPreset preset, CancellationToken cancellationToken)
    {
        preset.Id = id;
        var result = await _facade.UpdatePresetAsync(preset, cancellationToken);
        if (!result.IsSuccess)
        {
            return BadRequest(new { error = result.ErrorMessage, errors = result.ValidationErrors });
        }

        return Ok(result.Data);
    }

    /// <summary>
    /// Удаляет пресет по идентификатору.
    /// </summary>
    /// <param name="id">Идентификатор удаляемого пресета.</param>
    /// <param name="cancellationToken">Токен отмены запроса.</param>
    /// <returns>Статус удаления.</returns>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var result = await _facade.DeletePresetAsync(id, cancellationToken);
        if (!result.IsSuccess)
        {
            return NotFound(new { error = result.ErrorMessage });
        }

        return NoContent();
    }

    /// <summary>
    /// Рассчитывает оценку нагрузки переданного пресета под выбранную платформу.
    /// </summary>
    /// <param name="preset">Пресет для оценки производительности.</param>
    /// <returns>Отчёт о нагрузке и рекомендации.</returns>
    [HttpPost("evaluate")]
    public ActionResult<PerformanceReport> Evaluate([FromBody] VfxPreset preset)
    {
        var report = _facade.EvaluatePreset(preset);
        return Ok(report);
    }

    /// <summary>
    /// Отменяет последнее изменение каталога с использованием паттерна «Хранитель».
    /// </summary>
    /// <param name="cancellationToken">Токен отмены запроса.</param>
    /// <returns>Описание отменённого действия.</returns>
    [HttpPost("undo")]
    public async Task<IActionResult> Undo(CancellationToken cancellationToken)
    {
        var result = await _facade.UndoLastChangeAsync(cancellationToken);
        if (!result.IsSuccess)
        {
            return BadRequest(new { error = result.ErrorMessage });
        }

        return Ok(new { message = result.Data, canUndo = _facade.CanUndo });
    }

    /// <summary>
    /// Возвращает служебный статус API и признак доступности отмены (Undo).
    /// </summary>
    /// <returns>Статус работоспособности сервиса.</returns>
    [HttpGet("status")]
    public IActionResult GetStatus()
    {
        return Ok(new { status = "ok", canUndo = _facade.CanUndo });
    }
}
