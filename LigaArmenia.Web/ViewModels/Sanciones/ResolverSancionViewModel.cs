using System.ComponentModel.DataAnnotations;
using LigaArmenia.Application.DTOs.Sanciones;
using LigaArmenia.Domain.Constants;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace LigaArmenia.Web.ViewModels.Sanciones;

public sealed class ResolverSancionViewModel
{
    [Required(ErrorMessage = "Seleccione un acta de disciplina.")]
    [Range(typeof(long), "1", "9223372036854775807", ErrorMessage = "Seleccione un acta válida.")]
    [Display(Name = "Acta de disciplina")]
    public long? ReunionId { get; set; }

    [Required(ErrorMessage = "Seleccione una decisión.")]
    [Display(Name = "Decisión")]
    public string Decision { get; set; } = string.Empty;

    [Range(1, short.MaxValue, ErrorMessage = "Ingrese una cantidad entera positiva dentro del rango permitido.")]
    [Display(Name = "Partidos impuestos (solo si se confirma)")]
    public short? PartidosImpuestos { get; set; }

    [Required(ErrorMessage = "Ingrese el fundamento.")]
    [StringLength(SancionValidaciones.MaxObservaciones, ErrorMessage = "El fundamento supera la longitud permitida.")]
    [RegularExpression(@"[\s\S]*\S[\s\S]*", ErrorMessage = "Ingrese un fundamento que no esté vacío.")]
    public string Fundamento { get; set; } = string.Empty;

    [BindNever, ValidateNever]
    public SancionDetalleDto Detalle { get; set; } = null!;

    [BindNever, ValidateNever]
    public IReadOnlyList<ReunionDisciplinaDto> Reuniones { get; set; } = Array.Empty<ReunionDisciplinaDto>();
}
