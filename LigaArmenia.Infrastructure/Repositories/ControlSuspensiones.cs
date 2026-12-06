using LigaArmenia.Application.DTOs.Common;
using LigaArmenia.Application.DTOs.Reuniones;
using LigaArmenia.Application.Interfaces.Services;
using LigaArmenia.Domain.Constants;
using LigaArmenia.Domain.Entities;
using LigaArmenia.Domain.Rules;
using LigaArmenia.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace LigaArmenia.Infrastructure.Repositories;

public sealed class ControlSuspensiones(LigaArmeniaDbContext db) : IConsultaSuspensionService
{
    public IQueryable<long> JugadoresSuspendidos() => db.SancionesJugadors.AsNoTracking()
        .Where(s => s.Estado == SancionEstados.Activa && s.PartidosImpuestos > s.PartidosSancionCumplidos.Count)
        .Select(s => s.JugadorId).Distinct();

    public Task<bool> TieneSuspensionConfirmadaAsync(long jugadorId, DateTime? inicioUtc, CancellationToken ct)
    {
        if (jugadorId <= 0) throw new ArgumentOutOfRangeException(nameof(jugadorId));
        if (inicioUtc is DateTime fecha && fecha.Kind != DateTimeKind.Utc)
            throw new ArgumentException("La fecha del encuentro debe estar en UTC.", nameof(inicioUtc));
        return SuspendidasEn(inicioUtc).AnyAsync(s => s.JugadorId == jugadorId, ct);
    }

    private IQueryable<SancionesJugador> SuspendidasEn(DateTime? inicio)
    {
        var q = db.SancionesJugadors.AsNoTracking();
        if (inicio is not DateTime fecha)
            return q.Where(s => s.Estado == SancionEstados.Activa && s.PartidosImpuestos > s.PartidosSancionCumplidos.Count);

        // Subconsulta correlacionada explícita (sin navegación Partido.Vocalias en el Count filtrado):
        // EF Core no traduce de forma fiable Count(c => c.Partido.Vocalias...) al componer joins.
        return q.Where(s => (s.Estado == SancionEstados.Activa || s.Estado == SancionEstados.Cumplida)
            && s.ResueltaEn != null && s.ResueltaEn <= fecha
            && s.PartidosImpuestos > db.PartidosSancionCumplidos.Count(c =>
                c.SancionId == s.Id
                && db.Vocaliases.Any(v =>
                    v.PartidoId == c.PartidoId
                    && v.InicioReal != null
                    && v.InicioReal < fecha)));
    }

    public async Task<IReadOnlyList<IncidenciaSuspensionDto>> IncidenciasAsync(long vocaliaId, DateTime? inicio, CancellationToken ct)
    {
        // Se materializa primero la alineación para evitar un Join sobre navegaciones
        // compuesto con la subconsulta de sanciones (no traducible por EF Core).
        var participantes = await db.Alineaciones.AsNoTracking()
            .Where(a => a.VocaliaId == vocaliaId && a.Participo)
            .Select(a => new
            {
                JugadorId = a.JugadoresEquipo.JugadorId,
                EquipoNombre = a.Equipo.Nombre
            })
            .ToListAsync(ct);

        if (participantes.Count == 0)
            return Array.Empty<IncidenciaSuspensionDto>();

        var jugadorIds = participantes.Select(p => p.JugadorId).Distinct().ToArray();

        var sanciones = await SuspendidasEn(inicio)
            .Where(s => jugadorIds.Contains(s.JugadorId))
            .Select(s => new { s.Id, s.JugadorId, JugadorNombre = s.Jugador.Nombres })
            .ToListAsync(ct);

        if (sanciones.Count == 0)
            return Array.Empty<IncidenciaSuspensionDto>();

        return sanciones
            .SelectMany(s => participantes
                .Where(p => p.JugadorId == s.JugadorId)
                .Select(p => new IncidenciaSuspensionDto(s.Id, s.JugadorNombre, p.EquipoNombre)))
            .Distinct()
            .OrderBy(x => x.Jugador)
            .ThenBy(x => x.SancionId)
            .ToList();
    }

