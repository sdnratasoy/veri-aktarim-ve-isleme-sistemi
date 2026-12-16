using CustomerImport.Application.Common;
using CustomerImport.Application.Dtos;
using CustomerImport.Application.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CustomerImport.Api.Controllers;

/// <summary>CSV dosya yükleme, işlem takibi ve hata raporları.</summary>
[ApiController]
[Route("api/imports")]
public sealed class ImportsController(IImportService imports) : ControllerBase
{
    /// <summary>Çok parçalı istek için üst sınır (dosya + çerçeve payı).</summary>
    public const long MaxRequestBodyBytes = 250L * 1024 * 1024;

    /// <summary>CSV dosyasını yükler. Doğrulama arka planda yapılır; yanıt 202 Accepted ile işlem numarasını döner.</summary>
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequestBodyBytes)]
    [ProducesResponseType(typeof(ImportJobDto), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Upload(IFormFile file, CancellationToken cancellationToken)
    {
        await using var content = file.OpenReadStream();
        var job = await imports.SubmitAsync(content, file.FileName, file.Length, cancellationToken);
        return AcceptedAtAction(nameof(GetById), new { id = job.Id }, job);
    }

    /// <summary>Geçmiş yüklemeleri en yeniden eskiye listeler.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<ImportJobDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ImportJobDto>>> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await imports.ListAsync(page, pageSize, cancellationToken));

    /// <summary>Tek bir işlemin durumunu, ilerlemesini ve sayaçlarını döndürür.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ImportJobDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ImportJobDto>> GetById(Guid id, CancellationToken cancellationToken) =>
        Ok(await imports.GetAsync(id, cancellationToken));

    /// <summary>Aktarılamayan satırların listesi (sayfalı).</summary>
    [HttpGet("{id:guid}/errors")]
    [ProducesResponseType(typeof(PagedResult<ImportErrorDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResult<ImportErrorDto>>> ListErrors(
        Guid id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default) =>
        Ok(await imports.ListErrorsAsync(id, page, pageSize, cancellationToken));

    /// <summary>Hata raporunu UTF-8 (BOM'lu) noktalı virgüllü CSV olarak akış halinde indirir.</summary>
    [HttpGet("{id:guid}/errors/export")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ExportErrors(Guid id, CancellationToken cancellationToken)
    {
        // Yanıt başlamadan önce varlık kontrolü yapılır; böylece 404 doğru döner.
        var job = await imports.GetAsync(id, cancellationToken);

        Response.ContentType = "text/csv; charset=utf-8";
        Response.Headers.ContentDisposition = $"attachment; filename=\"hatalar-{job.Id:N}.csv\"";

        await imports.ExportErrorsAsync(id, Response.Body, cancellationToken);
        return new EmptyResult();
    }
}
