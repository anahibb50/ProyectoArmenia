using LigaArmenia.Application.DTOs.Designaciones;
using LigaArmenia.Application.Interfaces.Repositories;
using LigaArmenia.Domain.Rules;
using LigaArmenia.Domain.Constants;
using LigaArmenia.Domain.Entities;
using LigaArmenia.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace LigaArmenia.Infrastructure.Repositories;

public sealed class DesignacionVocaliaRepository : IDesignacionVocaliaRepository
{
    private static readonly string[] ClosedMatchStates =
    [
        VocaliaMovilReglas.PartidoAprobado,
        VocaliaMovilReglas.PartidoAnulado,
        VocaliaMovilReglas.PartidoSuspendido,
        "FINALIZADO",
        "CANCELADO",
        "SUSPENDIDO_DEFINITIVO"
    ];

    private readonly LigaArmeniaDbContext _db;

    public DesignacionVocaliaRepository(LigaArmeniaDbContext db)
    {
        _db = db;
    }

    public async Task<(IReadOnlyList<DesignacionPartidoListItemDto> Items, int TotalFiltered, int TotalSinDesignar, int TotalDesignados, int TotalSustituidos)>
        SearchPartidosAsync(DesignacionFilterDto filter, CancellationToken cancellationToken = default)
    {
        var page = filter.Page < 1 ? 1 : filter.Page;
        var pageSize = Math.Clamp(filter.PageSize, 5, 50);

        var query = _db.Partidos
            .AsNoTracking()
            .Include(p => p.Categoria)
            .Include(p => p.Cancha)
            .Include(p => p.Horario)
            .Include(p => p.Equipo)
            .Include(p => p.EquipoNavigation)
            .Include(p => p.DesignacionesVocalium!)
                .ThenInclude(d => d.Vocal)
            .Include(p => p.DesignacionesVocalium!)
                .ThenInclude(d => d.EquipoResponsable)
            .Include(p => p.CambiosDesignacionVocals)
            .Include(p => p.Vocalias)
            .AsQueryable();

        if (filter.Fecha.HasValue)
            query = query.Where(p => p.Fecha == filter.Fecha.Value);

        if (!string.IsNullOrWhiteSpace(filter.Cancha))
        {
            var cancha = filter.Cancha.Trim().ToUpperInvariant();
            query = query.Where(p => p.Cancha.Codigo == cancha);
        }

        // Conteos globales bajo los filtros de fecha/categoría/serie (sin estado designación)
        var baseRows = await query
            .Select(p => new
            {
                p.Id,
                TieneDesignacion = p.DesignacionesVocalium != null && p.DesignacionesVocalium.VocalId != null,
                Sustituciones = p.CambiosDesignacionVocals.Count
            })
            .ToListAsync(cancellationToken);

        var totalSinDesignar = baseRows.Count(r => !r.TieneDesignacion);
        var totalSustituidos = baseRows.Count(r => r.TieneDesignacion && r.Sustituciones > 0);
        var totalDesignados = baseRows.Count(r => r.TieneDesignacion && r.Sustituciones == 0);

        if (!string.IsNullOrWhiteSpace(filter.EstadoDesignacion))
        {
            var estado = filter.EstadoDesignacion.Trim().ToUpperInvariant();
            query = estado switch
            {
                EstadosDesignacionFiltro.SinDesignar =>
                    query.Where(p => p.DesignacionesVocalium == null || p.DesignacionesVocalium.VocalId == null),
                EstadosDesignacionFiltro.Designado =>
                    query.Where(p =>
                        p.DesignacionesVocalium != null &&
                        p.DesignacionesVocalium.VocalId != null &&
                        !p.CambiosDesignacionVocals.Any()),
                EstadosDesignacionFiltro.Sustituido =>
                    query.Where(p =>
                        p.DesignacionesVocalium != null &&
                        p.DesignacionesVocalium.VocalId != null &&
                        p.CambiosDesignacionVocals.Any()),
                _ => query
            };
        }

        var totalFiltered = await query.CountAsync(cancellationToken);
        var totalPages = Math.Max(1, (int)Math.Ceiling((double)totalFiltered / pageSize));
        var safePage = Math.Clamp(page, 1, totalPages);

        var partidos = await query
            .OrderBy(p => p.Fecha)
            .ThenBy(p => p.Horario != null ? p.Horario.HoraInicio : TimeOnly.MinValue)
            .ThenBy(p => p.Id)
            .Skip((safePage - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = partidos.Select(MapListItem).ToList();
        return (items, totalFiltered, totalSinDesignar, totalDesignados, totalSustituidos);
    }

    public async Task<DesignacionDetalleDto?> GetDetalleAsync(long partidoId, CancellationToken cancellationToken = default)
    {
        var partido = await _db.Partidos
            .AsNoTracking()
            .Include(p => p.Categoria)
            .Include(p => p.Horario)
            .Include(p => p.Equipo)
            .Include(p => p.EquipoNavigation)
            .Include(p => p.DesignacionesVocalium!)
                .ThenInclude(d => d.Vocal)
            .Include(p => p.DesignacionesVocalium!)
                .ThenInclude(d => d.EquipoResponsable)
            .Include(p => p.CambiosDesignacionVocals)
                .ThenInclude(c => c.VocalAnterior)
            .Include(p => p.CambiosDesignacionVocals)
                .ThenInclude(c => c.VocalNuevo)
            .Include(p => p.CambiosDesignacionVocals)
                .ThenInclude(c => c.EquipoAnterior)
            .Include(p => p.CambiosDesignacionVocals)
                .ThenInclude(c => c.EquipoNuevo)
            .Include(p => p.CambiosDesignacionVocals)
                .ThenInclude(c => c.CambiadoPorNavigation)
            .Include(p => p.Vocalias)
            .FirstOrDefaultAsync(p => p.Id == partidoId, cancellationToken);

        if (partido is null)
            return null;

        var (puede, motivo) = CanModify(partido);
        var designacion = partido.DesignacionesVocalium;

        return new DesignacionDetalleDto
        {
            PartidoId = partido.Id,
            Fecha = partido.Fecha,
            HoraInicio = partido.Horario?.HoraInicio.ToString("HH:mm") ?? "—",
            CategoriaNombre = partido.Categoria.Nombre,
            Serie = partido.Serie?.ToString(),
            EstadoPartido = partido.Estado,
            EquipoLocalId = partido.EquipoLocalId,
            EquipoLocalNombre = partido.Equipo.Nombre,
            EquipoVisitanteId = partido.EquipoVisitanteId,
            EquipoVisitanteNombre = partido.EquipoNavigation.Nombre,
            DesignacionId = designacion?.Id,
            EquipoResponsableId = designacion?.EquipoResponsableId,
            EquipoResponsableNombre = designacion?.EquipoResponsable?.Nombre,
            VocalId = designacion?.VocalId,
            VocalNombre = designacion?.Vocal?.Nombres,
            Observaciones = designacion?.Observaciones,
            DesignadoEn = designacion?.DesignadoEn,
            ActualizadoEn = designacion?.ActualizadoEn,
            PuedeModificarse = puede,
            MotivoBloqueo = motivo,
            Historial = partido.CambiosDesignacionVocals
                .OrderByDescending(c => c.RegistradoEn)
                .Select(c => new CambioDesignacionItemDto
                {
                    RegistradoEn = c.RegistradoEn,
                    VocalAnterior = c.VocalAnterior?.Nombres,
                    VocalNuevo = c.VocalNuevo?.Nombres,
                    EquipoAnterior = c.EquipoAnterior?.Nombre,
                    EquipoNuevo = c.EquipoNuevo?.Nombre,
                    Motivo = c.Motivo,
                    CambiadoPor = c.CambiadoPorNavigation?.Nombres
                })
                .ToList()
        };
    }

    public Task<Partido?> GetPartidoForUpdateAsync(long partidoId, CancellationToken cancellationToken = default)
    {
        return _db.Partidos
            .Include(p => p.DesignacionesVocalium)
            .Include(p => p.Vocalias)
            .FirstOrDefaultAsync(p => p.Id == partidoId, cancellationToken);
    }

    public Task<DesignacionesVocalium?> GetByPartidoIdAsync(long partidoId, CancellationToken cancellationToken = default)
    {
        return _db.DesignacionesVocalia
            .FirstOrDefaultAsync(d => d.PartidoId == partidoId, cancellationToken);
    }

    public Task<Vocale?> GetVocalActivoAsync(long vocalId, CancellationToken cancellationToken = default)
    {
        var vocalRole = SystemRoles.Vocal.ToUpperInvariant();
        return _db.Vocales
            .Include(v => v.Usuario)!
                .ThenInclude(u => u!.UsuariosRoleUsuarios)
                    .ThenInclude(ur => ur.Rol)
            .FirstOrDefaultAsync(v =>
                v.Id == vocalId &&
                v.Activo &&
                v.Usuario != null &&
                v.Usuario.Activo &&
                v.Usuario.UsuariosRoleUsuarios.Any(ur => ur.Rol.Nombre.ToUpper() == vocalRole),
                cancellationToken);
    }

    public async Task<IReadOnlyList<PartidoVocaliaDia>> GetPartidosDelDiaAsync(
        DateOnly fecha,
        string? canchaCodigo,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Partidos
            .AsNoTracking()
            .Include(p => p.Categoria)
            .Include(p => p.Cancha)
            .Include(p => p.Horario)
            .Include(p => p.Equipo)
            .Include(p => p.EquipoNavigation)
            .Include(p => p.DesignacionesVocalium)
            .Include(p => p.Vocalias)
            .Where(p => p.Fecha == fecha);

        if (!string.IsNullOrWhiteSpace(canchaCodigo))
        {
            var codigo = canchaCodigo.Trim().ToUpperInvariant();
            query = query.Where(p => p.Cancha.Codigo == codigo);
        }

        var partidos = await query.ToListAsync(cancellationToken);
        return partidos.Select(p =>
        {
            var (puede, _) = CanModify(p);
            return new PartidoVocaliaDia(
                p.Id,
                p.Categoria.Codigo,
                p.Horario?.HoraInicio ?? TimeOnly.MinValue,
                p.EquipoLocalId,
                p.Equipo.Nombre,
                p.EquipoVisitanteId,
                p.EquipoNavigation.Nombre,
                p.DesignacionesVocalium?.VocalId is not null,
                puede);
        }).ToList();
    }

    public async Task<IReadOnlyList<Vocale>> GetVocalesActivosPorEquipoAsync(
        IReadOnlyCollection<long> equipoIds,
        CancellationToken cancellationToken = default)
    {
        if (equipoIds.Count == 0)
            return Array.Empty<Vocale>();

        var vocalRole = SystemRoles.Vocal.ToUpperInvariant();
        var ids = equipoIds.Distinct().ToArray();
        return await _db.Vocales
            .AsNoTracking()
            .Include(v => v.Usuario)!
                .ThenInclude(u => u!.UsuariosRoleUsuarios)
                    .ThenInclude(ur => ur.Rol)
            .Where(v =>
                v.EquipoId != null &&
                ids.Contains(v.EquipoId.Value) &&
                v.Activo &&
                v.Usuario != null &&
                v.Usuario.Activo &&
                v.Usuario.UsuariosRoleUsuarios.Any(ur => ur.Rol.Nombre.ToUpper() == vocalRole))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CategoriaOpcionDto>> GetCategoriasAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Categorias
            .AsNoTracking()
            .OrderBy(c => c.Nombre)
            .Select(c => new CategoriaOpcionDto { Id = c.Id, Nombre = c.Nombre })
            .ToListAsync(cancellationToken);
    }

    public async Task AddDesignacionAsync(DesignacionesVocalium designacion, CancellationToken cancellationToken = default)
    {
        await _db.DesignacionesVocalia.AddAsync(designacion, cancellationToken);
    }

    public async Task AddCambioAsync(CambiosDesignacionVocal cambio, CancellationToken cancellationToken = default)
    {
        await _db.CambiosDesignacionVocals.AddAsync(cambio, cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        => _db.SaveChangesAsync(cancellationToken);

    private static DesignacionPartidoListItemDto MapListItem(Partido p)
    {
        var designacion = p.DesignacionesVocalium;
        var sustituciones = p.CambiosDesignacionVocals.Count;
        var tieneVocal = designacion?.VocalId != null;
        var estado = !tieneVocal
            ? EstadosDesignacionFiltro.SinDesignar
            : sustituciones > 0
                ? EstadosDesignacionFiltro.Sustituido
                : EstadosDesignacionFiltro.Designado;

        var (puede, motivo) = CanModify(p);

        return new DesignacionPartidoListItemDto
        {
            PartidoId = p.Id,
            Fecha = p.Fecha,
            HoraInicio = p.Horario?.HoraInicio.ToString("HH:mm") ?? "—",
            CanchaNombre = p.Cancha.Nombre,
            CategoriaNombre = p.Categoria.Nombre,
            CategoriaId = p.CategoriaId,
            Serie = p.Serie?.ToString(),
            Etapa = p.Etapa,
            EstadoPartido = p.Estado,
            EquipoLocalId = p.EquipoLocalId,
            EquipoLocalNombre = p.Equipo.Nombre,
            EquipoVisitanteId = p.EquipoVisitanteId,
            EquipoVisitanteNombre = p.EquipoNavigation.Nombre,
            DesignacionId = designacion?.Id,
            EquipoResponsableId = designacion?.EquipoResponsableId,
            EquipoResponsableNombre = designacion?.EquipoResponsable?.Nombre,
            VocalId = designacion?.VocalId,
            VocalNombre = designacion?.Vocal?.Nombres,
            EstadoDesignacion = estado,
            CantidadSustituciones = sustituciones,
            PuedeModificarse = puede,
            MotivoBloqueo = motivo
        };
    }

    private static (bool Puede, string? Motivo) CanModify(Partido partido)
    {
        if (ClosedMatchStates.Contains(partido.Estado.ToUpperInvariant()))
            return (false, "El partido está cerrado y su designación ya no puede modificarse.");

        if (partido.AprobadoEn is not null)
            return (false, "El partido ya fue aprobado y su designación no puede modificarse.");

        if (partido.Vocalias is not null &&
            string.Equals(partido.Vocalias.Estado, VocaliaMovilReglas.VocaliaAprobada, StringComparison.OrdinalIgnoreCase))
        {
            return (false, "La vocalía del encuentro ya fue aprobada. No se modifica la designación para preservar el historial.");
        }

        return (true, null);
    }
}
