using System.Data;
using LigaArmenia.Application.DTOs.Common;
using LigaArmenia.Application.DTOs.Competencia;
using LigaArmenia.Application.Interfaces.Repositories;
using LigaArmenia.Domain.Constants;
using LigaArmenia.Domain.Entities;
using LigaArmenia.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using static LigaArmenia.Domain.Rules.CalendarioReglas;

namespace LigaArmenia.Infrastructure.Repositories;

public sealed class CompetenciaRepository(LigaArmeniaDbContext db) : ICompetenciaRepository
{
    private const short PrimeraEtapa = 1;

    private static readonly System.Linq.Expressions.Expression<Func<Partido, PartidoCompetencia>> Proyeccion =
        p => new(p.Id, p.CategoriaId, p.Etapa, p.Fase, p.GrupoFase, p.Fecha,
            p.Horario == null ? null : new TurnoCompetencia(p.Horario.Id, p.Horario.HoraInicio, p.Horario.HoraFin),
            p.EquipoLocalId, p.Equipo.Nombre, p.EquipoVisitanteId, p.EquipoNavigation.Nombre,
            p.Estado, p.GolesLocalOficial, p.GolesVisitanteOficial,
            p.Estado == VocaliaMovilReglas.PartidoBorrador || p.Estado == VocaliaMovilReglas.PartidoProgramado
                || p.Estado == VocaliaMovilReglas.PartidoDiferido,
            p.Vocalias == null && p.DesignacionesVocalium == null && !p.CargosPartidos.Any()
                && !p.PartidosSancionCumplidos.Any(), p.Vocalias != null, p.Cancha.Nombre);

    private IQueryable<Horario> TurnosValidos => db.Horarios.AsNoTracking()
        .Where(h => h.Activo && h.HoraInicio >= Apertura && h.HoraFin <= Cierre && h.HoraInicio < h.HoraFin);

    public async Task<IReadOnlyList<CategoriaCompetencia>> CategoriasAsync(CancellationToken ct) =>
        await db.Categorias.AsNoTracking().OrderByDescending(c => c.Temporada.Activa)
            .ThenByDescending(c => c.TemporadaId).ThenBy(c => c.Nombre)
            .Select(c => new CategoriaCompetencia(c.Id, c.Temporada.Nombre, c.Nombre, c.Serie,
                c.Etapas.OrderBy(e => e.Numero).Select(e => new EtapaCompetencia(e.Numero, e.Nombre, e.Formato))
                    .ToList()))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<EquipoCompetencia>> EquiposAsync(short categoriaId, CancellationToken ct) =>
        await db.Equipos.AsNoTracking().Where(e => e.CategoriaId == categoriaId && e.Activo)
            .OrderBy(e => e.Nombre).ThenBy(e => e.Id).Select(e => new EquipoCompetencia(e.Id, e.Nombre)).ToListAsync(ct);

    public async Task<IReadOnlyList<TurnoCompetencia>> TurnosAsync(CancellationToken ct) =>
        await TurnosValidos.OrderBy(h => h.HoraInicio).ThenBy(h => h.HoraFin)
            .Select(h => new TurnoCompetencia(h.Id, h.HoraInicio, h.HoraFin)).ToListAsync(ct);

    public async Task<IReadOnlyList<PartidoCompetencia>> PartidosAsync(short categoriaId, short etapa,
        bool publico, CancellationToken ct)
    {
        var query = db.Partidos.AsNoTracking().Where(p => p.CategoriaId == categoriaId && p.Etapa == etapa);
        if (publico)
            query = query.Where(p => p.Estado == VocaliaMovilReglas.PartidoAprobado
                || (p.Estado == VocaliaMovilReglas.PartidoProgramado && p.Fecha != null && p.HorarioId != null));

        return await query.OrderBy(p => p.Fecha == null).ThenBy(p => p.Fecha).ThenBy(p => p.Horario!.HoraInicio)
            .ThenBy(p => p.Id).Select(Proyeccion).ToListAsync(ct);
    }

