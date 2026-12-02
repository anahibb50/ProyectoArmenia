using System.ComponentModel.DataAnnotations;
using LigaArmenia.Application.DTOs.Designaciones;
using LigaArmenia.Application.DTOs.Vocales;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace LigaArmenia.Web.ViewModels.Designaciones;

public sealed class DesignacionIndexViewModel
{
    public DateOnly? Fecha { get; set; }
    public short? CategoriaId { get; set; }
    public string? Serie { get; set; }
    public string? EstadoDesignacion { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public int TotalFiltered { get; set; }
    public int TotalPages { get; set; }
    public int TotalSinDesignar { get; set; }
    public int TotalDesignados { get; set; }
    public int TotalSustituidos { get; set; }
    public IReadOnlyList<DesignacionPartidoListItemDto> Items { get; set; } = Array.Empty<DesignacionPartidoListItemDto>();
    public IReadOnlyList<CategoriaOpcionDto> Categorias { get; set; } = Array.Empty<CategoriaOpcionDto>();
}

public sealed class DesignarVocalViewModel
{
    public long PartidoId { get; set; }

    [Display(Name = "Equipo responsable")]
    [Required(ErrorMessage = "Seleccione el equipo responsable.")]
    public long EquipoResponsableId { get; set; }

    [Display(Name = "Vocal designado")]
    [Required(ErrorMessage = "Seleccione el vocal.")]
    public long VocalId { get; set; }

    [Display(Name = "Observaciones")]
    [StringLength(1000, ErrorMessage = "Las observaciones no pueden superar 1000 caracteres.")]
    public string? Observaciones { get; set; }

    public DesignacionDetalleDto? Detalle { get; set; }
    public IReadOnlyList<VocalDisponibleDto> Vocales { get; set; } = Array.Empty<VocalDisponibleDto>();

    public IEnumerable<SelectListItem> EquiposParticipantes
    {
        get
        {
            if (Detalle is null)
                return Array.Empty<SelectListItem>();

            return
            [
                new SelectListItem(Detalle.EquipoLocalNombre, Detalle.EquipoLocalId.ToString(),
                    Detalle.EquipoResponsableId == Detalle.EquipoLocalId),
                new SelectListItem(Detalle.EquipoVisitanteNombre, Detalle.EquipoVisitanteId.ToString(),
                    Detalle.EquipoResponsableId == Detalle.EquipoVisitanteId)
            ];
        }
    }
}

public sealed class SustituirVocalViewModel
{
    public long PartidoId { get; set; }

    [Display(Name = "Equipo responsable")]
    [Required(ErrorMessage = "Seleccione el equipo responsable.")]
    public long EquipoResponsableId { get; set; }

    [Display(Name = "Nuevo vocal")]
    [Required(ErrorMessage = "Seleccione el nuevo vocal.")]
    public long VocalId { get; set; }

    [Display(Name = "Motivo de la sustitución")]
    [Required(ErrorMessage = "Indique el motivo de la sustitución.")]
    [StringLength(500, ErrorMessage = "El motivo no puede superar 500 caracteres.")]
    public string MotivoSustitucion { get; set; } = string.Empty;

    [Display(Name = "Observaciones")]
    [StringLength(1000)]
    public string? Observaciones { get; set; }

    public DesignacionDetalleDto? Detalle { get; set; }
    public IReadOnlyList<VocalDisponibleDto> Vocales { get; set; } = Array.Empty<VocalDisponibleDto>();

    public IEnumerable<SelectListItem> EquiposParticipantes
    {
        get
        {
            if (Detalle is null)
                return Array.Empty<SelectListItem>();

            return
            [
                new SelectListItem(Detalle.EquipoLocalNombre, Detalle.EquipoLocalId.ToString(),
                    Detalle.EquipoResponsableId == Detalle.EquipoLocalId),
                new SelectListItem(Detalle.EquipoVisitanteNombre, Detalle.EquipoVisitanteId.ToString(),
                    Detalle.EquipoResponsableId == Detalle.EquipoVisitanteId)
            ];
        }
    }
}
