using System.Data;
using System.Globalization;
using LigaArmenia.Domain.Constants;
using Microsoft.Extensions.Configuration;
using LigaArmenia.Application.DTOs.Cargos;
using LigaArmenia.Application.DTOs.Common;
using LigaArmenia.Application.Interfaces.Repositories;
using LigaArmenia.Domain.Entities;
using LigaArmenia.Domain.Rules;
using LigaArmenia.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace LigaArmenia.Infrastructure.Repositories;

public sealed class CargoRepository(LigaArmeniaDbContext db, IConfiguration configuration) : ICargoRepository
{
    private IReadOnlyList<CargoTarifaDto> Tarifas()
    {
        var tarifas = new List<CargoTarifaDto>();
        foreach (var item in configuration.GetSection("Finanzas:Tarifas").GetChildren())
        {
            var codigo = item.Key.ToUpperInvariant();
            var tipo = item["Tipo"]?.Trim().ToUpperInvariant() ?? "";
            var descripcion = item["Descripcion"]?.Trim() ?? "";
            if (codigo.Length is 0 or > 40 || !codigo.All(c => char.IsAsciiLetterOrDigit(c) || c == '-') ||
                !CargoReglas.TipoTarifaValido(tipo) || descripcion.Length is 0 or > CargoReglas.MaximoConcepto ||
                descripcion.Any(char.IsControl) || ((tipo == CargoReglas.Amarilla) != (codigo == "ART50J")) ||
                !decimal.TryParse(item["Monto"], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var monto) ||
                !CargoReglas.MontoValido(monto)) continue;
            tarifas.Add(new CargoTarifaDto(codigo, tipo, descripcion, monto));
        }
        return tarifas.OrderBy(t => t.Codigo).ToList();
    }

    private bool IntentarReparto(decimal total, out decimal local, out decimal visitante)
    {
        local = visitante = 0m;
        if (!CargoReglas.MontoValido(total) || total < CargoReglas.MinimoArbitraje ||
            !decimal.TryParse(configuration["Finanzas:RepartoArbitraje:PorcentajeLocal"],
                NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var porcentaje) ||
            porcentaje <= 0m || porcentaje >= 100m || decimal.Round(porcentaje, 2) != porcentaje) return false;
        local = decimal.Round(total * porcentaje / 100m, 2, MidpointRounding.AwayFromZero);
        visitante = total - local;
        return CargoReglas.MontoValido(local) && CargoReglas.MontoValido(visitante);
    }

    public async Task<IReadOnlyList<CargoDto>> ListAsync(long? partidoId, string? estado, int pagina, CancellationToken ct)
    {
        var q = db.CargosPartidos.AsNoTracking();
        if (partidoId.HasValue) q = q.Where(c => c.PartidoId == partidoId.Value);
        if (!string.IsNullOrEmpty(estado)) q = q.Where(c => c.Estado == estado);
        return await q.OrderByDescending(c => c.Id).Skip((pagina - 1) * 50).Take(50)
            .Select(c => new CargoDto(c.Id, c.PartidoId, c.Equipo.Nombre, c.Tipo, c.Concepto,
                c.Monto, c.PagosCargos.Sum(p => (decimal?)p.Monto) ?? 0m, c.Estado, c.ReunionId)).ToListAsync(ct);
    }

    private IQueryable<PartidoCargoDto> PartidosQuery() => db.Partidos.AsNoTracking()
        .OrderByDescending(p => p.Fecha).ThenByDescending(p => p.Id)
        .Select(p => new PartidoCargoDto(p.Id, p.Fecha, p.Equipo.Nombre, p.EquipoNavigation.Nombre, p.CostoArbitrajeTotal));

    public async Task<IReadOnlyList<PartidoCargoDto>> PartidosAsync(CancellationToken ct) => await PartidosQuery().ToListAsync(ct);

