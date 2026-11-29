using LigaArmenia.Application.DTOs.Common;
using LigaArmenia.Application.DTOs.Movil;
using LigaArmenia.Application.Interfaces.Repositories;
using LigaArmenia.Application.Interfaces.Security;
using LigaArmenia.Application.Interfaces.Services;
using LigaArmenia.Domain.Constants;

namespace LigaArmenia.Application.Services;

public sealed class VocaliaMovilService : IVocaliaMovilService
{
    private readonly IVocaliaMovilRepository _repository;
    private readonly IUserSecurityStateService _securityStateService;

    public VocaliaMovilService(
        IVocaliaMovilRepository repository,
        IUserSecurityStateService securityStateService)
    {
        _repository = repository;
        _securityStateService = securityStateService;
    }

    public async Task<OperationResult<PartidosAsignadosResponseDto>> GetAssignedMatchesAsync(
        long usuarioId,
        DateOnly? fecha = null,
        bool incluirCerrados = false,
        CancellationToken cancellationToken = default)
    {
        var state = await _securityStateService.GetStateAsync(usuarioId, cancellationToken);
        if (state is null || !state.Activo || !state.CanAccessMobileApp)
        {
            return OperationResult<PartidosAsignadosResponseDto>.Fail(
                "No cuentas con autorización activa para acceder a la aplicación móvil.");
        }

        long? vocalIdFilter = null;
        if (!state.IsAdmin)
        {
            if (!state.VocalId.HasValue)
            {
                return OperationResult<PartidosAsignadosResponseDto>.Fail(
                    "Tu cuenta no tiene un perfil de vocal activo asociado.");
            }

            vocalIdFilter = state.VocalId.Value;
        }

        var partidos = await _repository.ListAssignedMatchesAsync(
            vocalIdFilter,
            fecha,
            incluirCerrados,
            cancellationToken);

        var response = new PartidosAsignadosResponseDto(DateTime.UtcNow, partidos);
        return OperationResult<PartidosAsignadosResponseDto>.Ok(response);
    }

    public Task<bool> MatchExistsAsync(
        long partidoId,
        CancellationToken cancellationToken = default)
    {
        if (partidoId <= 0)
            return Task.FromResult(false);

        return _repository.MatchExistsAsync(partidoId, cancellationToken);
    }

    public async Task<OperationResult<PrecargaVocaliaResponseDto>> GetMatchPreloadAsync(
        long partidoId,
        CancellationToken cancellationToken = default)
    {
        if (partidoId <= 0)
            return OperationResult<PrecargaVocaliaResponseDto>.Fail("Identificador de partido inválido.");

        var precarga = await _repository.GetMatchPreloadAsync(partidoId, cancellationToken);
        if (precarga is null)
            return OperationResult<PrecargaVocaliaResponseDto>.Fail("El partido solicitado no existe.");

        return OperationResult<PrecargaVocaliaResponseDto>.Ok(precarga);
    }

    public async Task<SincronizacionExecutionResult> SyncVocaliaAsync(
        SincronizarVocaliaRequestDto request,
        long actorUsuarioId,
        CancellationToken cancellationToken = default)
    {
        var errors = ValidateSyncRequest(request);
        if (errors.Count > 0)
        {
            return new SincronizacionExecutionResult(
                SincronizacionOutcomeKind.BadRequest,
                new SincronizarVocaliaResponseDto(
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
                    Errores: errors));
        }

        return await _repository.SyncVocaliaAsync(request, actorUsuarioId, cancellationToken);
    }

    public Task<bool> VocaliaExistsAsync(
        long vocaliaId,
        CancellationToken cancellationToken = default)
    {
        if (vocaliaId <= 0)
            return Task.FromResult(false);

        return _repository.VocaliaExistsAsync(vocaliaId, cancellationToken);
    }

    public async Task<OperationResult<EstadoVocaliaResponseDto>> GetVocaliaStatusAsync(
        long vocaliaId,
        long usuarioId,
        CancellationToken cancellationToken = default)
    {
        if (vocaliaId <= 0)
            return OperationResult<EstadoVocaliaResponseDto>.Fail("Identificador de vocalía inválido.");

        var state = await _securityStateService.GetStateAsync(usuarioId, cancellationToken);
        var puedeRegistrarCorreccion = state is not null &&
            state.Activo &&
            state.HasPermission(SystemPermissions.VocaliasRegistrar);

        var estado = await _repository.GetVocaliaStatusAsync(
            vocaliaId,
            puedeRegistrarCorreccion,
            cancellationToken);

        if (estado is null)
            return OperationResult<EstadoVocaliaResponseDto>.Fail("La vocalía solicitada no existe.");

        return OperationResult<EstadoVocaliaResponseDto>.Ok(estado);
    }

