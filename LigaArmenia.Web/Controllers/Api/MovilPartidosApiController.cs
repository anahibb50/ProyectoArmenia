using System.Security.Claims;
using LigaArmenia.Application.DTOs.Movil;
using LigaArmenia.Application.Interfaces.Security;
using LigaArmenia.Application.Interfaces.Services;
using LigaArmenia.Domain.Constants;
using LigaArmenia.Web.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LigaArmenia.Web.Controllers.Api;

[ApiController]
[Route("api/movil/partidos")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public sealed class MovilPartidosApiController : ControllerBase
{
    private readonly IVocaliaMovilService _vocaliaMovilService;
    private readonly IAuthorizationService _authorizationService;
    private readonly IJugadorQrTokenService _qrTokenService;

    public MovilPartidosApiController(
        IVocaliaMovilService vocaliaMovilService,
        IAuthorizationService authorizationService,
        IJugadorQrTokenService qrTokenService)
    {
        _vocaliaMovilService = vocaliaMovilService;
        _authorizationService = authorizationService;
        _qrTokenService = qrTokenService;
    }

    [HttpGet]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Policy = SystemPermissions.PartidosConsultar)]
    [ProducesResponseType(typeof(PartidosAsignadosResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetPartidosAsignados(
        [FromQuery] DateOnly? fecha,
        [FromQuery] bool incluirCerrados = false,
        CancellationToken cancellationToken = default)
    {
        var rawUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!long.TryParse(rawUserId, out var userId))
        {
            return Unauthorized(new { message = "Token sin identificador de usuario válido." });
        }

        var result = await _vocaliaMovilService.GetAssignedMatchesAsync(
            userId,
            fecha,
            incluirCerrados,
            cancellationToken);

        if (!result.Succeeded || result.Data is null)
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                new { message = result.Message ?? "Sin autorización para consultar partidos asignados." });
        }

        return Ok(result.Data);
    }

    [HttpGet("{id:long}/precarga")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Policy = SystemPermissions.PartidosConsultar)]
    [ProducesResponseType(typeof(PrecargaVocaliaResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetPrecargaPartido(
        long id,
        CancellationToken cancellationToken = default)
    {
        if (id <= 0)
        {
            return BadRequest(new { message = "El identificador del partido debe ser mayor que cero." });
        }

        var rawUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!long.TryParse(rawUserId, out _))
        {
            return Unauthorized(new { message = "Token sin identificador de usuario válido." });
        }

        if (!_qrTokenService.IsConfigured)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new { message = "La clave secreta de generación de QR (QrToken:SecretKey) no está configurada en el servidor." });
        }

        var exists = await _vocaliaMovilService.MatchExistsAsync(id, cancellationToken);
        if (!exists)
        {
            return NotFound(new { message = "El partido solicitado no existe." });
        }

        var assignmentAuth = await _authorizationService.AuthorizeAsync(
            User,
            new VocaliaResourceTarget(VocaliaResourceType.Partido, id),
            VocaliaAssignmentRequirement.Instance);

        if (!assignmentAuth.Succeeded)
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                new { message = "No estás autorizado para gestionar la vocalía de este partido." });
        }

        var result = await _vocaliaMovilService.GetMatchPreloadAsync(id, cancellationToken);
        if (!result.Succeeded || result.Data is null)
        {
            return NotFound(new { message = result.Message ?? "El partido solicitado no existe." });
        }

        return Ok(result.Data);
    }
}