    public async Task<OpcionesCargoDto?> OpcionesAsync(long partidoId, CancellationToken ct)
    {
        var partido = await PartidosQuery().SingleOrDefaultAsync(p => p.Id == partidoId, ct);
        if (partido is null) return null;
        var equipos = await db.Equipos.AsNoTracking().Where(e => db.Partidos.Any(p => p.Id == partidoId &&
            (p.EquipoLocalId == e.Id || p.EquipoVisitanteId == e.Id)) ||
            db.DesignacionesVocalia.Any(v => v.PartidoId == partidoId && v.EquipoResponsableId == e.Id))
            .OrderBy(e => e.Nombre).Select(e => new EquipoCargoDto(e.Id, e.Nombre)).ToListAsync(ct);
        var eventos = await db.EventosPartidos.AsNoTracking().Where(e => e.Vocalia.PartidoId == partidoId && e.Valido)
            .OrderBy(e => e.Minuto).ThenBy(e => e.Id).Select(e => new EventoCargoDto(e.Id, e.EquipoId, e.Tipo, e.Minuto)).ToListAsync(ct);
        return new OpcionesCargoDto(partido, equipos, eventos, Tarifas());
    }

    public async Task<IReadOnlyList<ActaCargoDto>> ActasAsync(CancellationToken ct) => await db.Reuniones.AsNoTracking()
        .Where(r => (r.Tipo == CargoReglas.Tecnica || r.Tipo == CargoReglas.Disciplina) && r.NumeroActa != null && r.NumeroActa.Trim() != "")
        .OrderByDescending(r => r.Fecha).ThenByDescending(r => r.Id)
        .Select(r => new ActaCargoDto(r.Id, r.Tipo, r.NumeroActa)).ToListAsync(ct);

    private CargosPartido Nuevo(long partido, long equipo, string tipo, string concepto, decimal monto, long? evento, long actor)
    {
        var now = DateTime.UtcNow;
        return new CargosPartido { PartidoId = partido, EquipoId = equipo, Tipo = tipo, Concepto = concepto,
            Monto = monto, Estado = CargoReglas.Propuesto, EventoId = evento, CreadoEn = now, ActualizadoEn = now,
            CreadoPor = actor, ActualizadoPor = actor };
    }

