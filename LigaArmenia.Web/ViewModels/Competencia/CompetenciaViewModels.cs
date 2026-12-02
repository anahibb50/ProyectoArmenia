using System.ComponentModel.DataAnnotations;
using LigaArmenia.Application.DTOs.Competencia;

namespace LigaArmenia.Web.ViewModels.Competencia;

public sealed record FiltroCompetencia(IReadOnlyList<CategoriaCompetencia> Categorias,
    CategoriaCompetencia? Categoria, EtapaCompetencia? Etapa);

public sealed record CalendarioViewModel(FiltroCompetencia Filtro, IReadOnlyList<PartidoCompetencia> Partidos,
    IReadOnlyList<EquipoCompetencia> Equipos, bool PuedeGestionar);

public sealed record PosicionesViewModel(FiltroCompetencia Filtro, IReadOnlyList<PosicionCompetencia> Posiciones,
    IReadOnlyList<GoleadorCompetencia> Goleadores, IReadOnlyList<PartidoCompetencia> Partidos, bool Publico);

public sealed record ReportesViewModel(FiltroCompetencia Filtro, bool PuedeVerSanciones, bool PuedeVerVocalias,
    IReadOnlyList<PartidoCompetencia> Partidos);

public sealed record ReportePartidosViewModel(string Titulo, FiltroCompetencia Filtro,
    IReadOnlyList<PartidoCompetencia> Partidos, bool Resultados);

public sealed class GenerarCalendarioViewModel
{
    [Range(1, short.MaxValue)]
    public short CategoriaId { get; set; }

    [Range(1, 3)]
    public short Etapa { get; set; }

    [Required]
    public DateOnly? PrimerSabado { get; set; }

    public List<long> Equipos { get; set; } = [];

    [StringLength(10)]
    public string? Grupo { get; set; }

    public string? Fase { get; set; }
}

public sealed class EditarPartidoViewModel
{
    [Microsoft.AspNetCore.Mvc.ModelBinding.Validation.ValidateNever]
    public PartidoCompetencia Partido { get; set; } = null!;
    public IReadOnlyList<TurnoCompetencia> Turnos { get; set; } = [];
    public IReadOnlyList<EquipoCompetencia> Equipos { get; set; } = [];
    public IReadOnlyList<CambioCompetencia> Historial { get; set; } = [];
    public bool PuedeGestionar { get; set; }

    [Required(ErrorMessage = "Indica la fecha del partido.")]
    public DateOnly? Fecha { get; set; }

    [Range(1, short.MaxValue, ErrorMessage = "Selecciona un horario.")]
    public short HorarioId { get; set; }

    [Range(typeof(long), "1", "9223372036854775807")]
    public long LocalId { get; set; }

    [Range(typeof(long), "1", "9223372036854775807")]
    public long VisitanteId { get; set; }

    [Required(ErrorMessage = "Indica el motivo del cambio.")]
    [StringLength(200, ErrorMessage = "El motivo puede tener hasta 200 caracteres.")]
    public string Motivo { get; set; } = "";
}
