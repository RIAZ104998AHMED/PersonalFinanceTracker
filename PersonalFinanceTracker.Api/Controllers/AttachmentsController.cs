using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PersonalFinanceTracker.Api.Services;
using PersonalFinanceTracker.BusinessLogic.DTOs;
using PersonalFinanceTracker.BusinessLogic.Interfaces;

namespace PersonalFinanceTracker.Api.Controllers;

[ApiController]
[Route("api/operations/{id:guid}/attachments")]
[Authorize]
public sealed class AttachmentsController
    : ControllerBase
{
    private readonly IAttachmentService _attachmentService;
    private readonly ICurrentUser _currentUser;

    public AttachmentsController(
        IAttachmentService attachmentService,
        ICurrentUser currentUser)
    {
        _attachmentService = attachmentService;
        _currentUser = currentUser;
    }

    // GET /api/operations/{id}/attachments
    [HttpGet]
    [ProducesResponseType(
        typeof(IEnumerable<AttachmentDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status403Forbidden)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IEnumerable<AttachmentDto>>> GetAll(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not Guid userId)
        {
            return Unauthorized();
        }

        var attachments =
            await _attachmentService.GetAllAsync(
                userId,
                id,
                cancellationToken);

        return Ok(attachments);
    }

    // POST /api/operations/{id}/attachments
    [HttpPost]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(
        typeof(AttachmentDto),
        StatusCodes.Status201Created)]
    [ProducesResponseType(
        typeof(ProblemDetails),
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
    public async Task<ActionResult<AttachmentDto>> Upload(
        Guid id,
        IFormFile? file,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not Guid userId)
        {
            return Unauthorized();
        }

        if (file is null)
        {
            return Problem(
                statusCode:
                    StatusCodes.Status400BadRequest,
                title:
                    "Bad Request",
                detail:
                    "The multipart form field 'file' is required.");
        }

        await using var stream =
            file.OpenReadStream();

        var attachment =
            await _attachmentService.UploadAsync(
                userId,
                id,
                file.FileName,
                stream,
                cancellationToken);

        return CreatedAtAction(
            nameof(Download),
            new
            {
                id,
                attachmentId =
                    attachment.Id
            },
            attachment);
    }

    // GET /api/operations/{id}/attachments/{attachmentId}
    [HttpGet("{attachmentId:guid}")]
    [ProducesResponseType(
        StatusCodes.Status200OK)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status403Forbidden)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Download(
        Guid id,
        Guid attachmentId,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not Guid userId)
        {
            return Unauthorized();
        }

        var attachment =
            await _attachmentService.DownloadAsync(
                userId,
                id,
                attachmentId,
                cancellationToken);

        return File(
            attachment.Content,
            attachment.ContentType,
            attachment.FileName);
    }

    // DELETE /api/operations/{id}/attachments/{attachmentId}
    [HttpDelete("{attachmentId:guid}")]
    [ProducesResponseType(
        StatusCodes.Status204NoContent)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status403Forbidden)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(
        Guid id,
        Guid attachmentId,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not Guid userId)
        {
            return Unauthorized();
        }

        await _attachmentService.DeleteAsync(
            userId,
            id,
            attachmentId,
            cancellationToken);

        return NoContent();
    }
}