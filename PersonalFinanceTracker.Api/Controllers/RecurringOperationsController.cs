using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PersonalFinanceTracker.Api.Services;
using PersonalFinanceTracker.BusinessLogic.DTOs;
using PersonalFinanceTracker.BusinessLogic.Interfaces;

namespace PersonalFinanceTracker.Api.Controllers;

[ApiController]
[Route("api/recurring-operations")]
[Authorize]
public sealed class RecurringOperationsController : ControllerBase
{
    private readonly IRecurringOperationService _service;
    private readonly ICurrentUser _currentUser;

    public RecurringOperationsController(
        IRecurringOperationService service,
        ICurrentUser currentUser)
    {
        _service = service;
        _currentUser = currentUser;
    }

    // GET /api/recurring-operations
    [HttpGet]
    [ProducesResponseType(
        typeof(IEnumerable<RecurringOperationDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IEnumerable<RecurringOperationDto>>>
        GetAll()
    {
        if (_currentUser.UserId is not Guid userId)
        {
            return Unauthorized();
        }

        var result =
            await _service.GetAllAsync(userId);

        return Ok(result);
    }

    // GET /api/recurring-operations/{id}
    [HttpGet("{id:guid}")]
    [ProducesResponseType(
        typeof(RecurringOperationDto),
        StatusCodes.Status200OK)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status403Forbidden)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RecurringOperationDto>>
        GetById(Guid id)
    {
        if (_currentUser.UserId is not Guid userId)
        {
            return Unauthorized();
        }

        var result =
            await _service.GetByIdAsync(
                userId,
                id);

        return Ok(result);
    }

    // POST /api/recurring-operations
    [HttpPost]
    [ProducesResponseType(
        typeof(RecurringOperationDto),
        StatusCodes.Status201Created)]
    [ProducesResponseType(
        typeof(ValidationProblemDetails),
        StatusCodes.Status400BadRequest)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status403Forbidden)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status404NotFound)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RecurringOperationDto>>
        Create(
            [FromBody] CreateRecurringOperationRequest request)
    {
        if (_currentUser.UserId is not Guid userId)
        {
            return Unauthorized();
        }

        var result =
            await _service.CreateAsync(
                userId,
                request);

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Id },
            result);
    }

    // PUT /api/recurring-operations/{id}
    [HttpPut("{id:guid}")]
    [ProducesResponseType(
        typeof(RecurringOperationDto),
        StatusCodes.Status200OK)]
    [ProducesResponseType(
        typeof(ValidationProblemDetails),
        StatusCodes.Status400BadRequest)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status403Forbidden)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status404NotFound)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RecurringOperationDto>>
        Update(
            Guid id,
            [FromBody] UpdateRecurringOperationRequest request)
    {
        if (_currentUser.UserId is not Guid userId)
        {
            return Unauthorized();
        }

        var result =
            await _service.UpdateAsync(
                userId,
                id,
                request);

        return Ok(result);
    }

    // PATCH /api/recurring-operations/{id}/active
    [HttpPatch("{id:guid}/active")]
    [ProducesResponseType(
        typeof(RecurringOperationDto),
        StatusCodes.Status200OK)]
    [ProducesResponseType(
        typeof(ValidationProblemDetails),
        StatusCodes.Status400BadRequest)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status403Forbidden)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RecurringOperationDto>>
        SetActive(
            Guid id,
            [FromBody] SetRecurringOperationActiveRequest request)
    {
        if (_currentUser.UserId is not Guid userId)
        {
            return Unauthorized();
        }

        var result =
            await _service.SetActiveAsync(
                userId,
                id,
                request.IsActive!.Value);

        return Ok(result);
    }

    // DELETE /api/recurring-operations/{id}
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(
        StatusCodes.Status204NoContent)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status403Forbidden)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id)
    {
        if (_currentUser.UserId is not Guid userId)
        {
            return Unauthorized();
        }

        await _service.DeleteAsync(
            userId,
            id);

        return NoContent();
    }
}