    private static List<string> ValidateSyncRequest(SincronizarVocaliaRequestDto request)
    {
        var errors = new List<string>();

        if (request.UuidSync == Guid.Empty)
            errors.Add("El campo 'uuidSync' de la vocalía es obligatorio y no puede ser vacío.");

        if (request.PartidoId <= 0)
            errors.Add("El campo 'partidoId' debe ser mayor que cero.");

        if (request.VocaliaId.HasValue && request.VocaliaId.Value <= 0)
            errors.Add("El campo 'vocaliaId' debe ser mayor que cero cuando se informa.");

        if (request.VersionEsperada.HasValue && request.VersionEsperada.Value <= 0)
            errors.Add("El campo 'versionEsperada' debe ser mayor que cero cuando se informa.");

        if (request.VocaliaId.HasValue != request.VersionEsperada.HasValue)
            errors.Add("Para actualizar o corregir una vocalía existente debes enviar tanto 'vocaliaId' como 'versionEsperada'.");

        // Regla 5: goles informados conjuntamente o ambos nulos
        if (request.GolesLocalCancha.HasValue != request.GolesVisitanteCancha.HasValue)
        {
            errors.Add("Los goles 'golesLocalCancha' y 'golesVisitanteCancha' deben informarse conjuntamente o permanecer ambos nulos.");
        }
        else if (request.GolesLocalCancha.HasValue && (request.GolesLocalCancha.Value < 0 || request.GolesVisitanteCancha!.Value < 0))
        {
            errors.Add("Los goles de cancha no pueden ser negativos.");
        }

        var partidoJugado = !request.NoPresentoLocal && !request.NoPresentoVisitante;
        if (partidoJugado)
        {
            if (!request.InicioRealUtc.HasValue || !request.FinRealUtc.HasValue)
                errors.Add("Un partido disputado requiere 'inicioRealUtc' y 'finRealUtc'.");

            if (!request.GolesLocalCancha.HasValue || !request.GolesVisitanteCancha.HasValue)
                errors.Add("Un partido disputado requiere 'golesLocalCancha' y 'golesVisitanteCancha'.");
        }

        if (!request.InicioRealUtc.HasValue && request.FinRealUtc.HasValue)
            errors.Add("No se puede registrar 'finRealUtc' sin 'inicioRealUtc'.");

        if (request.InicioRealUtc.HasValue && request.FinRealUtc.HasValue &&
            NormalizeUtc(request.InicioRealUtc.Value) >= NormalizeUtc(request.FinRealUtc.Value))
        {
            errors.Add("La hora real de inicio ('inicioRealUtc') debe ser anterior a la hora real de finalización ('finRealUtc').");
        }

        ValidateText(request.ArbitroPrincipal, "arbitroPrincipal", VocaliaMovilReglas.MaxLongitudArbitro, false, errors);
        ValidateText(request.ArbitroLinea1, "arbitroLinea1", VocaliaMovilReglas.MaxLongitudArbitro, false, errors);
        ValidateText(request.ArbitroLinea2, "arbitroLinea2", VocaliaMovilReglas.MaxLongitudArbitro, false, errors);
        ValidateText(request.InformeArbitro, "informeArbitro", VocaliaMovilReglas.MaxLongitudTextoLargo, true, errors);
        ValidateText(request.InformeVocal, "informeVocal", VocaliaMovilReglas.MaxLongitudTextoLargo, true, errors);
        ValidateText(request.ObservacionesCapitanLocal, "observacionesCapitanLocal", VocaliaMovilReglas.MaxLongitudTextoLargo, true, errors);
        ValidateText(request.ObservacionesCapitanVisitante, "observacionesCapitanVisitante", VocaliaMovilReglas.MaxLongitudTextoLargo, true, errors);
        ValidateText(request.IncidentesGenerales, "incidentesGenerales", VocaliaMovilReglas.MaxLongitudTextoLargo, true, errors);

        var alineaciones = request.Alineaciones ?? new List<AlineacionSincronizarDto>();
        var eventos = request.Eventos ?? new List<EventoSincronizarDto>();

        var seenAlineacionUuids = new HashSet<Guid>();
        var seenJugadorEquipo = new HashSet<long>();
        var seenCamisetaPorEquipo = new HashSet<(long EquipoId, short NumeroCamiseta)>();
        var capitanPorEquipo = new HashSet<long>();

        for (var i = 0; i < alineaciones.Count; i++)
        {
            var a = alineaciones[i];
            var prefix = $"alineaciones[{i}]";

            if (a.UuidSync == Guid.Empty)
                errors.Add($"{prefix}.uuidSync es obligatorio.");
            else if (!seenAlineacionUuids.Add(a.UuidSync))
                errors.Add($"{prefix}.uuidSync está duplicado en la solicitud.");

            if (a.EquipoId <= 0)
                errors.Add($"{prefix}.equipoId debe ser mayor que cero.");

            if (a.JugadorEquipoId <= 0)
                errors.Add($"{prefix}.jugadorEquipoId debe ser mayor que cero.");
            else if (!seenJugadorEquipo.Add(a.JugadorEquipoId))
                errors.Add($"{prefix}.jugadorEquipoId ({a.JugadorEquipoId}) está duplicado en la alineación.");

            if (a.NumeroCamiseta < VocaliaMovilReglas.MinNumeroCamiseta ||
                a.NumeroCamiseta > VocaliaMovilReglas.MaxNumeroCamiseta)
            {
                errors.Add($"{prefix}.numeroCamiseta debe estar entre {VocaliaMovilReglas.MinNumeroCamiseta} y {VocaliaMovilReglas.MaxNumeroCamiseta}.");
            }
            else if (a.EquipoId > 0 && !seenCamisetaPorEquipo.Add((a.EquipoId, a.NumeroCamiseta)))
            {
                errors.Add($"{prefix}.numeroCamiseta ({a.NumeroCamiseta}) está duplicado para el equipo {a.EquipoId}.");
            }

            if (a.Capitan && a.EquipoId > 0 && !capitanPorEquipo.Add(a.EquipoId))
                errors.Add($"{prefix}: el equipo {a.EquipoId} no puede tener más de un capitán.");

            if (a.MinutoEntrada.HasValue && a.MinutoEntrada.Value < 0)
                errors.Add($"{prefix}.minutoEntrada debe ser mayor o igual a cero.");

            if (a.MinutoSalida.HasValue && a.MinutoSalida.Value < 0)
                errors.Add($"{prefix}.minutoSalida debe ser mayor o igual a cero.");

            if (a.MinutoEntrada.HasValue && a.MinutoSalida.HasValue && a.MinutoSalida.Value < a.MinutoEntrada.Value)
                errors.Add($"{prefix}.minutoSalida no puede ser menor que minutoEntrada.");
        }

        var seenEventoUuids = new HashSet<Guid>();
        for (var i = 0; i < eventos.Count; i++)
        {
            var e = eventos[i];
            var prefix = $"eventos[{i}]";

            if (e.UuidSync == Guid.Empty)
                errors.Add($"{prefix}.uuidSync es obligatorio.");
            else if (!seenEventoUuids.Add(e.UuidSync))
                errors.Add($"{prefix}.uuidSync está duplicado en la solicitud.");

            if (e.EquipoId <= 0)
                errors.Add($"{prefix}.equipoId debe ser mayor que cero.");

            var tipo = e.Tipo?.Trim().ToUpperInvariant() ?? string.Empty;
            if (!VocaliaMovilReglas.EsTipoEventoValido(tipo))
            {
                errors.Add($"{prefix}.tipo '{e.Tipo}' no es válido. Valores permitidos: {string.Join(", ", VocaliaMovilReglas.TiposEvento)}.");
            }
            else
            {
                if (tipo != VocaliaMovilReglas.EventoIncidente && (!e.JugadorEquipoId.HasValue || e.JugadorEquipoId.Value <= 0))
                    errors.Add($"{prefix}.jugadorEquipoId es obligatorio para eventos de tipo {tipo}.");

                if (tipo == VocaliaMovilReglas.EventoSustitucion)
                {
                    if (!e.JugadorEquipoId.HasValue || e.JugadorEquipoId.Value <= 0 ||
                        !e.JugadorRelacionadoId.HasValue || e.JugadorRelacionadoId.Value <= 0)
                    {
                        errors.Add($"{prefix}: una SUSTITUCION requiere 'jugadorEquipoId' y 'jugadorRelacionadoId'.");
                    }
                    else if (e.JugadorEquipoId.Value == e.JugadorRelacionadoId.Value)
                    {
                        errors.Add($"{prefix}: en una SUSTITUCION los dos jugadores deben ser diferentes.");
                    }
                }
                else if (e.JugadorRelacionadoId.HasValue)
                {
                    errors.Add($"{prefix}.jugadorRelacionadoId solo se permite en eventos de tipo SUSTITUCION.");
                }
            }

            if (e.Minuto.HasValue && e.Minuto.Value < 0)
                errors.Add($"{prefix}.minuto debe ser mayor o igual a cero.");

            ValidateText(e.Motivo, $"{prefix}.motivo", VocaliaMovilReglas.MaxLongitudMotivoEvento, false, errors);
            ValidateText(e.Observaciones, $"{prefix}.observaciones", VocaliaMovilReglas.MaxLongitudTextoLargo, true, errors);
        }

        return errors;
    }

    private static void ValidateText(string? value, string fieldName, int maxLength, bool multiline, List<string> errors)
    {
        if (value is null)
            return;

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
            errors.Add($"El campo '{fieldName}' supera la longitud máxima de {maxLength} caracteres.");

        if (!VocaliaMovilReglas.TextoSinControlesInvalidos(trimmed, multiline))
            errors.Add($"El campo '{fieldName}' contiene caracteres de control no permitidos.");
    }

    private static DateTime NormalizeUtc(DateTime value) =>
        value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
}
