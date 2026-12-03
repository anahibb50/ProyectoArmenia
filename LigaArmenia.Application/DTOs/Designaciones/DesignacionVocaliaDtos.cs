namespace LigaArmenia.Application.DTOs.Designaciones;

public sealed class DesignacionFilterDto
{
    public DateOnly? Fecha { get; set; }
    public string? Cancha { get; set; }
    public short? CategoriaId { get; set; }
    public string? Serie { get; set; }
    public string? EstadoDesignacion { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public static class EstadosDesignacionFiltro
{
    public const string SinDesignar = "SIN_DESIGNAR";
    public const string Designado = "DESIGNADO";
    public const string Sustituido = "SUSTITUIDO";

    public static readonly IReadOnlyList<string> Valores =
    [
        SinDesignar,
        Designado,
        Sustituido
    ];

    public static string Etiqueta(string? codigo) => codigo?.ToUpperInvariant() switch
    {
        SinDesignar => "Sin designar",
        Designado => "Designado",
        Sustituido => "Sustitución realizada",
        _ => "—"
    };
}

public sealed class DesignacionPartidoListItemDto
{
    public long PartidoId { get; init; }
    public DateOnly? Fecha { get; init; }
    public string HoraInicio { get; init; } = "—";
    public string CanchaNombre { get; init; } = string.Empty;
    public string CategoriaNombre { get; init; } = string.Empty;
    public short CategoriaId { get; init; }
    public string? Serie { get; init; }
    public short Etapa { get; init; }
    public string EstadoPartido { get; init; } = string.Empty;
    public long EquipoLocalId { get; init; }
    public string EquipoLocalNombre { get; init; } = string.Empty;
    public long EquipoVisitanteId { get; init; }
    public string EquipoVisitanteNombre { get; init; } = string.Empty;
    public long? DesignacionId { get; init; }
    public long? EquipoResponsableId { get; init; }
    public string? EquipoResponsableNombre { get; init; }
    public long? VocalId { get; init; }
    public string? VocalNombre { get; init; }
    public string EstadoDesignacion { get; init; } = EstadosDesignacionFiltro.SinDesignar;
    public int CantidadSustituciones { get; init; }
    public bool PuedeModificarse { get; init; }
    public string? MotivoBloqueo { get; init; }
}

public sealed class DesignacionPagedResultDto
{
    public IReadOnlyList<DesignacionPartidoListItemDto> Items { get; init; } = Array.Empty<DesignacionPartidoListItemDto>();
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalFiltered { get; init; }
    public int TotalPages => PageSize <= 0 ? 1 : Math.Max(1, (int)Math.Ceiling((double)TotalFiltered / PageSize));
    public int TotalSinDesignar { get; init; }
    public int TotalDesignados { get; init; }
    public int TotalSustituidos { get; init; }
}

public sealed class DesignacionDetalleDto
{
    public long PartidoId { get; init; }
    public DateOnly? Fecha { get; init; }
    public string HoraInicio { get; init; } = "—";
    public string CategoriaNombre { get; init; } = string.Empty;
    public string? Serie { get; init; }
    public string EstadoPartido { get; init; } = string.Empty;
    public long EquipoLocalId { get; init; }
    public string EquipoLocalNombre { get; init; } = string.Empty;
    public long EquipoVisitanteId { get; init; }
    public string EquipoVisitanteNombre { get; init; } = string.Empty;
    public long? DesignacionId { get; init; }
    public long? EquipoResponsableId { get; init; }
    public string? EquipoResponsableNombre { get; init; }
    public long? VocalId { get; init; }
    public string? VocalNombre { get; init; }
    public string? Observaciones { get; init; }
    public DateTime? DesignadoEn { get; init; }
    public DateTime? ActualizadoEn { get; init; }
    public bool PuedeModificarse { get; init; }
    public string? MotivoBloqueo { get; init; }
    public IReadOnlyList<CambioDesignacionItemDto> Historial { get; init; } = Array.Empty<CambioDesignacionItemDto>();
}

public sealed class CambioDesignacionItemDto
{
    public DateTime RegistradoEn { get; init; }
    public string? VocalAnterior { get; init; }
    public string? VocalNuevo { get; init; }
    public string? EquipoAnterior { get; init; }
    public string? EquipoNuevo { get; init; }
    public string Motivo { get; init; } = string.Empty;
    public string? CambiadoPor { get; init; }
}

public sealed class PropuestaDesignacionDto
{
    public bool Puede { get; init; }
    public string? Motivo { get; init; }
    public long EquipoResponsableId { get; init; }
    public string EquipoResponsableNombre { get; init; } = string.Empty;
    public long VocalId { get; init; }
    public string VocalNombre { get; init; } = string.Empty;
    public string PartidoSiguiente { get; init; } = string.Empty;
}

public sealed class GuardarDesignacionDto
{
    public long PartidoId { get; set; }
    public long EquipoResponsableId { get; set; }
    public long VocalId { get; set; }
    public string? Observaciones { get; set; }
    public string? MotivoSustitucion { get; set; }
}

public sealed class CategoriaOpcionDto
{
    public short Id { get; init; }
    public string Nombre { get; init; } = string.Empty;
}