    internal async Task<OperationResult> RegistrarCumplimientosAsync(long vocaliaId, long partidoId, long localId, long visitanteId,
        DateTime inicio, long actorId, DateTime now, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("El cumplimiento requiere una transacción de aprobación.");

        var fecha = FechaLiga.DesdeUtc(inicio);
        var candidatos = await SuspendidasEn(inicio).Where(s => db.JugadoresEquipos.Any(m =>
                m.JugadorId == s.JugadorId && m.FechaAlta <= fecha
                && (m.FechaBaja == null || m.FechaBaja > fecha)
                && (m.EquipoId == localId || m.EquipoId == visitanteId))
                && !db.Alineaciones.Any(a => a.VocaliaId == vocaliaId
                    && a.JugadoresEquipo.JugadorId == s.JugadorId && a.Participo))
            .Select(s => new { s.Id, s.JugadorId, s.ResueltaEn })
            .OrderBy(s => s.Id).ToListAsync(ct);

        if (candidatos.Count == 0) return OperationResult.Ok();
        if (!await db.Partidos.AnyAsync(p => p.Id == partidoId && p.Fecha != null, ct)
            || !await db.Alineaciones.AnyAsync(a => a.VocaliaId == vocaliaId && a.EquipoId == localId
                && a.JugadoresEquipo.EquipoId == localId && a.Participo, ct)
            || !await db.Alineaciones.AnyAsync(a => a.VocaliaId == vocaliaId && a.EquipoId == visitanteId
                && a.JugadoresEquipo.EquipoId == visitanteId && a.Participo, ct))
            return OperationResult.Fail("No se puede acreditar la suspensión: falta programación o alineaciones válidas de ambos equipos.");

        if (candidatos.GroupBy(s => s.JugadorId).Any(g => g.Count() > 1))
            return OperationResult.Fail("Hay sanciones simultáneas. La comisión debe determinar el orden de cumplimiento antes de aprobar.");

        foreach (var s in candidatos)
        {
            var filas = await db.SancionesJugadors.FromSqlInterpolated(
                $"SELECT * FROM ldbla.sanciones_jugador WHERE id = {s.Id} FOR UPDATE")
                .AsNoTracking().ToListAsync(ct);
            var actual = filas.SingleOrDefault();
            if (actual is null || actual.Estado is not (SancionEstados.Activa or SancionEstados.Cumplida)
                || actual.ResueltaEn != s.ResueltaEn)
                return OperationResult.Fail("La sanción cambió durante la revisión. Actualice el informe.");

            var membresias = await db.JugadoresEquipos.AsNoTracking().Where(m => m.JugadorId == s.JugadorId)
                .Select(m => new { m.EquipoId, m.FechaAlta, m.FechaBaja }).ToListAsync(ct);
            if (membresias.Count(m => m.FechaAlta <= fecha && (m.FechaBaja == null || m.FechaBaja > fecha)
                && (m.EquipoId == localId || m.EquipoId == visitanteId)) != 1)
                return OperationResult.Fail("La nómina histórica del jugador sancionado es ambigua. Revise su equipo antes de aprobar.");

            var registros = await db.PartidosSancionCumplidos.AsNoTracking().Where(c => c.SancionId == s.Id)
                .Select(c => new { c.PartidoId, Inicio = c.Partido.Vocalias == null ? null : c.Partido.Vocalias.InicioReal })
                .ToListAsync(ct);
            if (registros.Any(c => c.PartidoId == partidoId)) continue;
            if (actual.Estado == SancionEstados.Cumplida || registros.Count >= actual.PartidosImpuestos
                || registros.Any(c => c.Inicio == null || c.Inicio >= inicio))
                return OperationResult.Fail("Existe cumplimiento posterior o inconsistente. La comisión debe revisar el historial antes de aprobar este partido.");

            var equipos = membresias.Select(m => m.EquipoId).Distinct().ToArray();
            var otros = await db.Vocaliases.AsNoTracking().Where(v => v.PartidoId != partidoId
                    && v.InicioReal != null && v.InicioReal >= actual.ResueltaEn
                    && v.FinReal != null && v.FinReal > v.InicioReal && v.Partido.Fecha != null
                    && !v.NoPresentoLocal && !v.NoPresentoVisitante
                    && (equipos.Contains(v.Partido.EquipoLocalId) || equipos.Contains(v.Partido.EquipoVisitanteId))
                    && ((v.InicioReal < inicio && (v.Estado == ReunionReglas.PendienteRevision || v.Estado == ReunionReglas.EnRevision || v.Estado == ReunionReglas.Observada))
                        || (v.InicioReal >= inicio && v.Estado == ReunionReglas.Aprobada)))
                .Select(v => new { Inicio = v.InicioReal!.Value, v.Partido.EquipoLocalId, v.Partido.EquipoVisitanteId })
                .ToListAsync(ct);
            if (otros.Any(v => membresias.Any(m => (m.EquipoId == v.EquipoLocalId || m.EquipoId == v.EquipoVisitanteId)
                && m.FechaAlta <= FechaLiga.DesdeUtc(v.Inicio) && (m.FechaBaja == null || m.FechaBaja > FechaLiga.DesdeUtc(v.Inicio)))))
                return OperationResult.Fail("Hay partidos anteriores sin resolver o posteriores ya aprobados del equipo del jugador. Revise el orden cronológico de la suspensión.");

            var registro = new PartidosSancionCumplido
            {
                SancionId = s.Id, PartidoId = partidoId, RegistradoEn = now,
                CreadoEn = now, ActualizadoEn = now, CreadoPor = actorId, ActualizadoPor = actorId
            };
            db.PartidosSancionCumplidos.Add(registro);
            try { await db.SaveChangesAsync(ct); }
            finally { db.Entry(registro).State = EntityState.Detached; }

            var cantidad = registros.Count + 1;
            var estado = cantidad == actual.PartidosImpuestos ? SancionEstados.Cumplida : SancionEstados.Activa;
            var afectados = await db.SancionesJugadors.Where(x => x.Id == s.Id && x.Estado == SancionEstados.Activa
                && x.PartidosImpuestos == actual.PartidosImpuestos && x.PartidosSancionCumplidos.Count == cantidad)
                .ExecuteUpdateAsync(x => x.SetProperty(a => a.Estado, estado)
                    .SetProperty(a => a.ActualizadoEn, now).SetProperty(a => a.ActualizadoPor, (long?)actorId), ct);
            if (afectados != 1)
                return OperationResult.Fail("La sanción cambió durante el cumplimiento. No se guardó la aprobación.");
        }
        return OperationResult.Ok();
    }
}
