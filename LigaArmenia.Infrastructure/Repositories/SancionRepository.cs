using System.Data;
using LigaArmenia.Application.DTOs.Common;
using LigaArmenia.Application.DTOs.Sanciones;
using LigaArmenia.Application.Interfaces.Repositories;
using LigaArmenia.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using LigaArmenia.Domain.Entities;
using LigaArmenia.Domain.Constants;

namespace LigaArmenia.Infrastructure.Repositories;

public sealed class SancionRepository(LigaArmeniaDbContext dbContext) : ISancionRepository
{
    public async Task<SancionPageDto> SearchPagedAsync(string? busqueda, string? estado,
        int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = dbContext.SancionesJugadors.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var term = busqueda.ToLowerInvariant();
            query = query.Where(s => s.Jugador.Nombres.ToLower().Contains(term));
        }

        if (estado is not null)
            query = query.Where(s => s.Estado == estado);

        var total = await query.CountAsync(cancellationToken);
        var totalPages = Math.Max(1, (int)Math.Ceiling((double)total / pageSize));
        var safePage = Math.Clamp(page, 1, totalPages);

        var items = await query.OrderByDescending(s => s.CreadoEn)
            .ThenByDescending(s => s.Id)
            .Skip((safePage - 1) * pageSize)
            .Take(pageSize)
            .Select(s => new SancionItemDto(s.Id, s.Jugador.Nombres, s.Motivo, s.Articulo,
                s.Estado, s.PartidosImpuestos, s.PartidosSancionCumplidos.Count))
            .ToListAsync(cancellationToken);

        return new SancionPageDto(items, busqueda, estado, safePage, pageSize, total, totalPages);
    }
    public async Task<IReadOnlyList<JugadorSancionDto>> SearchPlayersAsync(string? busqueda,
        long? seleccionado, CancellationToken cancellationToken = default)
    {
        var query = dbContext.Jugadores.AsNoTracking().Where(j => j.Activo);
        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var term = busqueda.ToLowerInvariant();
            query = query.Where(j => j.Nombres.ToLower().Contains(term) || j.Id == seleccionado);
        }

        return await query.OrderByDescending(j => j.Id == seleccionado)
            .ThenBy(j => j.Nombres).ThenBy(j => j.Id).Take(50)
            .Select(j => new JugadorSancionDto(j.Id, j.Nombres)).ToListAsync(cancellationToken);
    }

    public Task<OperationResult> AddPreventiveAsync(SancionesJugador sancion,
        CancellationToken cancellationToken = default) =>
        dbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var tx = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
            var jugadores = await dbContext.Jugadores.FromSqlInterpolated(
                    $"SELECT * FROM ldbla.jugadores WHERE id = {sancion.JugadorId} FOR UPDATE")
                .AsNoTracking().ToListAsync(cancellationToken);
            if (jugadores.SingleOrDefault()?.Activo != true)
                return OperationResult.Fail("El jugador seleccionado no existe o está inactivo.");

            var duplicada = await dbContext.SancionesJugadors.AsNoTracking().AnyAsync(s =>
                s.JugadorId == sancion.JugadorId && s.Estado == SancionEstados.Preventiva
                && s.ResueltaEn == null && s.VocaliaOrigenId == null
                && s.Motivo == sancion.Motivo && s.Articulo == sancion.Articulo
                && s.PartidosImpuestos == sancion.PartidosImpuestos
                && s.Observaciones == sancion.Observaciones, cancellationToken);
            if (duplicada)
                return OperationResult.Fail("Ya existe una preventiva con los mismos datos. Si es otro incidente, identifíquelo en el motivo u observaciones.");

            sancion.Id = 0;
            dbContext.SancionesJugadors.Add(sancion);
            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);
                return OperationResult.Ok("Sanción preventiva registrada.");
            }
            finally
            {
                dbContext.Entry(sancion).State = EntityState.Detached;
            }
        });

    public Task<SancionDetalleDto?> GetDetailAsync(long id, CancellationToken cancellationToken = default)
        => dbContext.SancionesJugadors.AsNoTracking().Where(s => s.Id == id)
            .Select(s => new SancionDetalleDto(s.Id, s.Jugador.Nombres, s.Motivo, s.Articulo,
                s.Estado, s.PartidosImpuestos, s.PartidosSancionCumplidos.Count, s.Observaciones,
                s.CreadoEn, s.ResueltaEn, s.VocaliaOrigenId, s.ReunionId, s.CreadoPor, s.ActualizadoPor))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<ReunionDisciplinaDto>> GetMeetingsAsync(CancellationToken cancellationToken = default)
        => await dbContext.Reuniones.AsNoTracking()
            .Where(r => r.Tipo == ReunionReglas.Disciplina && r.NumeroActa != null && r.NumeroActa.Trim() != "")
            .OrderByDescending(r => r.Fecha).ThenByDescending(r => r.Id)
            .Select(r => new ReunionDisciplinaDto(r.Id, r.Fecha, r.NumeroActa))
            .ToListAsync(cancellationToken);
}