    public Task<OperationResult> ConfigurarArbitrajeAsync(long partidoId, decimal costo, long actor, CancellationToken ct) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            if (!IntentarReparto(costo, out _, out _))
                return OperationResult.Fail("Configure el porcentaje de reparto autorizado y un costo que permita ambos cargos positivos.");
            var partido = await db.Partidos.AsNoTracking().SingleOrDefaultAsync(p => p.Id == partidoId, ct);
            if (partido is null) return OperationResult.Fail("Partido no encontrado.");
            if (await db.CargosPartidos.AnyAsync(c => c.PartidoId == partidoId && c.Tipo == CargoReglas.Arbitraje && c.Estado != CargoReglas.Anulado, ct))
                return OperationResult.Fail("No se puede modificar el costo mientras existan cargos de arbitraje vigentes.");
            var now = DateTime.UtcNow;
            var cambios = await db.Partidos.Where(p => p.Id == partidoId && p.CostoArbitrajeTotal == partido.CostoArbitrajeTotal)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.CostoArbitrajeTotal, costo)
                    .SetProperty(p => p.ActualizadoEn, now).SetProperty(p => p.ActualizadoPor, (long?)actor), ct);
            if (cambios != 1) return OperationResult.Fail("El costo del partido cambió. Vuelva a cargarlo.");
            await tx.CommitAsync(ct);
            return OperationResult.Ok("Costo de arbitraje actualizado.");
        });

    public Task<OperationResult> ProponerAsync(NuevoCargoDto dto, long actor, CancellationToken ct) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var partido = await db.Partidos.AsNoTracking().SingleOrDefaultAsync(p => p.Id == dto.PartidoId, ct);
            if (partido is null) return OperationResult.Fail("Partido no encontrado.");
            var existentes = db.CargosPartidos.Where(c => c.PartidoId == dto.PartidoId && c.Estado != CargoReglas.Anulado);
            if (dto.Tipo == CargoReglas.Arbitraje)
            {
                if (!IntentarReparto(partido.CostoArbitrajeTotal, out var local, out var visitante))
                    return OperationResult.Fail("Falta un reparto autorizado o el costo no permite ambos cargos positivos.");
                if (partido.EquipoLocalId == partido.EquipoVisitanteId ||
                    await existentes.AnyAsync(c => c.Tipo == CargoReglas.Arbitraje, ct))
                    return OperationResult.Fail("El encuentro no es válido o ya tiene cargos de arbitraje.");
                db.CargosPartidos.AddRange(Nuevo(partido.Id, partido.EquipoLocalId, dto.Tipo, dto.Concepto!, local, null, actor),
                    Nuevo(partido.Id, partido.EquipoVisitanteId, dto.Tipo, dto.Concepto!, visitante, null, actor));
            }
            else
            {
                var tarifa = Tarifas().SingleOrDefault(t => t.Codigo == dto.Concepto && t.Tipo == dto.Tipo);
                if (tarifa is null || (dto.Monto.HasValue && dto.Monto.Value != tarifa.Monto))
                    return OperationResult.Fail("Seleccione una tarifa configurada y vigente para ese tipo de cargo.");
                if (dto.Tipo == CargoReglas.Amarilla && (dto.EventoId is null or <= 0))
                    return OperationResult.Fail("La tarjeta amarilla requiere un evento válido.");
                if (dto.EquipoId is not long equipo ||
                    (equipo != partido.EquipoLocalId && equipo != partido.EquipoVisitanteId &&
                        !await db.DesignacionesVocalia.AnyAsync(v => v.PartidoId == partido.Id && v.EquipoResponsableId == equipo, ct)))
                    return OperationResult.Fail("El equipo no pertenece al encuentro ni a su vocalía.");
                if (dto.EventoId is long evento && !await db.EventosPartidos.AnyAsync(e => e.Id == evento && e.Valido &&
                    e.EquipoId == equipo && e.Vocalia.PartidoId == partido.Id && (dto.Tipo != CargoReglas.Amarilla || e.Tipo == CargoReglas.Amarilla), ct))
                    return OperationResult.Fail("El evento no corresponde al cargo o al equipo.");
                if (await existentes.AnyAsync(c => c.EquipoId == equipo && c.Tipo == dto.Tipo &&
                    (dto.EventoId.HasValue ? c.EventoId == dto.EventoId && (dto.Tipo == CargoReglas.Amarilla || c.Concepto.ToUpper() == tarifa.Codigo)
                        : c.EventoId == null && c.Concepto.ToUpper() == tarifa.Codigo), ct))
                    return OperationResult.Fail("Ya existe un cargo equivalente.");
                db.CargosPartidos.Add(Nuevo(partido.Id, equipo, dto.Tipo, tarifa.Codigo, tarifa.Monto, dto.EventoId, actor));
            }
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return OperationResult.Ok("Cargo propuesto correctamente.");
        });

    public async Task<DetalleCargoDto?> DetalleAsync(long id, CancellationToken ct)
    {
        var cargo = await db.CargosPartidos.AsNoTracking().Where(c => c.Id == id)
            .Select(c => new CargoDto(c.Id, c.PartidoId, c.Equipo.Nombre, c.Tipo, c.Concepto,
                c.Monto, 0m, c.Estado, c.ReunionId)).SingleOrDefaultAsync(ct);
        if (cargo is null) return null;
        var pagos = await db.PagosCargos.AsNoTracking().Where(p => p.CargoId == id)
            .OrderByDescending(p => p.PagadoEn).ThenByDescending(p => p.Id)
            .Select(p => new PagoCargoDto(p.Id, p.Monto, p.PagadoEn, p.Referencia, p.CreadoPor)).ToListAsync(ct);
        return new DetalleCargoDto(cargo with { Pagado = pagos.Sum(p => p.Monto) }, pagos);
    }

    public Task<OperationResult> PagarAsync(NuevoPagoDto dto, long actor, CancellationToken ct) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            if (!CargoReglas.MontoValido(dto.Monto) || !CargoReglas.ReferenciaValida(dto.Referencia))
                return OperationResult.Fail("Monto o referencia inválidos.");
            var filas = await db.CargosPartidos.FromSqlInterpolated(
                $"SELECT * FROM ldbla.cargos_partido WHERE id = {dto.CargoId} FOR UPDATE")
                .AsNoTracking().ToListAsync(ct);
            var cargo = filas.SingleOrDefault();
            if (cargo is null || cargo.Estado != CargoReglas.Confirmado)
                return OperationResult.Fail("Solo se reciben pagos de cargos confirmados.");
            var pagos = db.PagosCargos.Where(p => p.CargoId == cargo.Id);
            var anteriores = await db.PagosCargos.AsNoTracking()
                .Where(p => p.Referencia != null && p.Referencia.Trim().ToUpper() == dto.Referencia)
                .Select(p => new { p.CargoId, p.Monto }).ToListAsync(ct);
            if (anteriores.Count > 0)
                return anteriores.Count == 1 && anteriores[0].CargoId == cargo.Id && anteriores[0].Monto == dto.Monto
                    ? OperationResult.Ok("Esta referencia ya fue registrada. No se generó un pago adicional.")
                    : OperationResult.Fail("La referencia ya está registrada. Si un comprobante cubre varios cargos, solicite revisión administrativa.");
            var pagado = await pagos.SumAsync(p => (decimal?)p.Monto, ct) ?? 0m;
            if (pagado < 0 || !CargoReglas.MontoValido(cargo.Monto) || dto.Monto > cargo.Monto - pagado)
                return OperationResult.Fail("El monto supera el saldo pendiente o el cargo ya está pagado.");
            var now = DateTime.UtcNow;
            db.PagosCargos.Add(new PagosCargo
            {
                CargoId = cargo.Id, Monto = dto.Monto, Referencia = dto.Referencia, PagadoEn = now,
                CreadoEn = now, ActualizadoEn = now, CreadoPor = actor, ActualizadoPor = actor
            });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return OperationResult.Ok("Pago registrado correctamente.");
        });

    public Task<OperationResult> ResolverAsync(long id, bool confirmar, long? reunionId, string? fundamento, long actor, CancellationToken ct) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var cargo = await db.CargosPartidos.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct);
            if (cargo is null || cargo.Estado != CargoReglas.Propuesto) return OperationResult.Fail("Solo se resuelven cargos propuestos.");
            var tipoActa = cargo.Tipo == CargoReglas.Arbitraje ? CargoReglas.Tecnica : CargoReglas.Disciplina;
            var acta = await db.Reuniones.AsNoTracking().SingleOrDefaultAsync(r => r.Id == reunionId && r.Tipo == tipoActa &&
                r.NumeroActa != null && r.NumeroActa.Trim() != "", ct);
            if (acta is null) return OperationResult.Fail("Seleccione un acta de " + tipoActa + ".");
            if (acta.Fecha > FechaLiga.DesdeUtc(DateTime.UtcNow))
                return OperationResult.Fail("No se puede utilizar un acta con fecha futura.");
            var fechaPartido = await db.Partidos.AsNoTracking().Where(p => p.Id == cargo.PartidoId)
                .Select(p => p.Fecha).SingleOrDefaultAsync(ct);
            if (fechaPartido is null)
                return OperationResult.Fail("El partido no tiene fecha programada. No se puede verificar el acta.");
            if (acta.Fecha < fechaPartido)
                return OperationResult.Fail("La fecha del acta no puede ser anterior a la fecha del partido.");
            if (!confirmar)
            {
                var motivo = fundamento?.Trim() ?? "";
                var linea = $"Cargo #{id.ToString(CultureInfo.InvariantCulture)}: {motivo}";
                if (!CargoReglas.FundamentoValido(motivo) ||
                    !(acta.Observaciones ?? "").Split('\n').Any(l => string.Equals(l.Trim(), linea, StringComparison.Ordinal)))
                    return OperationResult.Fail("El fundamento debe constar en las observaciones del acta, con el número del cargo y el mismo texto.");
            }
            var q = db.CargosPartidos.Where(c => c.Id == id);
            var esperados = 1;
            if (cargo.Tipo == CargoReglas.Arbitraje)
            {
                q = db.CargosPartidos.Where(c => c.PartidoId == cargo.PartidoId && c.Tipo == CargoReglas.Arbitraje && c.Estado != CargoReglas.Anulado);
                esperados = 2;
            }
            if (confirmar && cargo.Tipo == CargoReglas.Arbitraje)
            {
                var partido = await db.Partidos.AsNoTracking().SingleOrDefaultAsync(p => p.Id == cargo.PartidoId, ct);
                var grupo = await q.AsNoTracking().ToListAsync(ct);
                if (partido is null || partido.EquipoLocalId == partido.EquipoVisitanteId || grupo.Count != 2 ||
                    !grupo.Any(c => c.EquipoId == partido.EquipoLocalId) || !grupo.Any(c => c.EquipoId == partido.EquipoVisitanteId) ||
                    grupo.Any(c => !CargoReglas.MontoValido(c.Monto)) || grupo.Sum(c => c.Monto) != partido.CostoArbitrajeTotal)
                    return OperationResult.Fail("Los cargos no coinciden con los equipos y el costo del partido.");
                if (!IntentarReparto(partido.CostoArbitrajeTotal, out var montoLocal, out var montoVisitante))
                    return OperationResult.Fail("No hay un reparto de arbitraje válido configurado para confirmar los cargos.");
                if (!grupo.Any(c => c.EquipoId == partido.EquipoLocalId && c.Monto == montoLocal) ||
                    !grupo.Any(c => c.EquipoId == partido.EquipoVisitanteId && c.Monto == montoVisitante))
                    return OperationResult.Fail("Los importes propuestos no coinciden con el reparto vigente. Revise y vuelva a generar los cargos si corresponde.");
            }
            else if (confirmar)
            {
                if (!await db.Partidos.AnyAsync(p => p.Id == cargo.PartidoId &&
                        (p.EquipoLocalId == cargo.EquipoId || p.EquipoVisitanteId == cargo.EquipoId), ct) &&
                    !await db.DesignacionesVocalia.AnyAsync(v => v.PartidoId == cargo.PartidoId &&
                        v.EquipoResponsableId == cargo.EquipoId, ct))
                    return OperationResult.Fail("El equipo ya no pertenece al encuentro ni a su vocalía. Revise la propuesta antes de confirmarla.");
                if (!Tarifas().Any(t => t.Codigo == cargo.Concepto && t.Tipo == cargo.Tipo && t.Monto == cargo.Monto))
                    return OperationResult.Fail("La propuesta no coincide con el tarifario vigente. Revise el acta y genere una nueva propuesta si corresponde.");
                if (cargo.Tipo == CargoReglas.Amarilla && !cargo.EventoId.HasValue)
                    return OperationResult.Fail("La tarjeta amarilla requiere un evento válido.");
                if (cargo.EventoId is long evento && !await db.EventosPartidos.AnyAsync(e => e.Id == evento && e.Valido &&
                    e.EquipoId == cargo.EquipoId && e.Vocalia.PartidoId == cargo.PartidoId &&
                    (cargo.Tipo != CargoReglas.Amarilla || e.Tipo == CargoReglas.Amarilla), ct))
                    return OperationResult.Fail("El evento ya no respalda la propuesta.");
            }
            if (await q.CountAsync(ct) != esperados || await q.AnyAsync(c => c.Estado != CargoReglas.Propuesto || c.PagosCargos.Any(), ct))
                return OperationResult.Fail("El grupo de cargos cambió o tiene pagos registrados.");
            var estado = confirmar ? CargoReglas.Confirmado : CargoReglas.Anulado;
            var now = DateTime.UtcNow;
            var cambios = await q.Where(c => c.Estado == CargoReglas.Propuesto).ExecuteUpdateAsync(s => s
                .SetProperty(c => c.Estado, estado).SetProperty(c => c.ReunionId, reunionId)
                .SetProperty(c => c.ActualizadoEn, now).SetProperty(c => c.ActualizadoPor, actor), ct);
            if (cambios != esperados) return OperationResult.Fail("El cargo cambió de estado.");
            await tx.CommitAsync(ct);
            return OperationResult.Ok(confirmar ? "Cargo confirmado." : "Cargo anulado.");
        });
}
