using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using LigaArmenia.Application.DTOs.Movil;
using LigaArmenia.Application.Interfaces.Repositories;
using LigaArmenia.Application.Interfaces.Security;
using LigaArmenia.Domain.Constants;
using LigaArmenia.Domain.Entities;
using LigaArmenia.Domain.Rules;
using LigaArmenia.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LigaArmenia.Infrastructure.Repositories;

public sealed class VocaliaMovilRepository : IVocaliaMovilRepository
{
    private static readonly string[] ClosedMatchStates =
    {
        VocaliaMovilReglas.PartidoAprobado,
        VocaliaMovilReglas.PartidoAnulado,
        VocaliaMovilReglas.PartidoSuspendido,
        "FINALIZADO",
        "CANCELADO",
        "SUSPENDIDO_DEFINITIVO"
    };

    private readonly LigaArmeniaDbContext _dbContext;
    private readonly IJugadorQrTokenService _qrTokenService;

    public VocaliaMovilRepository(
        LigaArmeniaDbContext dbContext,
        IJugadorQrTokenService qrTokenService)
    {
        _dbContext = dbContext;
        _qrTokenService = qrTokenService;
    }

    public async Task<IReadOnlyList<PartidoAsignadoMovilDto>> ListAssignedMatchesAsync(
        long? vocalIdFilter,
        DateOnly? fecha,
        bool incluirCerrados,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Partidos
            .AsNoTracking()
            .Where(p => p.DesignacionesVocalium != null);

        if (vocalIdFilter.HasValue)
        {
            query = query.Where(p => p.DesignacionesVocalium!.VocalId == vocalIdFilter.Value);
        }

        if (fecha.HasValue)
        {
            query = query.Where(p => p.Fecha == fecha.Value);
        }

        if (!incluirCerrados)
        {
            query = query.Where(p =>
                p.AprobadoEn == null &&
                !ClosedMatchStates.Contains(p.Estado.ToUpper()));
        }

        var rows = await query
            .OrderBy(p => p.Fecha == null)
            .ThenBy(p => p.Fecha)
            .ThenBy(p => p.Horario != null ? p.Horario.HoraInicio : TimeOnly.MaxValue)
            .ThenBy(p => p.Id)
            .Select(p => new
            {
                p.Id,
                p.TemporadaId,
                Campeonato = p.Temporada.Nombre,
                p.CategoriaId,
                CategoriaCodigo = p.Categoria.Codigo,
                CategoriaNombre = p.Categoria.Nombre,
                p.Categoria.Disciplina,
                CategoriaSerie = p.Categoria.Serie,
                PartidoSerie = p.Serie,
                p.Etapa,
                EtapaNombre = p.Categoria.Etapas
                    .Where(e => e.Numero == p.Etapa)
                    .Select(e => e.Nombre)
                    .FirstOrDefault(),
                p.Fase,
                p.GrupoFase,
                p.Fecha,
                HoraInicio = p.Horario != null ? (TimeOnly?)p.Horario.HoraInicio : null,
                HoraFin = p.Horario != null ? (TimeOnly?)p.Horario.HoraFin : null,
                EquipoLocalId = p.EquipoLocalId,
                EquipoLocalNombre = p.Equipo.Nombre,
                EquipoVisitanteId = p.EquipoVisitanteId,
                EquipoVisitanteNombre = p.EquipoNavigation.Nombre,
                EquipoResponsableId = p.DesignacionesVocalium != null
                    ? (long?)p.DesignacionesVocalium.EquipoResponsableId
                    : null,
                EquipoResponsableNombre = p.DesignacionesVocalium != null
                    ? p.DesignacionesVocalium.EquipoResponsable.Nombre
                    : null,
                VocalId = p.DesignacionesVocalium != null ? p.DesignacionesVocalium.VocalId : null,
                VocalNombres = p.DesignacionesVocalium != null && p.DesignacionesVocalium.Vocal != null
                    ? p.DesignacionesVocalium.Vocal.Nombres
                    : null,
                ArbitroPrincipal = p.Vocalias != null ? p.Vocalias.ArbitroPrincipal : null,
                p.Estado,
                VocaliaId = p.Vocalias != null ? (long?)p.Vocalias.Id : null,
                EstadoVocalia = p.Vocalias != null ? p.Vocalias.Estado : null,
                VersionVocalia = p.Vocalias != null ? (int?)p.Vocalias.Version : null
            })
            .ToListAsync(cancellationToken);

        return rows
            .Select(r =>
            {
                var serieChar = r.CategoriaSerie ?? r.PartidoSerie;
                return new PartidoAsignadoMovilDto(
                    PartidoId: r.Id,
                    TemporadaId: r.TemporadaId,
                    Campeonato: r.Campeonato,
                    CategoriaId: r.CategoriaId,
                    CategoriaCodigo: r.CategoriaCodigo,
                    CategoriaNombre: r.CategoriaNombre,
                    Disciplina: r.Disciplina,
                    Serie: serieChar?.ToString(),
                    Etapa: r.Etapa,
                    EtapaNombre: r.EtapaNombre,
                    Fase: r.Fase,
                    GrupoFase: r.GrupoFase,
                    FechaProgramada: r.Fecha,
                    HoraInicio: r.HoraInicio,
                    HoraFin: r.HoraFin,
                    EquipoLocal: new EquipoResumenMovilDto(r.EquipoLocalId, r.EquipoLocalNombre),
                    EquipoVisitante: new EquipoResumenMovilDto(r.EquipoVisitanteId, r.EquipoVisitanteNombre),
                    EquipoResponsableVocalia: r.EquipoResponsableId.HasValue && r.EquipoResponsableNombre is not null
                        ? new EquipoResumenMovilDto(r.EquipoResponsableId.Value, r.EquipoResponsableNombre)
                        : null,
                    VocalDesignado: r.VocalId.HasValue && r.VocalNombres is not null
                        ? new VocalResumenMovilDto(r.VocalId.Value, r.VocalNombres)
                        : null,
                    ArbitroPrincipal: r.ArbitroPrincipal,
                    EstadoPartido: r.Estado,
                    VocaliaId: r.VocaliaId,
                    EstadoVocalia: r.EstadoVocalia,
                    VersionVocalia: r.VersionVocalia);
            })
            .ToList();
    }

    public Task<bool> MatchExistsAsync(long partidoId, CancellationToken cancellationToken = default)
    {
        return _dbContext.Partidos
            .AsNoTracking()
            .AnyAsync(p => p.Id == partidoId, cancellationToken);
    }

    public Task<bool> VocaliaExistsAsync(long vocaliaId, CancellationToken cancellationToken = default)
    {
        return _dbContext.Vocaliases
            .AsNoTracking()
            .AnyAsync(v => v.Id == vocaliaId, cancellationToken);
    }

