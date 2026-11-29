using System.Security.Claims;
using LigaArmenia.Application.DTOs.Movil;
using LigaArmenia.Application.Interfaces.Services;
using LigaArmenia.Domain.Constants;
using LigaArmenia.Web.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LigaArmenia.Web.Controllers.Api;

[ApiController]
[Route("api/movil/vocalias")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public sealed class MovilVocaliasApiController : ControllerBase
{
    private readonly IVocaliaMovilService _vocaliaMovilService;
    private readonly IAuthorizationService _authorizationService;

    public MovilVocaliasApiController(
        IVocaliaMovilService vocaliaMovilService,
        IAuthorizationService authorizationService)
    {
        _vocaliaMovilService = vocaliaMovilService;
        _authorizationService = authorizationService;
    }

    [HttpPost("sincronizar")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Policy = SystemPermissions.VocaliasRegistrar)]
    [ProducesResponseType(typeof(SincronizarVocaliaResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(SincronizarVocaliaResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(SincronizarVocaliaResponseDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(SincronizarVocaliaResponseDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(SincronizarVocaliaResponseDto), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Sincronizar(
        [FromBody] SincronizarVocaliaRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var rawUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!long.TryParse(rawUserId, out var userId))
        {
            return Unauthorized(new { message = "Token sin identificador de usuario válido." });
        }

        if (request.PartidoId <= 0)
        {
            return BadRequest(new SincronizarVocaliaResponseDto(
                Sincronizada: false,
                Resultado: SincronizacionResultados.RechazadaValidacion,
                VocaliaId: request.VocaliaId,
                PartidoId: request.PartidoId,
                UuidSync: request.UuidSync,
                Version: request.VersionEsperada,
                EstadoVocalia: null,
                EstadoPartido: null,
                RecibidaEnUtc: DateTime.UtcNow,
                Advertencias: Array.Empty<string>(),
                Errores: new[] { "El campo 'partidoId' debe ser mayor que cero." }));
        }

        var exists = await _vocaliaMovilService.MatchExistsAsync(request.PartidoId, cancellationToken);
        if (!exists)
        {
            return NotFound(new SincronizarVocaliaResponseDto(
                Sincronizada: false,
                Resultado: SincronizacionResultados.RechazadaValidacion,
                VocaliaId: request.VocaliaId,
                PartidoId: request.PartidoId,
                UuidSync: request.UuidSync,
                Version: null,
                EstadoVocalia: null,
                EstadoPartido: null,
                RecibidaEnUtc: DateTime.UtcNow,
                Advertencias: Array.Empty<string>(),
                Errores: new[] { "El partido solicitado no existe." }));
        }

        var assignmentAuth = await _authorizationService.AuthorizeAsync(
            User,
            new VocaliaResourceTarget(VocaliaResourceType.Partido, request.PartidoId),
            VocaliaAssignmentRequirement.Instance);

        if (!assignmentAuth.Succeeded)
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                new { message = "No estás autorizado para sincronizar la vocalía de este partido." });
        }

        var execution = await _vocaliaMovilService.SyncVocaliaAsync(request, userId, cancellationToken);

        return execution.Outcome switch
        {
            SincronizacionOutcomeKind.Created => StatusCode(StatusCodes.Status201Created, execution.Response),
            SincronizacionOutcomeKind.Ok => Ok(execution.Response),
            SincronizacionOutcomeKind.BadRequest => BadRequest(execution.Response),
            SincronizacionOutcomeKind.NotFound => NotFound(execution.Response),
            SincronizacionOutcomeKind.Conflict => Conflict(execution.Response),
            _ => StatusCode(StatusCodes.Status500InternalServerError, execution.Response)
        };
    }

    [HttpGet("{id:long}/estado")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Policy = SystemPermissions.VocaliasConsultar)]
    [ProducesResponseType(typeof(EstadoVocaliaResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetEstadoVocalia(
        long id,
        CancellationToken cancellationToken = default)
    {
        if (id <= 0)
        {
            return BadRequest(new { message = "El identificador de la vocalía debe ser mayor que cero." });
        }

        var rawUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!long.TryParse(rawUserId, out var userId))
        {
            return Unauthorized(new { message = "Token sin identificador de usuario válido." });
        }

        var exists = await _vocaliaMovilService.VocaliaExistsAsync(id, cancellationToken);
        if (!exists)
        {
            return NotFound(new { message = "La vocalía solicitada no existe." });
        }

        var ownershipAuth = await _authorizationService.AuthorizeAsync(
            User,
            new VocaliaResourceTarget(VocaliaResourceType.Vocalia, id),
            VocaliaAssignmentRequirement.Instance);

        if (!ownershipAuth.Succeeded)
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                new { message = "No estás autorizado para consultar el estado de esta vocalía." });
        }

        var result = await _vocaliaMovilService.GetVocaliaStatusAsync(id, userId, cancellationToken);
        if (!result.Succeeded || result.Data is null)
        {
            return NotFound(new { message = result.Message ?? "La vocalía solicitada no existe." });
        }

        return Ok(result.Data);
    }
}