    public Task<PartidoCompetencia?> PartidoAsync(long id, CancellationToken ct) =>
        db.Partidos.AsNoTracking().Where(p => p.Id == id).Select(Proyeccion).SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<CambioCompetencia>> HistorialAsync(long id, CancellationToken ct) =>
        await db.CambiosProgramacions.AsNoTracking().Where(c => c.PartidoId == id)
            .OrderByDescending(c => c.RegistradoEn).ThenByDescending(c => c.Id)
            .Select(c => new CambioCompetencia(c.FechaAnterior, c.FechaNueva,
                c.HorarioAnterior == null ? null : c.HorarioAnterior.HoraInicio,
                c.HorarioNuevo == null ? null : c.HorarioNuevo.HoraInicio, c.Motivo,
                c.RealizadoPorNavigation == null ? null : c.RealizadoPorNavigation.Nombres, c.RegistradoEn))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<PosicionCompetencia>> PosicionesAsync(short categoriaId, short etapa,
        CancellationToken ct) =>
        await db.VwTablaPosiciones.AsNoTracking().Where(p => p.CategoriaId == categoriaId && p.Etapa == etapa)
            .OrderBy(p => p.Fase).ThenBy(p => p.GrupoFase).ThenByDescending(p => p.Pts)
            .ThenByDescending(p => p.Dg).ThenByDescending(p => p.Gf).ThenBy(p => p.Equipo).ThenBy(p => p.EquipoId)
            .Select(p => new PosicionCompetencia(p.Equipo ?? "", p.Fase ?? Regular, p.GrupoFase,
                p.Pj ?? 0, p.Pg ?? 0, p.Pe ?? 0, p.Pp ?? 0, p.Gf ?? 0, p.Gc ?? 0, p.Dg ?? 0, p.Pts ?? 0))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<GoleadorCompetencia>> GoleadoresAsync(short categoriaId, CancellationToken ct)
    {
        var goles = await db.EventosPartidos.AsNoTracking()
            .Where(e => e.Valido
                && e.Tipo == VocaliaMovilReglas.EventoGol
                && e.JugadorEquipoId != null
                && e.Vocalia.Partido.CategoriaId == categoriaId
                && e.Vocalia.Partido.Estado == VocaliaMovilReglas.PartidoAprobado)
            .Select(e => new
            {
                Equipo = e.Equipo.Nombre,
                Jugador = e.JugadoresEquipo!.Jugador.Nombres
            })
            .ToListAsync(ct);

        return goles
            .GroupBy(g => (g.Equipo, g.Jugador))
            .Select(g => new GoleadorCompetencia(g.Key.Equipo, g.Key.Jugador, g.Count()))
            .OrderBy(g => g.Equipo, StringComparer.OrdinalIgnoreCase)
            .ThenByDescending(g => g.Goles)
            .ThenBy(g => g.Jugador, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<IReadOnlyList<SancionImprimible>> SancionesAsync(string? estado, CancellationToken ct) =>
        await db.SancionesJugadors.AsNoTracking().Where(s => estado == null || s.Estado == estado)
            .OrderByDescending(s => s.CreadoEn).ThenByDescending(s => s.Id)
            .Select(s => new SancionImprimible(s.Jugador.Nombres, s.Estado, s.Motivo, s.Articulo,
                s.PartidosImpuestos, s.PartidosSancionCumplidos.Count)).ToListAsync(ct);

    public async Task<VocaliaImprimible?> VocaliaAsync(long partidoId, CancellationToken ct)
    {
        var partido = await PartidoAsync(partidoId, ct);
        if (partido is null)
            return null;

        var v = await db.Set<Vocalias>().AsNoTracking().AsSplitQuery()
            .Include(x => x.Partido).ThenInclude(p => p.Categoria)
            .Include(x => x.Partido).ThenInclude(p => p.DesignacionesVocalium).ThenInclude(d => d!.Vocal)
            .Include(x => x.Partido).ThenInclude(p => p.DesignacionesVocalium).ThenInclude(d => d!.EquipoResponsable)
            .Include(x => x.Alineaciones).ThenInclude(a => a.JugadoresEquipo).ThenInclude(j => j.Jugador)
            .Include(x => x.EventosPartidos).ThenInclude(e => e.Equipo)
            .Include(x => x.EventosPartidos).ThenInclude(e => e.JugadoresEquipo).ThenInclude(j => j!.Jugador)
            .Include(x => x.EventosPartidos).ThenInclude(e => e.JugadoresEquipoNavigation).ThenInclude(j => j!.Jugador)
            .SingleOrDefaultAsync(x => x.PartidoId == partidoId, ct);
        if (v is null)
            return null;

        var designacion = v.Partido.DesignacionesVocalium;
        return new VocaliaImprimible(v.Id, partido, v.Partido.Categoria.Nombre,
            designacion?.Vocal?.Nombres, designacion?.EquipoResponsable.Nombre,
            v.ArbitroPrincipal, v.ArbitroLinea1, v.ArbitroLinea2, v.GolesLocalCancha, v.GolesVisitanteCancha,
            v.Estado, Alineacion(v, partido.LocalId), Alineacion(v, partido.VisitanteId),
            v.EventosPartidos.Where(e => e.Valido).OrderBy(e => e.Minuto).ThenBy(e => e.Id)
                .Select(e => new EventoImprimible(e.Minuto, e.Tipo, e.Equipo.Nombre, e.JugadoresEquipo?.Jugador.Nombres,
                    e.JugadoresEquipoNavigation?.Jugador.Nombres, e.Motivo, e.Observaciones)).ToList(),
            [("Informe del árbitro", v.InformeArbitro), ("Informe del vocal", v.InformeVocal),
             ("Observaciones del capitán local", v.ObservacionesCapitanLocal),
             ("Observaciones del capitán visitante", v.ObservacionesCapitanVisitante),
             ("Incidentes generales", v.IncidentesGenerales), ("Notas de pagos y deudas", v.PagosDeudasNotas)]);
    }

    private static List<AlineacionImprimible> Alineacion(Vocalias v, long equipoId) =>
        v.Alineaciones.Where(a => a.EquipoId == equipoId).OrderByDescending(a => a.Titular)
            .ThenBy(a => a.NumeroCamiseta).ThenBy(a => a.Id)
            .Select(a => new AlineacionImprimible(a.JugadoresEquipo.Jugador.Nombres,
                a.NumeroCamiseta, a.Titular, a.Capitan)).ToList();

    public Task<OperationResult> GenerarAsync(GenerarCalendario solicitud, long usuarioId, CancellationToken ct) =>
        GuardarAsync(() => GenerarInternoAsync(solicitud, usuarioId, ct), ct);

    public Task<OperationResult> EditarAsync(EditarPartido solicitud, long usuarioId, CancellationToken ct) =>
        GuardarAsync(() => EditarInternoAsync(solicitud, usuarioId, ct), ct);

    private async Task<OperationResult> GuardarAsync(Func<Task<OperationResult>> guardar, CancellationToken ct)
    {
        var estrategia = db.Database.CreateExecutionStrategy();
        return await estrategia.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            // Cada cancha tiene sus propios horarios: sénior por un lado, infantil y femenino por el otro.
            await db.Database.ExecuteSqlRawAsync(
                "LOCK TABLE ldbla.partidos, ldbla.descansos_equipo IN SHARE ROW EXCLUSIVE MODE", ct);
            var resultado = await guardar();
            if (resultado.Succeeded)
            {
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
            return resultado;
        });
    }

    private async Task<OperationResult> GenerarInternoAsync(GenerarCalendario solicitud, long usuarioId, CancellationToken ct)
    {
        var inicio = solicitud.PrimerSabado;
        if (inicio.DayOfWeek != DayOfWeek.Saturday || inicio > DateOnly.MaxValue.AddYears(-3))
            return OperationResult.Fail("Elige un sábado válido para iniciar la programación.");

        var categoria = await db.Categorias.AsNoTracking().Include(c => c.Temporada).Include(c => c.Etapas)
            .SingleOrDefaultAsync(c => c.Id == solicitud.CategoriaId, ct);
        var etapa = categoria?.Etapas.SingleOrDefault(e => e.Numero == solicitud.Etapa);
        var formato = etapa?.Formato;
        if (categoria is null || (formato is null && solicitud.Etapa != PrimeraEtapa))
            return OperationResult.Fail("La categoría o la etapa seleccionada no existe.");
        formato ??= TodosContraTodos;
        if (!DentroTemporada(inicio, categoria.Temporada))
            return OperationResult.Fail("El sábado inicial debe estar dentro de las fechas de la temporada.");

        var activos = await EquiposAsync(categoria.Id, ct);
        var equipos = solicitud.Equipos.Count == 0 && formato == TodosContraTodos
            ? activos.Select(e => e.Id).ToArray()
            : solicitud.Equipos.Distinct().ToArray();
        if (equipos.Length < 2 || equipos.Except(activos.Select(e => e.Id)).Any())
            return OperationResult.Fail("Selecciona al menos dos equipos activos de esta categoría.");

        var grupo = solicitud.Grupo?.Trim().ToUpperInvariant();
        if (formato == Cuadrangulares &&
            (equipos.Length != 4 || grupo is not { Length: > 0 and <= 10 } || grupo.Any(c => !char.IsAsciiLetterOrDigit(c))))
            return OperationResult.Fail("Selecciona cuatro equipos e indica un grupo de hasta diez letras o números.");

        var fase = formato switch
        {
            TodosContraTodos => Regular,
            Cuadrangulares => Cuadrangular,
            Eliminacion when solicitud.Fase is Semifinal or Final or TercerPuesto => solicitud.Fase,
            _ => null
        };
        if (fase is null || (formato == Eliminacion && equipos.Length != 2))
            return OperationResult.Fail("Para eliminación, elige la ronda y los dos equipos clasificados.");
        if (formato != Cuadrangulares)
            grupo = null;

        var existentes = await db.Partidos.AsNoTracking()
            .Where(p => p.CategoriaId == categoria.Id && p.Etapa == solicitud.Etapa
                && p.Estado != VocaliaMovilReglas.PartidoAnulado).ToListAsync(ct);
        var deLaFase = existentes.Where(p => p.Fase == fase).ToList();
        if (formato == Cuadrangulares && deLaFase.Any(p => p.GrupoFase != grupo &&
                (equipos.Contains(p.EquipoLocalId) || equipos.Contains(p.EquipoVisitanteId))))
            return OperationResult.Fail("Uno de los equipos ya pertenece a otro grupo de esta etapa.");
        if (formato == Cuadrangulares && deLaFase.Any(p => p.GrupoFase == grupo &&
                (!equipos.Contains(p.EquipoLocalId) || !equipos.Contains(p.EquipoVisitanteId))))
            return OperationResult.Fail("Ese grupo ya tiene una composición distinta.");
        if (formato == Eliminacion && (deLaFase.Count >= (fase == Semifinal ? 2 : 1)
                || deLaFase.Any(p => equipos.Contains(p.EquipoLocalId) || equipos.Contains(p.EquipoVisitanteId))))
            return OperationResult.Fail("La ronda ya tiene sus partidos o uno de los equipos ya está emparejado.");

        var paresExistentes = deLaFase.Where(p => p.GrupoFase == grupo)
            .Select(p => Par(p.EquipoLocalId, p.EquipoVisitanteId)).ToHashSet();
        var jornadas = Jornadas(equipos)
            .Select(j => j.Where(p => !paresExistentes.Contains(Par(p.Local, p.Visitante))).ToList())
            .Where(j => j.Count > 0).ToList();
        if (jornadas.Count == 0)
            return OperationResult.Ok("Los enfrentamientos de esta etapa ya están registrados.");

        var turnos = await TurnosAsync(ct);
        if (turnos.Count == 0)
            return OperationResult.Fail("Activa al menos un turno entre las 08:00 y las 18:00.");

        var canchaCodigo = CanchaDe(categoria.Codigo);
        var canchaId = await db.Canchas.AsNoTracking()
            .Where(c => c.Codigo == canchaCodigo)
            .Select(c => (short?)c.Id)
            .SingleOrDefaultAsync(ct);
        if (canchaId is null)
            return OperationResult.Fail("Faltan las canchas de la liga. Aplica el script de canchas antes de programar.");
        var turnoCategoria = TurnoDeCancha(categoria.Codigo);

        var limite = inicio.AddDays(104 * 7);
        if (categoria.Temporada.FechaFin is { } fin && fin < limite)
            limite = fin;
        var reservas = await ReservasAsync(inicio, limite, null, ct);
        var descansos = await db.DescansosEquipos.AsNoTracking()
            .Where(d => equipos.Contains(d.EquipoId) && d.FechaSabado >= inicio && d.FechaSabado <= limite)
            .Select(d => new { d.EquipoId, d.FechaSabado }).ToListAsync(ct);
        var descansosRegistrados = descansos.Select(d => (d.EquipoId, d.FechaSabado)).ToHashSet();

        var fecha = inicio;
        var programados = new List<Partido>();
        var nuevosDescansos = new List<DescansosEquipo>();
        foreach (var jornada in jornadas)
        {
            foreach (var (local, visitante) in jornada)
            {
                var asignado = false;
                for (var cursor = fecha; cursor <= limite; cursor = cursor.AddDays(7))
                {
                    var semana = (cursor.DayNumber - inicio.DayNumber) / 7;
                    if (semana % 3 == 2)
                    {
                        if (reservas.Any(p => p.JugadoOPendiente && p.Fecha >= cursor && p.Fecha <= cursor.AddDays(1)
                                && (equipos.Contains(p.Local) || equipos.Contains(p.Visitante))))
                            return OperationResult.Fail($"Ya hay partidos de estos equipos en el descanso del {cursor:dd/MM/yyyy}. Elige otro inicio.");

                        foreach (var id in equipos)
                            if (descansosRegistrados.Add((id, cursor)))
                                nuevosDescansos.Add(new DescansosEquipo
                                {
                                    EquipoId = id, FechaSabado = cursor, Motivo = DescansoRotacion,
                                    CreadoPor = usuarioId, ActualizadoPor = usuarioId
                                });
                        continue;
                    }

                    if (descansosRegistrados.Contains((local, cursor)) || descansosRegistrados.Contains((visitante, cursor))
                        || reservas.Any(p => p.JugadoOPendiente && p.Fecha >= cursor && p.Fecha <= cursor.AddDays(1)
                            && (p.Local == local || p.Local == visitante || p.Visitante == local || p.Visitante == visitante)))
                        continue;

                    var espacios = EspaciosDeCategoria(cursor, limite, turnos, reservas, 1, canchaId.Value, turnoCategoria);
                    if (espacios.Count == 0)
                        continue;

                    var (dia, turno) = espacios[0];
                    programados.Add(new Partido
                    {
                        TemporadaId = categoria.TemporadaId, CategoriaId = categoria.Id, Serie = categoria.Serie,
                        Etapa = solicitud.Etapa, Fase = fase, GrupoFase = grupo, EquipoLocalId = local,
                        EquipoVisitanteId = visitante, Fecha = dia, HorarioId = turno.Id, CanchaId = canchaId.Value,
                        Estado = VocaliaMovilReglas.PartidoProgramado, CreadoPor = usuarioId, ActualizadoPor = usuarioId
                    });
                    reservas.Add(new Reserva(dia, canchaId.Value, turno.Id, turno.Inicio, turno.Fin, local, visitante, true));
                    asignado = true;
                    fecha = cursor;
                    break;
                }

                if (!asignado)
                    return OperationResult.Fail("No hay fines de semana disponibles para completar todas las jornadas.");
            }
        }

        db.Partidos.AddRange(programados);
        db.DescansosEquipos.AddRange(nuevosDescansos);
        return OperationResult.Ok($"Se programaron {programados.Count} partidos y se registraron {nuevosDescansos.Count} descansos.");
    }

    private async Task<OperationResult> EditarInternoAsync(EditarPartido solicitud, long usuarioId, CancellationToken ct)
    {
        var partido = await db.Partidos.Include(p => p.Temporada).Include(p => p.Vocalias)
            .Include(p => p.DesignacionesVocalium).Include(p => p.Equipo).Include(p => p.EquipoNavigation)
            .SingleOrDefaultAsync(p => p.Id == solicitud.Id, ct);
        if (partido is null)
            return OperationResult.Fail("El partido ya no existe.");
        if (!PuedeEditar(partido.Estado))
            return OperationResult.Fail("Solo se pueden modificar partidos en borrador, programados o diferidos.");

        var fecha = solicitud.Fecha;
        if (!EsFinDeSemana(fecha) || fecha > DateOnly.MaxValue.AddDays(-2) || !DentroTemporada(fecha, partido.Temporada))
            return OperationResult.Fail("Escoge un sábado o domingo dentro de la temporada.");

        var horario = await TurnosValidos.SingleOrDefaultAsync(h => h.Id == solicitud.HorarioId, ct);
        if (horario is null)
            return OperationResult.Fail("Selecciona un horario activo entre las 08:00 y las 18:00.");

        var local = solicitud.LocalId;
        var visitante = solicitud.VisitanteId;
        var cambiaEquipos = partido.EquipoLocalId != local || partido.EquipoVisitanteId != visitante;
        var motivo = solicitud.Motivo?.Trim();
        if (string.IsNullOrWhiteSpace(motivo) || motivo.Length > 200)
            return OperationResult.Fail("Indica un motivo de hasta 200 caracteres.");
        if (local == visitante)
            return OperationResult.Fail("Local y visitante deben ser equipos distintos.");

        if (cambiaEquipos)
        {
            if (partido.Vocalias is not null || partido.DesignacionesVocalium is not null
                || await db.CargosPartidos.AnyAsync(c => c.PartidoId == partido.Id, ct)
                || await db.PartidosSancionCumplidos.AnyAsync(s => s.PartidoId == partido.Id, ct))
                return OperationResult.Fail("Solo se pueden cambiar los rivales antes de registrar una vocalía, designación, cargo o cumplimiento de sanción.");

            var activos = await EquiposAsync(partido.CategoriaId, ct);
            var localNuevo = activos.SingleOrDefault(e => e.Id == local);
            var visitanteNuevo = activos.SingleOrDefault(e => e.Id == visitante);
            if (localNuevo is null || visitanteNuevo is null)
                return OperationResult.Fail("Selecciona dos equipos activos de esta categoría.");

            var otros = await db.Partidos.AsNoTracking().Where(p => p.Id != partido.Id
                && p.CategoriaId == partido.CategoriaId && p.Etapa == partido.Etapa && p.Fase == partido.Fase
                && p.Estado != VocaliaMovilReglas.PartidoAnulado)
                .Select(p => new { p.GrupoFase, p.EquipoLocalId, p.EquipoVisitanteId }).ToListAsync(ct);
            if (otros.Any(p => p.GrupoFase == partido.GrupoFase
                    && Par(p.EquipoLocalId, p.EquipoVisitanteId) == Par(local, visitante)))
                return OperationResult.Fail("Ese enfrentamiento ya está registrado en la etapa.");
            if (partido.Fase == Cuadrangular && otros.Any(p => p.GrupoFase != partido.GrupoFase &&
                    (p.EquipoLocalId == local || p.EquipoLocalId == visitante ||
                     p.EquipoVisitanteId == local || p.EquipoVisitanteId == visitante)))
                return OperationResult.Fail("Un rival pertenece a otro cuadrangular de esta etapa.");
            if (partido.Fase == Cuadrangular && Par(partido.EquipoLocalId, partido.EquipoVisitanteId) != Par(local, visitante))
                return OperationResult.Fail("Un cuadrangular generado conserva sus cuatro integrantes. Puedes invertir localía o reprogramar.");
            if (partido.Fase == Semifinal && otros.Any(p => p.EquipoLocalId == local || p.EquipoLocalId == visitante
                    || p.EquipoVisitanteId == local || p.EquipoVisitanteId == visitante))
                return OperationResult.Fail("Un rival ya participa en otra semifinal.");

            motivo += $" · {MotivoReemplazo}: {partido.Equipo.Nombre} / {partido.EquipoNavigation.Nombre} → {localNuevo.Nombre} / {visitanteNuevo.Nombre}";
        }

        if (!cambiaEquipos && partido.Fecha == fecha && partido.HorarioId == horario.Id
            && partido.Estado == VocaliaMovilReglas.PartidoProgramado)
            return OperationResult.Ok("El partido ya está programado en ese turno.");

        var sabado = Sabado(fecha);
        if (await db.DescansosEquipos.AnyAsync(d => d.FechaSabado == sabado &&
                (d.EquipoId == local || d.EquipoId == visitante), ct))
            return OperationResult.Fail("Uno de los equipos tiene descanso ese fin de semana.");

        var turnoElegido = new TurnoCompetencia(horario.Id, horario.HoraInicio, horario.HoraFin);
        var turnos = await TurnosAsync(ct);
        if (!HorarioDeLaCategoria(fecha, turnoElegido, turnos, TurnoDeCancha(
                await db.Categorias.AsNoTracking().Where(c => c.Id == partido.CategoriaId).Select(c => c.Codigo).SingleAsync(ct))))
            return OperationResult.Fail("Ese horario le corresponde a la otra categoría de la misma cancha.");

        var reservas = await ReservasAsync(sabado, sabado.AddDays(1), partido.Id, ct);
        if (Ocupado(reservas, partido.CanchaId, fecha, turnoElegido))
            return OperationResult.Fail("La cancha ya está ocupada en ese horario.");
        if (reservas.Any(p => p.JugadoOPendiente &&
                (p.Local == local || p.Local == visitante || p.Visitante == local || p.Visitante == visitante)))
            return OperationResult.Fail("Uno de los equipos ya tiene un partido ese fin de semana.");

        db.CambiosProgramacions.Add(new CambiosProgramacion
        {
            PartidoId = partido.Id, FechaAnterior = partido.Fecha, FechaNueva = fecha,
            HorarioAnteriorId = partido.HorarioId, HorarioNuevoId = horario.Id, Motivo = motivo,
            RealizadoPor = usuarioId, CreadoPor = usuarioId, ActualizadoPor = usuarioId
        });
        partido.EquipoLocalId = local;
        partido.EquipoVisitanteId = visitante;
        partido.Fecha = fecha;
        partido.HorarioId = horario.Id;
        partido.Estado = VocaliaMovilReglas.PartidoProgramado;
        partido.ActualizadoPor = usuarioId;
        partido.ActualizadoEn = DateTime.UtcNow;
        return OperationResult.Ok("Partido actualizado. El cambio quedó registrado en el historial.");
    }

    private sealed record Reserva(DateOnly Fecha, short CanchaId, short? HorarioId, TimeOnly? Inicio, TimeOnly? Fin,
        long Local, long Visitante, bool JugadoOPendiente);

    private Task<List<Reserva>> ReservasAsync(DateOnly desde, DateOnly hasta, long? excluir, CancellationToken ct) =>
        db.Partidos.AsNoTracking().Where(p => p.Fecha >= desde && p.Fecha <= hasta && (excluir == null || p.Id != excluir))
            .Select(p => new Reserva(p.Fecha!.Value, p.CanchaId, p.HorarioId,
                p.Horario == null ? null : p.Horario.HoraInicio, p.Horario == null ? null : p.Horario.HoraFin,
                p.EquipoLocalId, p.EquipoVisitanteId, p.Estado != VocaliaMovilReglas.PartidoAnulado)).ToListAsync(ct);

    private static bool Ocupado(IEnumerable<Reserva> reservas, short canchaId, DateOnly fecha, TurnoCompetencia turno) =>
        reservas.Any(r => r.CanchaId == canchaId && r.Fecha == fecha &&
            (r.HorarioId == turno.Id || (r.Inicio < turno.Fin && turno.Inicio < r.Fin)));

    private static bool HorarioDeLaCategoria(DateOnly fecha, TurnoCompetencia turno,
        IReadOnlyList<TurnoCompetencia> turnos, int turnoCategoria)
    {
        var ordenados = turnos.OrderBy(t => t.Inicio).ThenBy(t => t.Fin).ToList();
        var indiceDia = ordenados.FindIndex(t => t.Id == turno.Id);
        if (indiceDia < 0)
            return false;

        var indice = (fecha.DayOfWeek == DayOfWeek.Sunday ? ordenados.Count : 0) + indiceDia;
        return indice % 2 == turnoCategoria;
    }

    private static List<(DateOnly Fecha, TurnoCompetencia Turno)> EspaciosDeCategoria(DateOnly sabado, DateOnly limite,
        IReadOnlyList<TurnoCompetencia> turnos, IReadOnlyList<Reserva> reservas, int cantidad,
        short canchaId, int turnoCategoria)
    {
        var ordenados = turnos.OrderBy(t => t.Inicio).ThenBy(t => t.Fin).ToList();
        var espacios = new List<(DateOnly, TurnoCompetencia)>();
        var indice = 0;
        for (var fecha = sabado; fecha <= sabado.AddDays(1) && fecha <= limite; fecha = fecha.AddDays(1))
        {
            foreach (var turno in ordenados)
            {
                var deLaCategoria = indice % 2 == turnoCategoria;
                indice++;
                if (!deLaCategoria || Ocupado(reservas, canchaId, fecha, turno))
                    continue;
                espacios.Add((fecha, turno));
                if (espacios.Count == cantidad)
                    return espacios;
            }
        }

        return espacios;
    }

    private static bool DentroTemporada(DateOnly fecha, Temporada temporada) =>
        !(fecha < temporada.FechaInicio || fecha > temporada.FechaFin);
}