    public async Task<EstadoVocaliaResponseDto?> GetVocaliaStatusAsync(
        long vocaliaId,
        bool usuarioPuedeRegistrarCorreccion,
        CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.Vocaliases
            .AsNoTracking()
            .Where(v => v.Id == vocaliaId)
            .Select(v => new
            {
                v.Id,
                v.PartidoId,
                v.UuidSync,
                v.Version,
                v.Estado,
                PartidoEstado = v.Partido.Estado,
                PartidoAprobadoEn = v.Partido.AprobadoEn,
                v.EnviadaRevisionEn,
                v.ActualizadoEn,
                v.AprobadaEn,
                UltimaRevision = v.RevisionesVocalia
                    .OrderByDescending(r => r.RevisadaEn)
                    .ThenByDescending(r => r.Id)
                    .Select(r => new
                    {
                        r.Id,
                        r.ReunionId,
                        r.Decision,
                        r.TipoResultado,
                        r.GolesLocalResueltos,
                        r.GolesVisitanteResueltos,
                        r.Fundamento,
                        r.RevisadaEn
                    })
                    .FirstOrDefault()
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (row is null)
            return null;

        var estadoPermiteCorreccion =
            row.AprobadaEn is null &&
            row.PartidoAprobadoEn is null &&
            row.Estado is VocaliaMovilReglas.VocaliaBorrador or VocaliaMovilReglas.VocaliaObservada;

        var puedeCorregirse = estadoPermiteCorreccion && usuarioPuedeRegistrarCorreccion;

        var ultimaRevision = row.UltimaRevision is null
            ? null
            : new RevisionTecnicaResumenMovilDto(
                RevisionId: row.UltimaRevision.Id,
                ReunionId: row.UltimaRevision.ReunionId,
                Decision: row.UltimaRevision.Decision,
                TipoResultado: row.UltimaRevision.TipoResultado,
                GolesLocalResueltos: row.UltimaRevision.GolesLocalResueltos,
                GolesVisitanteResueltos: row.UltimaRevision.GolesVisitanteResueltos,
                ObservacionesComisionTecnica: row.UltimaRevision.Fundamento,
                RevisadaEnUtc: row.UltimaRevision.RevisadaEn);

        return new EstadoVocaliaResponseDto(
            VocaliaId: row.Id,
            PartidoId: row.PartidoId,
            UuidSync: row.UuidSync,
            Version: row.Version,
            EstadoSincronizacion: "RECIBIDA",
            EstadoVocalia: row.Estado,
            EstadoPartido: row.PartidoEstado,
            EnviadaRevisionEnUtc: row.EnviadaRevisionEn,
            UltimaActualizacionEnUtc: row.ActualizadoEn,
            AprobadaEnUtc: row.AprobadaEn,
            PuedeCorregirse: puedeCorregirse,
            VersionParaCorreccion: puedeCorregirse ? row.Version : null,
            ObservacionesComisionTecnica: ultimaRevision?.ObservacionesComisionTecnica,
            UltimaRevision: ultimaRevision);
    }

    public async Task<PrecargaVocaliaResponseDto?> GetMatchPreloadAsync(
        long partidoId,
        CancellationToken cancellationToken = default)
    {
        var partidoRow = await _dbContext.Partidos
            .AsNoTracking()
            .Where(p => p.Id == partidoId)
            .Select(p => new
            {
                p.Id,
                p.TemporadaId,
                Campeonato = p.Temporada.Nombre,
                p.CategoriaId,
                CategoriaCodigo = p.Categoria.Codigo,
                CategoriaNombre = p.Categoria.Nombre,
                p.Categoria.Disciplina,
                CategoriaSerie = p.Categoria.Serie,
                PartidoSerie = p.Serie,
                p.Etapa,
                EtapaNombre = p.Categoria.Etapas
                    .Where(e => e.Numero == p.Etapa)
                    .Select(e => e.Nombre)
                    .FirstOrDefault(),
                EtapaFormato = p.Categoria.Etapas
                    .Where(e => e.Numero == p.Etapa)
                    .Select(e => e.Formato)
                    .FirstOrDefault(),
                p.Fase,
                p.GrupoFase,
                p.Fecha,
                HoraInicio = p.Horario != null ? (TimeOnly?)p.Horario.HoraInicio : null,
                HoraFin = p.Horario != null ? (TimeOnly?)p.Horario.HoraFin : null,
                p.Estado,
                p.ActualizadoEn,
                EquipoLocalId = p.EquipoLocalId,
                EquipoLocalNombre = p.Equipo.Nombre,
                EquipoVisitanteId = p.EquipoVisitanteId,
                EquipoVisitanteNombre = p.EquipoNavigation.Nombre,
                DesignacionActualizadoEn = p.DesignacionesVocalium != null
                    ? (DateTime?)p.DesignacionesVocalium.ActualizadoEn
                    : null,
                EquipoResponsableId = p.DesignacionesVocalium != null
                    ? (long?)p.DesignacionesVocalium.EquipoResponsableId
                    : null,
                EquipoResponsableNombre = p.DesignacionesVocalium != null
                    ? p.DesignacionesVocalium.EquipoResponsable.Nombre
                    : null,
                VocalId = p.DesignacionesVocalium != null ? p.DesignacionesVocalium.VocalId : null,
                VocalNombres = p.DesignacionesVocalium != null && p.DesignacionesVocalium.Vocal != null
                    ? p.DesignacionesVocalium.Vocal.Nombres
                    : null,
                Vocalia = p.Vocalias == null
                    ? null
                    : new
                    {
                        p.Vocalias.Id,
                        p.Vocalias.UuidSync,
                        p.Vocalias.Version,
                        p.Vocalias.Estado,
                        p.Vocalias.InicioReal,
                        p.Vocalias.FinReal,
                        p.Vocalias.ArbitroPrincipal,
                        p.Vocalias.ArbitroLinea1,
                        p.Vocalias.ArbitroLinea2,
                        p.Vocalias.GolesLocalCancha,
                        p.Vocalias.GolesVisitanteCancha,
                        p.Vocalias.NoPresentoLocal,
                        p.Vocalias.NoPresentoVisitante,
                        p.Vocalias.InformeArbitro,
                        p.Vocalias.InformeVocal,
                        p.Vocalias.ObservacionesCapitanLocal,
                        p.Vocalias.ObservacionesCapitanVisitante,
                        p.Vocalias.IncidentesGenerales,
                        p.Vocalias.EnviadaRevisionEn,
                        p.Vocalias.AprobadaEn,
                        p.Vocalias.ActualizadoEn
                    }
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (partidoRow is null)
            return null;

        IReadOnlyList<AlineacionExistenteMovilDto> alineacionesExistentes = Array.Empty<AlineacionExistenteMovilDto>();
        IReadOnlyList<EventoExistenteMovilDto> eventosExistentes = Array.Empty<EventoExistenteMovilDto>();

        if (partidoRow.Vocalia is not null)
        {
            var vocaliaId = partidoRow.Vocalia.Id;

            alineacionesExistentes = await _dbContext.Alineaciones
                .AsNoTracking()
                .Where(a => a.VocaliaId == vocaliaId)
                .OrderBy(a => a.EquipoId)
                .ThenByDescending(a => a.Titular)
                .ThenBy(a => a.NumeroCamiseta)
                .Select(a => new AlineacionExistenteMovilDto(
                    a.Id,
                    a.UuidSync,
                    a.EquipoId,
                    a.JugadorEquipoId,
                    a.NumeroCamiseta,
                    a.Titular,
                    a.Capitan,
                    a.Participo,
                    a.PresentoCarnet,
                    a.MinutoEntrada,
                    a.MinutoSalida))
                .ToListAsync(cancellationToken);

            eventosExistentes = await _dbContext.EventosPartidos
                .AsNoTracking()
                .Where(e => e.VocaliaId == vocaliaId && e.Valido)
                .OrderBy(e => e.Minuto == null)
                .ThenBy(e => e.Minuto)
                .ThenBy(e => e.Id)
                .Select(e => new EventoExistenteMovilDto(
                    e.Id,
                    e.UuidSync,
                    e.EquipoId,
                    e.JugadorEquipoId,
                    e.JugadorRelacionadoId,
                    e.Tipo,
                    e.Minuto,
                    e.Motivo,
                    e.Observaciones,
                    e.Valido))
                .ToListAsync(cancellationToken);
        }

        var fechaReferencia = partidoRow.Fecha ?? ReglasJugador.Hoy();
        var equipoIds = new[] { partidoRow.EquipoLocalId, partidoRow.EquipoVisitanteId };
        var alineacionJugadorEquipoIds = alineacionesExistentes
            .Select(a => a.JugadorEquipoId)
            .Distinct()
            .ToArray();

        // Se proyectan únicamente campos necesarios (sin documento ni fecha de nacimiento).
        var membresias = await _dbContext.JugadoresEquipos
            .AsNoTracking()
            .Where(m =>
                equipoIds.Contains(m.EquipoId) &&
                ((m.FechaAlta <= fechaReferencia && (m.FechaBaja == null || m.FechaBaja > fechaReferencia)) ||
                 alineacionJugadorEquipoIds.Contains(m.Id)))
            .OrderBy(m => m.Jugador.Nombres)
            .ThenBy(m => m.Id)
            .Select(m => new
            {
                m.Id,
                m.EquipoId,
                m.JugadorId,
                JugadorNombres = m.Jugador.Nombres,
                JugadorActivo = m.Jugador.Activo,
                m.FechaAlta,
                m.FechaBaja,
                m.Habilitado,
                m.ConsideradoJuvenil,
                m.ActualizadoEn,
                JugadorActualizadoEn = m.Jugador.ActualizadoEn
            })
            .ToListAsync(cancellationToken);

        var jugadorEquipoIds = membresias.Select(m => m.Id).Distinct().ToArray();
        var jugadorIds = membresias.Select(m => m.JugadorId).Distinct().ToArray();

        var ultimoNumeroPorMembresia = new Dictionary<long, short>();
        if (jugadorEquipoIds.Length > 0)
        {
            var ultimosNumeros = await _dbContext.Alineaciones
                .AsNoTracking()
                .Where(a => jugadorEquipoIds.Contains(a.JugadorEquipoId))
                .OrderByDescending(a => a.CreadoEn)
                .ThenByDescending(a => a.Id)
                .Select(a => new { a.JugadorEquipoId, a.NumeroCamiseta })
                .ToListAsync(cancellationToken);

            foreach (var item in ultimosNumeros)
            {
                ultimoNumeroPorMembresia.TryAdd(item.JugadorEquipoId, item.NumeroCamiseta);
            }
        }

        var sancionesPorJugador = new Dictionary<long, List<SancionVigenteMovilDto>>();
        DateTime? maxSancionActualizadoEn = null;
        var totalSancionesVigentes = 0;

        if (jugadorIds.Length > 0)
        {
            var sancionesRows = await _dbContext.SancionesJugadors
                .AsNoTracking()
                .Where(s =>
                    jugadorIds.Contains(s.JugadorId) &&
                    (s.Estado == SancionEstados.Activa || s.Estado == SancionEstados.Preventiva))
                .OrderByDescending(s => s.Estado == SancionEstados.Activa)
                .ThenBy(s => s.Id)
                .Select(s => new
                {
                    s.Id,
                    s.JugadorId,
                    s.Estado,
                    s.Articulo,
                    s.Motivo,
                    s.PartidosImpuestos,
                    PartidosCumplidos = s.PartidosSancionCumplidos.Count,
                    s.ActualizadoEn
                })
                .ToListAsync(cancellationToken);

            foreach (var s in sancionesRows)
            {
                var pendientes = Math.Max(0, s.PartidosImpuestos - s.PartidosCumplidos);

                // Una sanción ACTIVA sin partidos pendientes ya no suspende al jugador.
                if (s.Estado == SancionEstados.Activa && pendientes == 0)
                    continue;

                if (!sancionesPorJugador.TryGetValue(s.JugadorId, out var lista))
                {
                    lista = new List<SancionVigenteMovilDto>();
                    sancionesPorJugador[s.JugadorId] = lista;
                }

                lista.Add(new SancionVigenteMovilDto(
                    SancionId: s.Id,
                    Estado: s.Estado,
                    Articulo: s.Articulo,
                    Motivo: s.Motivo,
                    PartidosImpuestos: s.PartidosImpuestos,
                    PartidosCumplidos: s.PartidosCumplidos,
                    PartidosPendientes: pendientes));

                totalSancionesVigentes++;
                if (maxSancionActualizadoEn is null || s.ActualizadoEn > maxSancionActualizadoEn.Value)
                    maxSancionActualizadoEn = s.ActualizadoEn;
            }
        }

        List<JugadorPrecargaMovilDto> MapJugadoresEquipo(long equipoId)
        {
            var resultado = new List<JugadorPrecargaMovilDto>();

            foreach (var m in membresias.Where(x => x.EquipoId == equipoId))
            {
                var sanciones = sancionesPorJugador.TryGetValue(m.JugadorId, out var lista)
                    ? (IReadOnlyList<SancionVigenteMovilDto>)lista
                    : Array.Empty<SancionVigenteMovilDto>();

                var tieneSancionActiva = sanciones.Any(s =>
                    s.Estado == SancionEstados.Activa && s.PartidosPendientes > 0);

                var motivos = new List<string>();
                if (!m.JugadorActivo)
                    motivos.Add("JUGADOR_INACTIVO");
                if (m.FechaBaja.HasValue && m.FechaBaja.Value <= fechaReferencia)
                    motivos.Add("BAJA_EN_NOMINA");
                if (!m.Habilitado)
                    motivos.Add("INHABILITADO_EN_NOMINA");
                if (tieneSancionActiva)
                    motivos.Add("SANCION_ACTIVA");

                var estadoInscripcion = !m.JugadorActivo
                    ? "JUGADOR_INACTIVO"
                    : (m.FechaBaja.HasValue && m.FechaBaja.Value <= fechaReferencia)
                        ? "DADO_DE_BAJA"
                        : "ACTIVA";

                var habilitadoParaPartido = motivos.Count == 0;
                short? ultimoNumero = ultimoNumeroPorMembresia.TryGetValue(m.Id, out var num) ? num : null;

                resultado.Add(new JugadorPrecargaMovilDto(
                    JugadorEquipoId: m.Id,
                    JugadorId: m.JugadorId,
                    Nombres: m.JugadorNombres,
                    CodigoQr: _qrTokenService.GenerateToken(m.JugadorId),
                    UltimoNumeroCamiseta: ultimoNumero,
                    EstadoInscripcion: estadoInscripcion,
                    ConsideradoJuvenil: m.ConsideradoJuvenil,
                    HabilitadoNomina: m.Habilitado,
                    HabilitadoParaPartido: habilitadoParaPartido,
                    MotivosInhabilitacion: motivos,
                    SancionesVigentes: sanciones));
            }

            return resultado;
        }

        var equipoLocal = new EquipoPrecargaMovilDto(
            partidoRow.EquipoLocalId,
            partidoRow.EquipoLocalNombre,
            MapJugadoresEquipo(partidoRow.EquipoLocalId));

        var equipoVisitante = new EquipoPrecargaMovilDto(
            partidoRow.EquipoVisitanteId,
            partidoRow.EquipoVisitanteNombre,
            MapJugadoresEquipo(partidoRow.EquipoVisitanteId));

        var vocaliaExistente = partidoRow.Vocalia is null
            ? null
            : new VocaliaExistenteMovilDto(
                VocaliaId: partidoRow.Vocalia.Id,
                UuidSync: partidoRow.Vocalia.UuidSync,
                Version: partidoRow.Vocalia.Version,
                Estado: partidoRow.Vocalia.Estado,
                InicioRealUtc: partidoRow.Vocalia.InicioReal,
                FinRealUtc: partidoRow.Vocalia.FinReal,
                ArbitroPrincipal: partidoRow.Vocalia.ArbitroPrincipal,
                ArbitroLinea1: partidoRow.Vocalia.ArbitroLinea1,
                ArbitroLinea2: partidoRow.Vocalia.ArbitroLinea2,
                GolesLocalCancha: partidoRow.Vocalia.GolesLocalCancha,
                GolesVisitanteCancha: partidoRow.Vocalia.GolesVisitanteCancha,
                NoPresentoLocal: partidoRow.Vocalia.NoPresentoLocal,
                NoPresentoVisitante: partidoRow.Vocalia.NoPresentoVisitante,
                InformeArbitro: partidoRow.Vocalia.InformeArbitro,
                InformeVocal: partidoRow.Vocalia.InformeVocal,
                ObservacionesCapitanLocal: partidoRow.Vocalia.ObservacionesCapitanLocal,
                ObservacionesCapitanVisitante: partidoRow.Vocalia.ObservacionesCapitanVisitante,
                IncidentesGenerales: partidoRow.Vocalia.IncidentesGenerales,
                EnviadaRevisionEnUtc: partidoRow.Vocalia.EnviadaRevisionEn,
                AprobadaEnUtc: partidoRow.Vocalia.AprobadaEn,
                Alineaciones: alineacionesExistentes,
                Eventos: eventosExistentes);

        var serieChar = partidoRow.CategoriaSerie ?? partidoRow.PartidoSerie;

        var partidoDto = new PartidoPrecargaMovilDto(
            PartidoId: partidoRow.Id,
            TemporadaId: partidoRow.TemporadaId,
            Campeonato: partidoRow.Campeonato,
            CategoriaId: partidoRow.CategoriaId,
            CategoriaCodigo: partidoRow.CategoriaCodigo,
            CategoriaNombre: partidoRow.CategoriaNombre,
            Disciplina: partidoRow.Disciplina,
            Serie: serieChar?.ToString(),
            Etapa: partidoRow.Etapa,
            EtapaNombre: partidoRow.EtapaNombre,
            EtapaFormato: partidoRow.EtapaFormato,
            Fase: partidoRow.Fase,
            GrupoFase: partidoRow.GrupoFase,
            FechaProgramada: partidoRow.Fecha,
            HoraInicio: partidoRow.HoraInicio,
            HoraFin: partidoRow.HoraFin,
            EstadoPartido: partidoRow.Estado,
            EquipoResponsableVocalia: partidoRow.EquipoResponsableId.HasValue && partidoRow.EquipoResponsableNombre is not null
                ? new EquipoResumenMovilDto(partidoRow.EquipoResponsableId.Value, partidoRow.EquipoResponsableNombre)
                : null,
            VocalDesignado: partidoRow.VocalId.HasValue && partidoRow.VocalNombres is not null
                ? new VocalResumenMovilDto(partidoRow.VocalId.Value, partidoRow.VocalNombres)
                : null,
            Arbitros: new ArbitrosResumenMovilDto(
                Principal: partidoRow.Vocalia?.ArbitroPrincipal,
                Linea1: partidoRow.Vocalia?.ArbitroLinea1,
                Linea2: partidoRow.Vocalia?.ArbitroLinea2));

        var maxMembresiaTicks = membresias.Count == 0
            ? 0L
            : membresias.Max(m => Math.Max(m.ActualizadoEn.Ticks, m.JugadorActualizadoEn.Ticks));

        var versionPrecarga = ComputePreloadVersion(
            partidoRow.Id,
            partidoRow.ActualizadoEn.Ticks,
            partidoRow.DesignacionActualizadoEn?.Ticks ?? 0L,
            partidoRow.Vocalia?.Version ?? 0,
            partidoRow.Vocalia?.ActualizadoEn.Ticks ?? 0L,
            membresias.Count,
            maxMembresiaTicks,
            totalSancionesVigentes,
            maxSancionActualizadoEn?.Ticks ?? 0L);

        var catalogos = new CatalogosPrecargaMovilDto(
            EstadosVocaliaRevision: VocaliaMovilReglas.EstadosVocalia,
            EstadosSancion: SancionEstados.Valores,
            TiposEventoConfirmados: VocaliaMovilReglas.TiposEvento);

        return new PrecargaVocaliaResponseDto(
            GeneradoEnUtc: DateTime.UtcNow,
            VersionPrecarga: versionPrecarga,
            Partido: partidoDto,
            VocaliaExistente: vocaliaExistente,
            EquipoLocal: equipoLocal,
            EquipoVisitante: equipoVisitante,
            Catalogos: catalogos);
    }

    public Task<SincronizacionExecutionResult> SyncVocaliaAsync(
        SincronizarVocaliaRequestDto request,
        long actorUsuarioId,
        CancellationToken cancellationToken = default)
    {
        var strategy = _dbContext.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(async () =>
        {
            _dbContext.ChangeTracker.Clear();
            await using var tx = await _dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

            var now = DateTime.UtcNow;

            var partidosBloqueados = await _dbContext.Partidos
                .FromSqlInterpolated($"SELECT * FROM ldbla.partidos WHERE id = {request.PartidoId} FOR UPDATE")
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            var partido = partidosBloqueados.SingleOrDefault();
            if (partido is null)
            {
                return BuildResult(
                    SincronizacionOutcomeKind.NotFound,
                    sincronizada: false,
                    resultado: SincronizacionResultados.RechazadaValidacion,
                    vocaliaId: request.VocaliaId,
                    partidoId: request.PartidoId,
                    uuidSync: request.UuidSync,
                    version: null,
                    estadoVocalia: null,
                    estadoPartido: null,
                    recibidaEnUtc: now,
                    errores: new[] { "El partido solicitado no existe." });
            }

            var vocaliaPorUuid = await _dbContext.Vocaliases
                .AsNoTracking()
                .SingleOrDefaultAsync(v => v.UuidSync == request.UuidSync, cancellationToken);

            if (vocaliaPorUuid is not null && vocaliaPorUuid.PartidoId != request.PartidoId)
            {
                return BuildResult(
                    SincronizacionOutcomeKind.Conflict,
                    sincronizada: false,
                    resultado: SincronizacionResultados.Conflicto,
                    vocaliaId: vocaliaPorUuid.Id,
                    partidoId: request.PartidoId,
                    uuidSync: request.UuidSync,
                    version: vocaliaPorUuid.Version,
                    estadoVocalia: vocaliaPorUuid.Estado,
                    estadoPartido: partido.Estado,
                    recibidaEnUtc: now,
                    errores: new[] { "El uuidSync enviado ya pertenece a una vocalía registrada en otro partido." });
            }

            var vocaliaExistente = await _dbContext.Vocaliases
                .AsNoTracking()
                .SingleOrDefaultAsync(v => v.PartidoId == request.PartidoId, cancellationToken);

            var inicioRealUtc = NormalizeOptionalUtc(request.InicioRealUtc);
            var finRealUtc = NormalizeOptionalUtc(request.FinRealUtc);
            var arbitroPrincipal = NormalizeOptionalText(request.ArbitroPrincipal);
            var arbitroLinea1 = NormalizeOptionalText(request.ArbitroLinea1);
            var arbitroLinea2 = NormalizeOptionalText(request.ArbitroLinea2);
            var informeArbitro = NormalizeOptionalText(request.InformeArbitro);
            var informeVocal = NormalizeOptionalText(request.InformeVocal);
            var obsLocal = NormalizeOptionalText(request.ObservacionesCapitanLocal);
            var obsVisitante = NormalizeOptionalText(request.ObservacionesCapitanVisitante);
            var incidentesGenerales = NormalizeOptionalText(request.IncidentesGenerales);

            var alineacionesReq = request.Alineaciones ?? new List<AlineacionSincronizarDto>();
            var eventosReq = request.Eventos ?? new List<EventoSincronizarDto>();

            // 1. Verificar reintento idempotente ANTES de rechazar por estado de cierre/aprobación.
            var esCorreccionAutorizada = false;

            if (vocaliaExistente is not null)
            {
                if (vocaliaExistente.UuidSync != request.UuidSync)
                {
                    return BuildResult(
                        SincronizacionOutcomeKind.Conflict,
                        sincronizada: false,
                        resultado: SincronizacionResultados.Conflicto,
                        vocaliaId: vocaliaExistente.Id,
                        partidoId: partido.Id,
                        uuidSync: request.UuidSync,
                        version: vocaliaExistente.Version,
                        estadoVocalia: vocaliaExistente.Estado,
                        estadoPartido: partido.Estado,
                        recibidaEnUtc: now,
                        errores: new[]
                        {
                            "El partido ya tiene una vocalía registrada con otro identificador de sincronización (uuidSync). No se sobrescribirá."
                        });
                }

                var alineacionesActuales = await _dbContext.Alineaciones
                    .AsNoTracking()
                    .Where(a => a.VocaliaId == vocaliaExistente.Id)
                    .ToListAsync(cancellationToken);

                var eventosActuales = await _dbContext.EventosPartidos
                    .AsNoTracking()
                    .Where(e => e.VocaliaId == vocaliaExistente.Id && e.Valido)
                    .ToListAsync(cancellationToken);

                var mismoContenido = IsSamePayload(
                    vocaliaExistente,
                    alineacionesActuales,
                    eventosActuales,
                    inicioRealUtc,
                    finRealUtc,
                    arbitroPrincipal,
                    arbitroLinea1,
                    arbitroLinea2,
                    request.GolesLocalCancha,
                    request.GolesVisitanteCancha,
                    request.NoPresentoLocal,
                    request.NoPresentoVisitante,
                    informeArbitro,
                    informeVocal,
                    obsLocal,
                    obsVisitante,
                    incidentesGenerales,
                    alineacionesReq,
                    eventosReq);

                if (mismoContenido)
                {
                    var versionCompatible =
                        !request.VersionEsperada.HasValue ||
                        request.VersionEsperada.Value == vocaliaExistente.Version ||
                        request.VersionEsperada.Value == vocaliaExistente.Version - 1;

                    var vocaliaIdCompatible =
                        !request.VocaliaId.HasValue ||
                        request.VocaliaId.Value == vocaliaExistente.Id;

                    if (versionCompatible && vocaliaIdCompatible)
                    {
                        return BuildResult(
                            SincronizacionOutcomeKind.Ok,
                            sincronizada: true,
                            resultado: SincronizacionResultados.YaSincronizada,
                            vocaliaId: vocaliaExistente.Id,
                            partidoId: partido.Id,
                            uuidSync: vocaliaExistente.UuidSync,
                            version: vocaliaExistente.Version,
                            estadoVocalia: vocaliaExistente.Estado,
                            estadoPartido: partido.Estado,
                            recibidaEnUtc: vocaliaExistente.EnviadaRevisionEn ?? vocaliaExistente.ActualizadoEn);
                    }

                    return BuildResult(
                        SincronizacionOutcomeKind.Conflict,
                        sincronizada: false,
                        resultado: SincronizacionResultados.Conflicto,
                        vocaliaId: vocaliaExistente.Id,
                        partidoId: partido.Id,
                        uuidSync: request.UuidSync,
                        version: vocaliaExistente.Version,
                        estadoVocalia: vocaliaExistente.Estado,
                        estadoPartido: partido.Estado,
                        recibidaEnUtc: now,
                        errores: new[]
                        {
                            $"Conflicto de versión o identificador: la vocalía #{vocaliaExistente.Id} se encuentra en versión {vocaliaExistente.Version}."
                        });
                }

                // El contenido difiere: solo se permite si es una corrección explícita de BORRADOR u OBSERVADA.
                if (vocaliaExistente.AprobadaEn is not null || partido.AprobadoEn is not null)
                {
                    return BuildResult(
                        SincronizacionOutcomeKind.Conflict,
                        sincronizada: false,
                        resultado: SincronizacionResultados.Conflicto,
                        vocaliaId: vocaliaExistente.Id,
                        partidoId: partido.Id,
                        uuidSync: request.UuidSync,
                        version: vocaliaExistente.Version,
                        estadoVocalia: vocaliaExistente.Estado,
                        estadoPartido: partido.Estado,
                        recibidaEnUtc: now,
                        errores: new[] { "La vocalía o el partido ya fueron aprobados y no pueden modificarse." });
                }

                if (vocaliaExistente.Estado is not (VocaliaMovilReglas.VocaliaBorrador or VocaliaMovilReglas.VocaliaObservada))
                {
                    return BuildResult(
                        SincronizacionOutcomeKind.Conflict,
                        sincronizada: false,
                        resultado: SincronizacionResultados.Conflicto,
                        vocaliaId: vocaliaExistente.Id,
                        partidoId: partido.Id,
                        uuidSync: request.UuidSync,
                        version: vocaliaExistente.Version,
                        estadoVocalia: vocaliaExistente.Estado,
                        estadoPartido: partido.Estado,
                        recibidaEnUtc: now,
                        errores: new[]
                        {
                            $"El contenido difiere del registro ya sincronizado y la vocalía está en estado '{vocaliaExistente.Estado}'. Solo se permiten correcciones en estado BORRADOR u OBSERVADA."
                        });
                }

                if (!request.VocaliaId.HasValue || !request.VersionEsperada.HasValue)
                {
                    return BuildResult(
                        SincronizacionOutcomeKind.Conflict,
                        sincronizada: false,
                        resultado: SincronizacionResultados.Conflicto,
                        vocaliaId: vocaliaExistente.Id,
                        partidoId: partido.Id,
                        uuidSync: request.UuidSync,
                        version: vocaliaExistente.Version,
                        estadoVocalia: vocaliaExistente.Estado,
                        estadoPartido: partido.Estado,
                        recibidaEnUtc: now,
                        errores: new[]
                        {
                            $"Para corregir la vocalía #{vocaliaExistente.Id} ({vocaliaExistente.Estado}) debes enviar explícitamente vocaliaId={vocaliaExistente.Id} y versionEsperada={vocaliaExistente.Version}."
                        });
                }

                if (request.VocaliaId.Value != vocaliaExistente.Id || request.VersionEsperada.Value != vocaliaExistente.Version)
                {
                    return BuildResult(
                        SincronizacionOutcomeKind.Conflict,
                        sincronizada: false,
                        resultado: SincronizacionResultados.Conflicto,
                        vocaliaId: vocaliaExistente.Id,
                        partidoId: partido.Id,
                        uuidSync: request.UuidSync,
                        version: vocaliaExistente.Version,
                        estadoVocalia: vocaliaExistente.Estado,
                        estadoPartido: partido.Estado,
                        recibidaEnUtc: now,
                        errores: new[]
                        {
                            $"Conflicto de concurrencia: la vocalía #{vocaliaExistente.Id} fue modificada (versión actual: {vocaliaExistente.Version}, versión esperada: {request.VersionEsperada.Value}). Actualiza la precarga antes de reenviar."
                        });
                }

                esCorreccionAutorizada = true;
            }
            else
            {
                // Creación nueva
                if (request.VocaliaId.HasValue || request.VersionEsperada.HasValue)
                {
                    return BuildResult(
                        SincronizacionOutcomeKind.Conflict,
                        sincronizada: false,
                        resultado: SincronizacionResultados.Conflicto,
                        vocaliaId: null,
                        partidoId: partido.Id,
                        uuidSync: request.UuidSync,
                        version: null,
                        estadoVocalia: null,
                        estadoPartido: partido.Estado,
                        recibidaEnUtc: now,
                        errores: new[] { "El partido aún no tiene una vocalía registrada; no debes enviar vocaliaId ni versionEsperada en la primera sincronización." });
                }

                if (partido.AprobadoEn is not null ||
                    VocaliaMovilReglas.EstadosPartidoCerrados.Contains(partido.Estado) ||
                    partido.Estado is VocaliaMovilReglas.PartidoPendienteRevision or VocaliaMovilReglas.PartidoEnRevision)
                {
                    return BuildResult(
                        SincronizacionOutcomeKind.Conflict,
                        sincronizada: false,
                        resultado: SincronizacionResultados.Conflicto,
                        vocaliaId: null,
                        partidoId: partido.Id,
                        uuidSync: request.UuidSync,
                        version: null,
                        estadoVocalia: null,
                        estadoPartido: partido.Estado,
                        recibidaEnUtc: now,
                        errores: new[] { $"El partido se encuentra en estado '{partido.Estado}' y no admite registrar una nueva vocalía." });
                }
            }

            // 2. Validar pertenencia de equipos y jugadores en BD.
            var validationErrors = new List<string>();
            var validEquipoIds = new HashSet<long> { partido.EquipoLocalId, partido.EquipoVisitanteId };

            for (var i = 0; i < alineacionesReq.Count; i++)
            {
                if (!validEquipoIds.Contains(alineacionesReq[i].EquipoId))
                    validationErrors.Add($"alineaciones[{i}].equipoId ({alineacionesReq[i].EquipoId}) no pertenece al partido #{partido.Id}.");
            }

            for (var i = 0; i < eventosReq.Count; i++)
            {
                if (!validEquipoIds.Contains(eventosReq[i].EquipoId))
                    validationErrors.Add($"eventos[{i}].equipoId ({eventosReq[i].EquipoId}) no pertenece al partido #{partido.Id}.");
            }

            var referencedMembresiaIds = alineacionesReq.Select(a => a.JugadorEquipoId)
                .Concat(eventosReq.Where(e => e.JugadorEquipoId.HasValue).Select(e => e.JugadorEquipoId!.Value))
                .Concat(eventosReq.Where(e => e.JugadorRelacionadoId.HasValue).Select(e => e.JugadorRelacionadoId!.Value))
                .Distinct()
                .ToArray();

            var membresiasMap = referencedMembresiaIds.Length == 0
                ? new Dictionary<long, MembresiaValidacionRow>()
                : await _dbContext.JugadoresEquipos
                    .AsNoTracking()
                    .Where(m => referencedMembresiaIds.Contains(m.Id))
                    .Select(m => new MembresiaValidacionRow(
                        m.Id,
                        m.EquipoId,
                        m.JugadorId,
                        m.Jugador.Activo,
                        m.Habilitado,
                        m.FechaAlta,
                        m.FechaBaja))
                    .ToDictionaryAsync(m => m.Id, cancellationToken);

            var jugadorIdsEnAlineacion = new HashSet<long>();
            for (var i = 0; i < alineacionesReq.Count; i++)
            {
                var a = alineacionesReq[i];
                if (!membresiasMap.TryGetValue(a.JugadorEquipoId, out var mem))
                {
                    validationErrors.Add($"alineaciones[{i}].jugadorEquipoId ({a.JugadorEquipoId}) no existe en la nómina.");
                    continue;
                }

                if (mem.EquipoId != a.EquipoId)
                    validationErrors.Add($"alineaciones[{i}]: el jugadorEquipoId {a.JugadorEquipoId} no pertenece al equipo {a.EquipoId}.");

                if (!jugadorIdsEnAlineacion.Add(mem.JugadorId))
                    validationErrors.Add($"alineaciones[{i}]: el jugador #{mem.JugadorId} figura duplicado en la alineación del encuentro.");
            }

            for (var i = 0; i < eventosReq.Count; i++)
            {
                var e = eventosReq[i];
                if (e.JugadorEquipoId.HasValue)
                {
                    if (!membresiasMap.TryGetValue(e.JugadorEquipoId.Value, out var mem))
                        validationErrors.Add($"eventos[{i}].jugadorEquipoId ({e.JugadorEquipoId.Value}) no existe en la nómina.");
                    else if (mem.EquipoId != e.EquipoId)
                        validationErrors.Add($"eventos[{i}]: el jugadorEquipoId {e.JugadorEquipoId.Value} no pertenece al equipo {e.EquipoId}.");
                }

                if (e.JugadorRelacionadoId.HasValue)
                {
                    if (!membresiasMap.TryGetValue(e.JugadorRelacionadoId.Value, out var memRel))
                        validationErrors.Add($"eventos[{i}].jugadorRelacionadoId ({e.JugadorRelacionadoId.Value}) no existe en la nómina.");
                    else if (memRel.EquipoId != e.EquipoId)
                        validationErrors.Add($"eventos[{i}]: el jugadorRelacionadoId {e.JugadorRelacionadoId.Value} no pertenece al equipo {e.EquipoId}.");
                }
            }

            if (validationErrors.Count > 0)
            {
                return BuildResult(
                    SincronizacionOutcomeKind.BadRequest,
                    sincronizada: false,
                    resultado: SincronizacionResultados.RechazadaValidacion,
                    vocaliaId: vocaliaExistente?.Id,
                    partidoId: partido.Id,
                    uuidSync: request.UuidSync,
                    version: vocaliaExistente?.Version,
                    estadoVocalia: vocaliaExistente?.Estado,
                    estadoPartido: partido.Estado,
                    recibidaEnUtc: now,
                    errores: validationErrors);
            }

            // 3. Verificar colisión de uuidSync de alineaciones/eventos contra OTRAS vocalías.
            var alineacionUuids = alineacionesReq.Select(a => a.UuidSync).ToArray();
            if (alineacionUuids.Length > 0)
            {
                var colisionAlineacion = await _dbContext.Alineaciones
                    .AsNoTracking()
                    .AnyAsync(
                        a => alineacionUuids.Contains(a.UuidSync) &&
                             (vocaliaExistente == null || a.VocaliaId != vocaliaExistente.Id),
                        cancellationToken);

                if (colisionAlineacion)
                {
                    return BuildResult(
                        SincronizacionOutcomeKind.Conflict,
                        sincronizada: false,
                        resultado: SincronizacionResultados.Conflicto,
                        vocaliaId: vocaliaExistente?.Id,
                        partidoId: partido.Id,
                        uuidSync: request.UuidSync,
                        version: vocaliaExistente?.Version,
                        estadoVocalia: vocaliaExistente?.Estado,
                        estadoPartido: partido.Estado,
                        recibidaEnUtc: now,
                        errores: new[] { "Uno o más uuidSync de alineaciones ya están registrados en otra vocalía." });
                }
            }

            var eventoUuids = eventosReq.Select(e => e.UuidSync).ToArray();
            if (eventoUuids.Length > 0)
            {
                var colisionEvento = await _dbContext.EventosPartidos
                    .AsNoTracking()
                    .AnyAsync(
                        e => eventoUuids.Contains(e.UuidSync) &&
                             (vocaliaExistente == null || e.VocaliaId != vocaliaExistente.Id),
                        cancellationToken);

                if (colisionEvento)
                {
                    return BuildResult(
                        SincronizacionOutcomeKind.Conflict,
                        sincronizada: false,
                        resultado: SincronizacionResultados.Conflicto,
                        vocaliaId: vocaliaExistente?.Id,
                        partidoId: partido.Id,
                        uuidSync: request.UuidSync,
                        version: vocaliaExistente?.Version,
                        estadoVocalia: vocaliaExistente?.Estado,
                        estadoPartido: partido.Estado,
                        recibidaEnUtc: now,
                        errores: new[] { "Uno o más uuidSync de eventos ya están registrados en otra vocalía." });
                }
            }

            // 4. Generar advertencias no bloqueantes (sin perder ni rechazar registros históricos).
            var advertencias = await BuildWarningsAsync(
                partido,
                inicioRealUtc,
                request.GolesLocalCancha,
                request.GolesVisitanteCancha,
                request.NoPresentoLocal,
                request.NoPresentoVisitante,
                alineacionesReq,
                eventosReq,
                membresiasMap,
                cancellationToken);

            // 5. Persistencia atómica (creación nueva o corrección controlada).
            try
            {
                long vocaliaIdFinal;
                int versionFinal;

                if (!esCorreccionAutorizada)
                {
                    var nuevaVocalia = new Vocalias
                    {
                        UuidSync = request.UuidSync,
                        PartidoId = partido.Id,
                        Estado = VocaliaMovilReglas.VocaliaPendienteRevision,
                        Version = 1,
                        InicioReal = inicioRealUtc,
                        FinReal = finRealUtc,
                        ArbitroPrincipal = arbitroPrincipal,
                        ArbitroLinea1 = arbitroLinea1,
                        ArbitroLinea2 = arbitroLinea2,
                        GolesLocalCancha = request.GolesLocalCancha,
                        GolesVisitanteCancha = request.GolesVisitanteCancha,
                        NoPresentoLocal = request.NoPresentoLocal,
                        NoPresentoVisitante = request.NoPresentoVisitante,
                        InformeArbitro = informeArbitro,
                        InformeVocal = informeVocal,
                        ObservacionesCapitanLocal = obsLocal,
                        ObservacionesCapitanVisitante = obsVisitante,
                        IncidentesGenerales = incidentesGenerales,
                        EnviadaRevisionEn = now,
                        CreadoEn = now,
                        ActualizadoEn = now,
                        CreadoPor = actorUsuarioId,
                        ActualizadoPor = actorUsuarioId
                    };

                    _dbContext.Vocaliases.Add(nuevaVocalia);
                    await _dbContext.SaveChangesAsync(cancellationToken);

                    vocaliaIdFinal = nuevaVocalia.Id;

                    foreach (var a in alineacionesReq)
                    {
                        _dbContext.Alineaciones.Add(MapNewAlineacion(a, vocaliaIdFinal, now, actorUsuarioId));
                    }

                    foreach (var e in eventosReq)
                    {
                        _dbContext.EventosPartidos.Add(MapNewEvento(e, vocaliaIdFinal, now, actorUsuarioId));
                    }

                    await _dbContext.SaveChangesAsync(cancellationToken);

                    var partidosActualizados = await _dbContext.Partidos
                        .Where(p => p.Id == partido.Id && p.AprobadoEn == null && p.ActualizadoEn == partido.ActualizadoEn)
                        .ExecuteUpdateAsync(s => s
                            .SetProperty(p => p.Estado, VocaliaMovilReglas.PartidoPendienteRevision)
                            .SetProperty(p => p.ActualizadoEn, now)
                            .SetProperty(p => p.ActualizadoPor, (long?)actorUsuarioId),
                            cancellationToken);

                    if (partidosActualizados != 1)
                    {
                        await tx.RollbackAsync(cancellationToken);
                        return BuildResult(
                            SincronizacionOutcomeKind.Conflict,
                            sincronizada: false,
                            resultado: SincronizacionResultados.Conflicto,
                            vocaliaId: null,
                            partidoId: partido.Id,
                            uuidSync: request.UuidSync,
                            version: null,
                            estadoVocalia: null,
                            estadoPartido: partido.Estado,
                            recibidaEnUtc: now,
                            errores: new[] { "El partido cambió concurrentemente durante la sincronización. Intenta nuevamente." });
                    }

                    versionFinal = nuevaVocalia.Version;
                    await tx.CommitAsync(cancellationToken);

                    return BuildResult(
                        SincronizacionOutcomeKind.Created,
                        sincronizada: true,
                        resultado: SincronizacionResultados.Sincronizada,
                        vocaliaId: vocaliaIdFinal,
                        partidoId: partido.Id,
                        uuidSync: request.UuidSync,
                        version: versionFinal,
                        estadoVocalia: VocaliaMovilReglas.VocaliaPendienteRevision,
                        estadoPartido: VocaliaMovilReglas.PartidoPendienteRevision,
                        recibidaEnUtc: now,
                        advertencias: advertencias);
                }
                else
                {
                    vocaliaIdFinal = vocaliaExistente!.Id;
                    var versionEsperada = request.VersionEsperada!.Value;

                    // Actualización con control de concurrencia optimista frente al portal web.
                    // El trigger de PostgreSQL incrementa 'version' automáticamente.
                    var vocaliasActualizadas = await _dbContext.Vocaliases
                        .Where(v =>
                            v.Id == vocaliaIdFinal &&
                            v.Version == versionEsperada &&
                            v.AprobadaEn == null &&
                            (v.Estado == VocaliaMovilReglas.VocaliaBorrador || v.Estado == VocaliaMovilReglas.VocaliaObservada))
                        .ExecuteUpdateAsync(s => s
                            .SetProperty(v => v.Estado, VocaliaMovilReglas.VocaliaPendienteRevision)
                            .SetProperty(v => v.InicioReal, inicioRealUtc)
                            .SetProperty(v => v.FinReal, finRealUtc)
                            .SetProperty(v => v.ArbitroPrincipal, arbitroPrincipal)
                            .SetProperty(v => v.ArbitroLinea1, arbitroLinea1)
                            .SetProperty(v => v.ArbitroLinea2, arbitroLinea2)
                            .SetProperty(v => v.GolesLocalCancha, request.GolesLocalCancha)
                            .SetProperty(v => v.GolesVisitanteCancha, request.GolesVisitanteCancha)
                            .SetProperty(v => v.NoPresentoLocal, request.NoPresentoLocal)
                            .SetProperty(v => v.NoPresentoVisitante, request.NoPresentoVisitante)
                            .SetProperty(v => v.InformeArbitro, informeArbitro)
                            .SetProperty(v => v.InformeVocal, informeVocal)
                            .SetProperty(v => v.ObservacionesCapitanLocal, obsLocal)
                            .SetProperty(v => v.ObservacionesCapitanVisitante, obsVisitante)
                            .SetProperty(v => v.IncidentesGenerales, incidentesGenerales)
                            .SetProperty(v => v.EnviadaRevisionEn, now)
                            .SetProperty(v => v.ActualizadoEn, now)
                            .SetProperty(v => v.ActualizadoPor, (long?)actorUsuarioId),
                            cancellationToken);

                    if (vocaliasActualizadas != 1)
                    {
                        await tx.RollbackAsync(cancellationToken);
                        return BuildResult(
                            SincronizacionOutcomeKind.Conflict,
                            sincronizada: false,
                            resultado: SincronizacionResultados.Conflicto,
                            vocaliaId: vocaliaIdFinal,
                            partidoId: partido.Id,
                            uuidSync: request.UuidSync,
                            version: vocaliaExistente.Version,
                            estadoVocalia: vocaliaExistente.Estado,
                            estadoPartido: partido.Estado,
                            recibidaEnUtc: now,
                            errores: new[] { "La vocalía cambió concurrentemente en el servidor. Actualiza la precarga antes de reenviar la corrección." });
                    }

                    // Reemplazo limpio de alineaciones (ninguna tabla referencia alineaciones.id),
                    // evitando colisiones temporales al intercambiar dorsales o capitanía.
                    await _dbContext.Alineaciones
                        .Where(a => a.VocaliaId == vocaliaIdFinal)
                        .ExecuteDeleteAsync(cancellationToken);

                    foreach (var a in alineacionesReq)
                    {
                        _dbContext.Alineaciones.Add(MapNewAlineacion(a, vocaliaIdFinal, now, actorUsuarioId));
                    }

                    // Actualización cuidadosa de eventos preservando FKs existentes en cargos_partido.
                    var eventosEnBd = await _dbContext.EventosPartidos
                        .Where(e => e.VocaliaId == vocaliaIdFinal)
                        .ToListAsync(cancellationToken);

                    var eventosPorUuid = eventosEnBd.ToDictionary(e => e.UuidSync);
                    var uuidsEnRequest = new HashSet<Guid>(eventosReq.Select(e => e.UuidSync));

                    var idsConCargos = eventosEnBd.Count == 0
                        ? new HashSet<long>()
                        : (await _dbContext.CargosPartidos
                            .AsNoTracking()
                            .Where(c => c.EventoId != null && eventosEnBd.Select(e => e.Id).Contains(c.EventoId.Value))
                            .Select(c => c.EventoId!.Value)
                            .Distinct()
                            .ToListAsync(cancellationToken))
                            .ToHashSet();

                    foreach (var evReq in eventosReq)
                    {
                        var tipoNormalizado = evReq.Tipo.Trim().ToUpperInvariant();
                        if (eventosPorUuid.TryGetValue(evReq.UuidSync, out var existente))
                        {
                            existente.EquipoId = evReq.EquipoId;
                            existente.JugadorEquipoId = evReq.JugadorEquipoId;
                            existente.JugadorRelacionadoId = evReq.JugadorRelacionadoId;
                            existente.Tipo = tipoNormalizado;
                            existente.Minuto = evReq.Minuto;
                            existente.Motivo = NormalizeOptionalText(evReq.Motivo);
                            existente.Observaciones = NormalizeOptionalText(evReq.Observaciones);
                            existente.Valido = true;
                            existente.ActualizadoEn = now;
                            existente.ActualizadoPor = actorUsuarioId;
                        }
                        else
                        {
                            _dbContext.EventosPartidos.Add(MapNewEvento(evReq, vocaliaIdFinal, now, actorUsuarioId));
                        }
                    }

                    foreach (var evBd in eventosEnBd)
                    {
                        if (uuidsEnRequest.Contains(evBd.UuidSync))
                            continue;

                        if (idsConCargos.Contains(evBd.Id))
                        {
                            if (evBd.Valido)
                            {
                                evBd.Valido = false;
                                evBd.ActualizadoEn = now;
                                evBd.ActualizadoPor = actorUsuarioId;
                            }

                            advertencias.Add(
                                $"El evento #{evBd.Id} ({evBd.Tipo}) eliminado en la corrección tiene cargos asociados; se marcó como no válido sin eliminarse físicamente.");
                        }
                        else
                        {
                            _dbContext.EventosPartidos.Remove(evBd);
                        }
                    }

                    await _dbContext.SaveChangesAsync(cancellationToken);

                    var partidosActualizados = await _dbContext.Partidos
                        .Where(p => p.Id == partido.Id && p.AprobadoEn == null && p.ActualizadoEn == partido.ActualizadoEn)
                        .ExecuteUpdateAsync(s => s
                            .SetProperty(p => p.Estado, VocaliaMovilReglas.PartidoPendienteRevision)
                            .SetProperty(p => p.ActualizadoEn, now)
                            .SetProperty(p => p.ActualizadoPor, (long?)actorUsuarioId),
                            cancellationToken);

                    if (partidosActualizados != 1)
                    {
                        await tx.RollbackAsync(cancellationToken);
                        return BuildResult(
                            SincronizacionOutcomeKind.Conflict,
                            sincronizada: false,
                            resultado: SincronizacionResultados.Conflicto,
                            vocaliaId: vocaliaIdFinal,
                            partidoId: partido.Id,
                            uuidSync: request.UuidSync,
                            version: vocaliaExistente.Version,
                            estadoVocalia: vocaliaExistente.Estado,
                            estadoPartido: partido.Estado,
                            recibidaEnUtc: now,
                            errores: new[] { "El partido cambió concurrentemente durante la corrección. Intenta nuevamente." });
                    }

                    versionFinal = await _dbContext.Vocaliases
                        .AsNoTracking()
                        .Where(v => v.Id == vocaliaIdFinal)
                        .Select(v => v.Version)
                        .SingleAsync(cancellationToken);

                    await tx.CommitAsync(cancellationToken);

                    return BuildResult(
                        SincronizacionOutcomeKind.Ok,
                        sincronizada: true,
                        resultado: SincronizacionResultados.Sincronizada,
                        vocaliaId: vocaliaIdFinal,
                        partidoId: partido.Id,
                        uuidSync: request.UuidSync,
                        version: versionFinal,
                        estadoVocalia: VocaliaMovilReglas.VocaliaPendienteRevision,
                        estadoPartido: VocaliaMovilReglas.PartidoPendienteRevision,
                        recibidaEnUtc: now,
                        advertencias: advertencias);
                }
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg)
            {
                await tx.RollbackAsync(cancellationToken);

                if (pg.SqlState == PostgresErrorCodes.UniqueViolation)
                {
                    return BuildResult(
                        SincronizacionOutcomeKind.Conflict,
                        sincronizada: false,
                        resultado: SincronizacionResultados.Conflicto,
                        vocaliaId: vocaliaExistente?.Id,
                        partidoId: partido.Id,
                        uuidSync: request.UuidSync,
                        version: vocaliaExistente?.Version,
                        estadoVocalia: vocaliaExistente?.Estado,
                        estadoPartido: partido.Estado,
                        recibidaEnUtc: now,
                        errores: new[] { $"Conflicto de unicidad en base de datos ({pg.ConstraintName})." });
                }

                if (pg.SqlState == PostgresErrorCodes.CheckViolation)
                {
                    return BuildResult(
                        SincronizacionOutcomeKind.BadRequest,
                        sincronizada: false,
                        resultado: SincronizacionResultados.RechazadaValidacion,
                        vocaliaId: vocaliaExistente?.Id,
                        partidoId: partido.Id,
                        uuidSync: request.UuidSync,
                        version: vocaliaExistente?.Version,
                        estadoVocalia: vocaliaExistente?.Estado,
                        estadoPartido: partido.Estado,
                        recibidaEnUtc: now,
                        errores: new[] { $"Los datos no cumplen la restricción de base de datos '{pg.ConstraintName}'." });
                }

                throw;
            }
        });
    }

    private async Task<List<string>> BuildWarningsAsync(
        Partido partido,
        DateTime? inicioRealUtc,
        short? golesLocalCancha,
        short? golesVisitanteCancha,
        bool noPresentoLocal,
        bool noPresentoVisitante,
        List<AlineacionSincronizarDto> alineacionesReq,
        List<EventoSincronizarDto> eventosReq,
        Dictionary<long, MembresiaValidacionRow> membresiasMap,
        CancellationToken cancellationToken)
    {
        var advertencias = new List<string>();

        // 1. Coherencia marcador vs eventos GOL y AUTOGOL
        if (golesLocalCancha.HasValue && golesVisitanteCancha.HasValue)
        {
            var golesLocalEventos = eventosReq.Count(e =>
            {
                var tipo = e.Tipo.Trim().ToUpperInvariant();
                return (tipo == VocaliaMovilReglas.EventoGol && e.EquipoId == partido.EquipoLocalId) ||
                       (tipo == VocaliaMovilReglas.EventoAutogol && e.EquipoId == partido.EquipoVisitanteId);
            });

            var golesVisitanteEventos = eventosReq.Count(e =>
            {
                var tipo = e.Tipo.Trim().ToUpperInvariant();
                return (tipo == VocaliaMovilReglas.EventoGol && e.EquipoId == partido.EquipoVisitanteId) ||
                       (tipo == VocaliaMovilReglas.EventoAutogol && e.EquipoId == partido.EquipoLocalId);
            });

            if (golesLocalEventos != golesLocalCancha.Value || golesVisitanteEventos != golesVisitanteCancha.Value)
            {
                advertencias.Add(
                    $"El marcador de cancha ({golesLocalCancha.Value}-{golesVisitanteCancha.Value}) difiere de los goles registrados en eventos ({golesLocalEventos}-{golesVisitanteEventos}). Se conservó la información para revisión de la Comisión Técnica.");
            }
        }

        // 2. No presentación con goles sin hora de inicio
        if ((noPresentoLocal || noPresentoVisitante) &&
            inicioRealUtc is null &&
            (golesLocalCancha is > 0 || golesVisitanteCancha is > 0))
        {
            advertencias.Add(
                "Se registraron goles sin hora de inicio real en un encuentro con no presentación. La Comisión Técnica deberá revisar el informe.");
        }

        // 3. Participantes con cambio posterior de habilitación o sanción activa
        var participantes = alineacionesReq.Where(a => a.Participo).ToList();
        if (participantes.Count > 0)
        {
            var fechaEncuentro = inicioRealUtc.HasValue
                ? FechaLiga.DesdeUtc(inicioRealUtc.Value)
                : (partido.Fecha ?? ReglasJugador.Hoy());

            var jugadorIdsParticipantes = participantes
                .Select(a => membresiasMap[a.JugadorEquipoId].JugadorId)
                .Distinct()
                .ToArray();

            var sancionadosActivos = await _dbContext.SancionesJugadors
                .AsNoTracking()
                .Where(s =>
                    jugadorIdsParticipantes.Contains(s.JugadorId) &&
                    s.Estado == SancionEstados.Activa &&
                    s.PartidosImpuestos > s.PartidosSancionCumplidos.Count)
                .Select(s => s.JugadorId)
                .Distinct()
                .ToListAsync(cancellationToken);

            var sancionadosSet = sancionadosActivos.ToHashSet();

            foreach (var p in participantes)
            {
                var mem = membresiasMap[p.JugadorEquipoId];
                var motivos = new List<string>();
                if (!mem.JugadorActivo)
                    motivos.Add("jugador inactivo");
                if (mem.FechaAlta > fechaEncuentro || (mem.FechaBaja.HasValue && mem.FechaBaja.Value <= fechaEncuentro))
                    motivos.Add("fuera de nómina vigente");
                if (!mem.Habilitado)
                    motivos.Add("inhabilitado en nómina");
                if (sancionadosSet.Contains(mem.JugadorId))
                    motivos.Add("sanción activa vigente");

                if (motivos.Count > 0)
                {
                    advertencias.Add(
                        $"El participante jugadorEquipoId={p.JugadorEquipoId} (equipo {p.EquipoId}) registra observación de habilitación ({string.Join(", ", motivos)}). Conservado para revisión de la Comisión Técnica.");
                }
            }
        }

        return advertencias;
    }

    private static Alineacione MapNewAlineacion(
        AlineacionSincronizarDto dto,
        long vocaliaId,
        DateTime now,
        long actorUsuarioId) =>
        new()
        {
            UuidSync = dto.UuidSync,
            VocaliaId = vocaliaId,
            EquipoId = dto.EquipoId,
            JugadorEquipoId = dto.JugadorEquipoId,
            NumeroCamiseta = dto.NumeroCamiseta,
            Titular = dto.Titular,
            Capitan = dto.Capitan,
            Participo = dto.Participo,
            PresentoCarnet = dto.PresentoCarnet,
            MinutoEntrada = dto.MinutoEntrada,
            MinutoSalida = dto.MinutoSalida,
            CreadoEn = now,
            ActualizadoEn = now,
            CreadoPor = actorUsuarioId,
            ActualizadoPor = actorUsuarioId
        };

    private static EventosPartido MapNewEvento(
        EventoSincronizarDto dto,
        long vocaliaId,
        DateTime now,
        long actorUsuarioId) =>
        new()
        {
            UuidSync = dto.UuidSync,
            VocaliaId = vocaliaId,
            EquipoId = dto.EquipoId,
            JugadorEquipoId = dto.JugadorEquipoId,
            JugadorRelacionadoId = dto.JugadorRelacionadoId,
            Tipo = dto.Tipo.Trim().ToUpperInvariant(),
            Minuto = dto.Minuto,
            Motivo = NormalizeOptionalText(dto.Motivo),
            Observaciones = NormalizeOptionalText(dto.Observaciones),
            Valido = true,
            CreadoEn = now,
            ActualizadoEn = now,
            CreadoPor = actorUsuarioId,
            ActualizadoPor = actorUsuarioId
        };

    private static bool IsSamePayload(
        Vocalias dbVocalia,
        List<Alineacione> dbAlineaciones,
        List<EventosPartido> dbEventos,
        DateTime? inicioRealUtc,
        DateTime? finRealUtc,
        string? arbitroPrincipal,
        string? arbitroLinea1,
        string? arbitroLinea2,
        short? golesLocalCancha,
        short? golesVisitanteCancha,
        bool noPresentoLocal,
        bool noPresentoVisitante,
        string? informeArbitro,
        string? informeVocal,
        string? obsLocal,
        string? obsVisitante,
        string? incidentesGenerales,
        List<AlineacionSincronizarDto> reqAlineaciones,
        List<EventoSincronizarDto> reqEventos)
    {
        if (!SameTimestamp(dbVocalia.InicioReal, inicioRealUtc) ||
            !SameTimestamp(dbVocalia.FinReal, finRealUtc) ||
            !SameText(dbVocalia.ArbitroPrincipal, arbitroPrincipal) ||
            !SameText(dbVocalia.ArbitroLinea1, arbitroLinea1) ||
            !SameText(dbVocalia.ArbitroLinea2, arbitroLinea2) ||
            dbVocalia.GolesLocalCancha != golesLocalCancha ||
            dbVocalia.GolesVisitanteCancha != golesVisitanteCancha ||
            dbVocalia.NoPresentoLocal != noPresentoLocal ||
            dbVocalia.NoPresentoVisitante != noPresentoVisitante ||
            !SameText(dbVocalia.InformeArbitro, informeArbitro) ||
            !SameText(dbVocalia.InformeVocal, informeVocal) ||
            !SameText(dbVocalia.ObservacionesCapitanLocal, obsLocal) ||
            !SameText(dbVocalia.ObservacionesCapitanVisitante, obsVisitante) ||
            !SameText(dbVocalia.IncidentesGenerales, incidentesGenerales))
        {
            return false;
        }

        if (dbAlineaciones.Count != reqAlineaciones.Count)
            return false;

        var dbAlineacionesOrd = dbAlineaciones.OrderBy(a => a.UuidSync).ToList();
        var reqAlineacionesOrd = reqAlineaciones.OrderBy(a => a.UuidSync).ToList();
        for (var i = 0; i < dbAlineacionesOrd.Count; i++)
        {
            var a = dbAlineacionesOrd[i];
            var b = reqAlineacionesOrd[i];
            if (a.UuidSync != b.UuidSync ||
                a.EquipoId != b.EquipoId ||
                a.JugadorEquipoId != b.JugadorEquipoId ||
                a.NumeroCamiseta != b.NumeroCamiseta ||
                a.Titular != b.Titular ||
                a.Capitan != b.Capitan ||
                a.Participo != b.Participo ||
                a.PresentoCarnet != b.PresentoCarnet ||
                a.MinutoEntrada != b.MinutoEntrada ||
                a.MinutoSalida != b.MinutoSalida)
            {
                return false;
            }
        }

        if (dbEventos.Count != reqEventos.Count)
            return false;

        var dbEventosOrd = dbEventos.OrderBy(e => e.UuidSync).ToList();
        var reqEventosOrd = reqEventos.OrderBy(e => e.UuidSync).ToList();
        for (var i = 0; i < dbEventosOrd.Count; i++)
        {
            var a = dbEventosOrd[i];
            var b = reqEventosOrd[i];
            if (a.UuidSync != b.UuidSync ||
                a.EquipoId != b.EquipoId ||
                a.JugadorEquipoId != b.JugadorEquipoId ||
                a.JugadorRelacionadoId != b.JugadorRelacionadoId ||
                !string.Equals(a.Tipo, b.Tipo.Trim().ToUpperInvariant(), StringComparison.Ordinal) ||
                a.Minuto != b.Minuto ||
                !SameText(a.Motivo, NormalizeOptionalText(b.Motivo)) ||
                !SameText(a.Observaciones, NormalizeOptionalText(b.Observaciones)))
            {
                return false;
            }
        }

        return true;
    }

    private static bool SameTimestamp(DateTime? a, DateTime? b)
    {
        if (!a.HasValue && !b.HasValue)
            return true;
        if (!a.HasValue || !b.HasValue)
            return false;

        var utcA = NormalizeOptionalUtc(a)!.Value;
        var utcB = NormalizeOptionalUtc(b)!.Value;
        return Math.Abs((utcA - utcB).Ticks) < TimeSpan.TicksPerMillisecond;
    }

    private static bool SameText(string? a, string? b) =>
        string.Equals(NormalizeOptionalText(a), NormalizeOptionalText(b), StringComparison.Ordinal);

    private static string? NormalizeOptionalText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        return value.Trim();
    }

    private static DateTime? NormalizeOptionalUtc(DateTime? value)
    {
        if (!value.HasValue)
            return null;

        return value.Value.Kind switch
        {
            DateTimeKind.Utc => value.Value,
            DateTimeKind.Local => value.Value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)
        };
    }

    private static SincronizacionExecutionResult BuildResult(
        SincronizacionOutcomeKind outcome,
        bool sincronizada,
        string resultado,
        long? vocaliaId,
        long partidoId,
        Guid uuidSync,
        int? version,
        string? estadoVocalia,
        string? estadoPartido,
        DateTime recibidaEnUtc,
        IReadOnlyList<string>? advertencias = null,
        IReadOnlyList<string>? errores = null) =>
        new(
            outcome,
            new SincronizarVocaliaResponseDto(
                Sincronizada: sincronizada,
                Resultado: resultado,
                VocaliaId: vocaliaId,
                PartidoId: partidoId,
                UuidSync: uuidSync,
                Version: version,
                EstadoVocalia: estadoVocalia,
                EstadoPartido: estadoPartido,
                RecibidaEnUtc: recibidaEnUtc,
                Advertencias: advertencias ?? Array.Empty<string>(),
                Errores: errores ?? Array.Empty<string>()));

    private static string ComputePreloadVersion(
        long partidoId,
        long partidoTicks,
        long designacionTicks,
        int vocaliaVersion,
        long vocaliaTicks,
        int totalMembresias,
        long maxMembresiaTicks,
        int totalSanciones,
        long maxSancionTicks)
    {
        var raw = string.Create(
            CultureInfo.InvariantCulture,
            $"{partidoId}|{partidoTicks}|{designacionTicks}|{vocaliaVersion}|{vocaliaTicks}|{totalMembresias}|{maxMembresiaTicks}|{totalSanciones}|{maxSancionTicks}");

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return $"v1-{Convert.ToHexString(hash, 0, 8).ToLowerInvariant()}";
    }

    private sealed record MembresiaValidacionRow(
        long Id,
        long EquipoId,
        long JugadorId,
        bool JugadorActivo,
        bool Habilitado,
        DateOnly FechaAlta,
        DateOnly? FechaBaja);
}
