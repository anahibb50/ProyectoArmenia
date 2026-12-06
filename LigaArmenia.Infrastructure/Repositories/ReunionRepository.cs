using LigaArmenia.Domain.Constants;
using LigaArmenia.Application.DTOs.Common;
using LigaArmenia.Application.DTOs.Reuniones;
using LigaArmenia.Application.Interfaces.Repositories;
using LigaArmenia.Domain.Entities;
using LigaArmenia.Domain.Rules;
using LigaArmenia.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Data;

namespace LigaArmenia.Infrastructure.Repositories;

public sealed class ReunionRepository(LigaArmeniaDbContext db, ControlSuspensiones control) : IReunionRepository
{
    public async Task<IReadOnlyList<ReunionItemDto>> ListAsync(string[] tipos, CancellationToken ct) =>
        await db.Reuniones.AsNoTracking().Where(r => tipos.Contains(r.Tipo))
            .OrderByDescending(r => r.Fecha).ThenByDescending(r => r.Id)
            .Select(r => new ReunionItemDto(r.Id, r.Fecha, r.Tipo, r.NumeroActa, r.Observaciones)).ToListAsync(ct);

    public async Task<bool> AddAsync(Reunione reunion, CancellationToken ct)
    {
        db.Reuniones.Add(reunion);
        try { await db.SaveChangesAsync(ct); return true; }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg &&
            pg.SqlState == PostgresErrorCodes.UniqueViolation && pg.ConstraintName == "reuniones_numero_acta_key")
        {
            db.Entry(reunion).State = EntityState.Detached;
            return false;
        }
    }

    private IQueryable<Vocalias> RevisionQuery() => db.Vocaliases.AsNoTracking().Where(v =>
        v.Estado == ReunionReglas.PendienteRevision || v.Estado == ReunionReglas.EnRevision ||
        v.Estado == ReunionReglas.Observada || v.Estado == ReunionReglas.Aprobada);

    public async Task<IReadOnlyList<VocaliaRevisionDto>> ListVocaliasAsync(string? estado, CancellationToken ct)
    {
        var q = RevisionQuery();
        if (estado is not null) q = q.Where(v => v.Estado == estado);
        return await q.OrderByDescending(v => v.Partido.Fecha).ThenByDescending(v => v.Id)
            .Select(v => new VocaliaRevisionDto(v.Id, v.PartidoId, v.Partido.Fecha, v.Partido.Equipo.Nombre,
                v.Partido.EquipoNavigation.Nombre, v.Estado, v.GolesLocalCancha, v.GolesVisitanteCancha, v.IncidentesGenerales))
            .ToListAsync(ct);
    }

    public async Task<VocaliaRevisionDetalleDto?> GetVocaliaAsync(long id, CancellationToken ct)
    {
        var datos = await RevisionQuery().Where(v => v.Id == id)
            .Select(v => new { v.InicioReal, Detalle = new VocaliaRevisionDetalleDto(v.Id,
                v.Partido.Equipo.Nombre, v.Partido.EquipoNavigation.Nombre, v.Estado, v.GolesLocalCancha,
                v.GolesVisitanteCancha, v.Partido.GolesLocalOficial, v.Partido.GolesVisitanteOficial,
                v.InformeArbitro, v.InformeVocal, v.IncidentesGenerales, v.ObservacionesCapitanLocal,
                v.ObservacionesCapitanVisitante, v.Version, v.NoPresentoLocal, v.NoPresentoVisitante)
                { NoHizoVocalia = v.NoHizoVocalia, MalaVocalia = v.MalaVocalia, PagosDeudasNotas = v.PagosDeudasNotas } })
            .SingleOrDefaultAsync(ct);
        if (datos is null) return null;
        var incidencias = await control.IncidenciasAsync(id, datos.InicioReal, ct);
        return datos.Detalle with { IncidenciasSuspension = incidencias };
    }

    public async Task<IReadOnlyList<RevisionHistorialDto>> GetHistorialAsync(long id, CancellationToken ct) =>
        await db.RevisionesVocalia.AsNoTracking().Where(r => r.VocaliaId == id)
            .OrderByDescending(r => r.RevisadaEn).ThenByDescending(r => r.Id)
            .Select(r => new RevisionHistorialDto(r.Id, r.ReunionId, r.Decision, r.GolesLocalResueltos,
                r.GolesVisitanteResueltos, r.TipoResultado, r.Fundamento, r.RevisadaEn, r.CreadoPor)).ToListAsync(ct);

    public async Task<bool> IniciarRevisionAsync(long id, int version, long actorId, DateTime now, CancellationToken ct)
        => (await CambiarRevisionAsync(id, version, null, actorId, now, ct)).Succeeded;

    public Task<OperationResult> ResolverVocaliaAsync(ResolverVocaliaDto dto, long actorId, DateTime now, CancellationToken ct)
        => CambiarRevisionAsync(dto.VocaliaId, dto.Version, dto, actorId, now, ct);

    private async Task<OperationResult> CambiarRevisionAsync(long id, int version, ResolverVocaliaDto? dto,
        long actorId, DateTime now, CancellationToken ct)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var actual = await db.Vocaliases.AsNoTracking().Where(v => v.Id == id && v.Version == version)
                .Select(v => new { v.PartidoId, v.Estado, v.AprobadaEn, v.GolesLocalCancha, v.GolesVisitanteCancha,
                    v.NoPresentoLocal, v.NoPresentoVisitante, v.InicioReal, v.FinReal,
                    v.Partido.EquipoLocalId, v.Partido.EquipoVisitanteId, PartidoEstado = v.Partido.Estado,
                    PartidoAprobadoEn = v.Partido.AprobadoEn, PartidoActualizadoEn = v.Partido.ActualizadoEn,
                    PartidoFecha = v.Partido.Fecha })
                .SingleOrDefaultAsync(ct);
            if (actual is null || actual.AprobadaEn is not null || actual.PartidoAprobadoEn is not null ||
                actual.Estado is not (ReunionReglas.PendienteRevision or ReunionReglas.EnRevision) || actual.PartidoEstado != actual.Estado)
                return OperationResult.Fail("La vocalía, el partido o el acta no están disponibles para esta operación. Actualice los datos.");
            if (dto is null && actual.Estado != ReunionReglas.PendienteRevision) return OperationResult.Fail("La vocalía ya no está pendiente de revisión.");

            var aprobar = dto?.Decision is ReunionReglas.Aprobada or ReunionReglas.Modificada;
            var partidoJugado = !actual.NoPresentoLocal && !actual.NoPresentoVisitante;
            if (aprobar && partidoJugado)
            {
                if (actual.InicioReal is not DateTime inicioReal || actual.FinReal is not DateTime finReal
                    || inicioReal >= finReal || finReal > now)
                    return OperationResult.Fail("Registre horas reales de inicio y finalización válidas antes de aprobar el partido.");
                var fechaEncuentro = FechaLiga.DesdeUtc(inicioReal);
                var participantes = await db.Alineaciones.AsNoTracking()
                    .Where(a => a.VocaliaId == id && a.Participo)
                    .Select(a => new { a.EquipoId, EquipoNominaId = a.JugadoresEquipo.EquipoId,
                        a.JugadoresEquipo.JugadorId, a.JugadoresEquipo.FechaAlta, a.JugadoresEquipo.FechaBaja })
                    .ToListAsync(ct);
                if (actual.EquipoLocalId == actual.EquipoVisitanteId ||
                    participantes.Any(a => (a.EquipoId != actual.EquipoLocalId && a.EquipoId != actual.EquipoVisitanteId)
                        || a.EquipoId != a.EquipoNominaId || a.FechaAlta > fechaEncuentro
                        || (a.FechaBaja.HasValue && a.FechaBaja.Value <= fechaEncuentro)))
                    return OperationResult.Fail("Hay participantes con equipo o nómina histórica inconsistentes. Revise las alineaciones antes de aprobar.");
                if (participantes.GroupBy(a => a.JugadorId).Any(g => g.Count() > 1))
                    return OperationResult.Fail("Un jugador figura más de una vez como participante del encuentro. Revise las alineaciones.");
                if (!participantes.Any(a => a.EquipoId == actual.EquipoLocalId)
                    || !participantes.Any(a => a.EquipoId == actual.EquipoVisitanteId))
                    return OperationResult.Fail("Registre participantes válidos de ambos equipos antes de aprobar el partido.");
            }
            if (aprobar && (await control.IncidenciasAsync(id, actual.InicioReal, ct)).Count != 0)
                return OperationResult.Fail("Hay participación de jugadores suspendidos. Mantenga el informe en revisión hasta disponer de la resolución reglamentaria correspondiente.");
            short? local = null, visitante = null;
            string? tipo = null;
            if (dto is not null)
            {
                if (await db.Reuniones.AsNoTracking().Where(r => r.Id == dto.ReunionId && r.Tipo == ReunionReglas.Tecnica
                    && r.NumeroActa != null && r.NumeroActa.Trim() != "").Select(r => (DateOnly?)r.Fecha)
                    .SingleOrDefaultAsync(ct) is not DateOnly fechaActa) return OperationResult.Fail("Seleccione un acta técnica válida.");
                if (actual.PartidoFecha is not DateOnly fechaPartido)
                    return OperationResult.Fail("El partido no tiene fecha programada. No se puede verificar el acta.");
                if (fechaActa > FechaLiga.DesdeUtc(now))
                    return OperationResult.Fail("No se puede utilizar un acta con fecha futura.");
                if (fechaActa < fechaPartido)
                    return OperationResult.Fail("La fecha del acta no puede ser anterior a la fecha del partido.");
                if (aprobar && partidoJugado && actual.FinReal is DateTime finPartido
                    && fechaActa < FechaLiga.DesdeUtc(finPartido))
                    return OperationResult.Fail("La fecha del acta no puede ser anterior a la finalización real del partido.");
                if (dto.Decision == ReunionReglas.Aprobada)
                {
                    local = actual.GolesLocalCancha; visitante = actual.GolesVisitanteCancha; tipo = ReunionReglas.Cancha;
                    if (actual.NoPresentoLocal || actual.NoPresentoVisitante) return OperationResult.Fail("La no presentación requiere una resolución reglamentaria.");
                }
                else if (dto.Decision == ReunionReglas.Modificada)
                {
                    tipo = dto.TipoResultado;
                    if (actual.NoPresentoLocal && actual.NoPresentoVisitante)
                        return OperationResult.Fail("Ambos equipos constan como ausentes. No se puede adjudicar el resultado a un rival sin resolución específica.");
                    var noPresentacion = actual.NoPresentoLocal || actual.NoPresentoVisitante;
                    if (noPresentacion != (tipo == ReunionReglas.NoPresentacion))
                        return OperationResult.Fail("El tipo de resultado debe coincidir con la no presentación registrada en la vocalía.");
                    if (noPresentacion)
                    {
                        if (actual.InicioReal is null && (actual.GolesLocalCancha is > 0 || actual.GolesVisitanteCancha is > 0))
                            return OperationResult.Fail("Hay goles registrados sin hora de inicio. Aclare el informe antes de resolver la no presentación.");
                        var rival = actual.NoPresentoLocal ? actual.GolesVisitanteCancha : actual.GolesLocalCancha;
                        var golesRival = (short)Math.Max(2, actual.InicioReal.HasValue ? (int)(rival ?? 0) : 0);
                        local = actual.NoPresentoLocal ? (short)0 : golesRival;
                        visitante = actual.NoPresentoVisitante ? (short)0 : golesRival;
                    }
                    else
                    {
                        local = dto.GolesLocal; visitante = dto.GolesVisitante;
                    }
                }
                if (aprobar && (local is null or < 0 || visitante is null or < 0)) return OperationResult.Fail("El marcador oficial debe tener ambos valores no negativos.");
            }
            var estadoVocalia = dto is null ? ReunionReglas.EnRevision : aprobar ? ReunionReglas.Aprobada : ReunionReglas.Observada;
            var estadoPartido = dto is null ? ReunionReglas.EnRevision : aprobar ? "APROBADO" : "OBSERVADO";

            // El trigger de PostgreSQL incrementa la versión. Se verifica la versión leída por el usuario.
            var vocalias = await db.Vocaliases.Where(v => v.Id == id && v.Version == version && v.Estado == actual.Estado
                && v.AprobadaEn == null).ExecuteUpdateAsync(s => s
                    .SetProperty(v => v.Estado, estadoVocalia)
                    .SetProperty(v => v.AprobadaEn, aprobar ? (DateTime?)now : null)
                    .SetProperty(v => v.ActualizadoEn, now)
                    .SetProperty(v => v.ActualizadoPor, (long?)actorId), ct);
            if (vocalias != 1) return OperationResult.Fail("La vocalía, el partido o el acta no están disponibles para esta operación. Actualice los datos.");

            var partidos = db.Partidos.Where(m => m.Id == actual.PartidoId && m.Estado == actual.PartidoEstado
                && m.AprobadoEn == null && m.ActualizadoEn == actual.PartidoActualizadoEn);
            var afectados = aprobar
                ? await partidos.ExecuteUpdateAsync(s => s.SetProperty(m => m.Estado, estadoPartido)
                    .SetProperty(m => m.GolesLocalOficial, local).SetProperty(m => m.GolesVisitanteOficial, visitante)
                    .SetProperty(m => m.TipoResultado, tipo).SetProperty(m => m.MotivoResultado, dto!.Fundamento)
                    .SetProperty(m => m.AprobadoEn, (DateTime?)now).SetProperty(m => m.ActualizadoEn, now)
                    .SetProperty(m => m.ActualizadoPor, (long?)actorId), ct)
                : await partidos.ExecuteUpdateAsync(s => s.SetProperty(m => m.Estado, estadoPartido)
                    .SetProperty(m => m.ActualizadoEn, now).SetProperty(m => m.ActualizadoPor, (long?)actorId), ct);
            if (afectados != 1) return OperationResult.Fail("La vocalía, el partido o el acta no están disponibles para esta operación. Actualice los datos."); // Dispose revierte también el cambio de vocalía.

            if (dto is not null)
            {
                var revision = new RevisionesVocalium { VocaliaId = id, ReunionId = dto.ReunionId,
                    Decision = dto.Decision, GolesLocalResueltos = local, GolesVisitanteResueltos = visitante,
                    TipoResultado = tipo, Fundamento = dto.Fundamento, RevisadaEn = now, CreadoEn = now,
                    ActualizadoEn = now, CreadoPor = actorId, ActualizadoPor = actorId };
                db.RevisionesVocalia.Add(revision);
                try
                {
                    await db.SaveChangesAsync(ct);
                }
                catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg &&
                    pg.SqlState == PostgresErrorCodes.ForeignKeyViolation)
                {
                    db.Entry(revision).State = EntityState.Detached;
                    return OperationResult.Fail(
                        "No se pudo registrar la revisión: el acta técnica seleccionada no es válida o no existe. Actualice la página e intente nuevamente.");
                }
                finally
                {
                    if (db.Entry(revision).State != EntityState.Detached)
                        db.Entry(revision).State = EntityState.Detached;
                }
            }
            if (aprobar && partidoJugado)
            {
                var cumplimiento = await control.RegistrarCumplimientosAsync(id, actual.PartidoId, actual.EquipoLocalId,
                    actual.EquipoVisitanteId, actual.InicioReal!.Value, actorId, now, ct);
                if (!cumplimiento.Succeeded) return cumplimiento;
            }
            await tx.CommitAsync(ct);
            return OperationResult.Ok("Resolución de vocalía registrada.");
        });
    }
}
