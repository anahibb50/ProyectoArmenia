using System.ComponentModel.DataAnnotations;
using LigaArmenia.Domain.Constants;
using LigaArmenia.Application.DTOs.Reuniones;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace LigaArmenia.Web.ViewModels.Reuniones;

public sealed class ReunionIndexViewModel
{
    [Required]
    public DateOnly? Fecha { get; set; }
    [Required]
    public string Tipo { get; set; } = "";
    [Required, StringLength(ReunionReglas.MaxNumeroActa)]
    [Display(Name = "Número de acta")]
    public string NumeroActa { get; set; } = "";
    [StringLength(ReunionReglas.MaxTexto)]
    public string? Observaciones { get; set; }
    [BindNever, ValidateNever]
    public ReunionPanelDto Panel { get; set; } = null!;
}

public sealed record RevisionIndexViewModel(IReadOnlyList<VocaliaRevisionDto> Vocalias, string? Estado);

public sealed record VocaliaDetalleViewModel(VocaliaRevisionDetalleDto Detalle, IReadOnlyList<RevisionHistorialDto> Historial);
public sealed class ResolverVocaliaViewModel
{
    [Range(1, int.MaxValue)] public int Version { get; set; }
    [Required, Range(typeof(long), "1", "9223372036854775807")]
    [Display(Name = "Acta técnica")] public long? ReunionId { get; set; }
    [Required] public string Decision { get; set; } = "";
    [Range(0, short.MaxValue)] public short? GolesLocal { get; set; }
    [Range(0, short.MaxValue)] public short? GolesVisitante { get; set; }
    public string? TipoResultado { get; set; }
    [Required, StringLength(ReunionReglas.MaxTexto)] public string Fundamento { get; set; } = "";
    [BindNever, ValidateNever] public VocaliaRevisionDetalleDto Detalle { get; set; } = null!;
    [BindNever, ValidateNever] public IReadOnlyList<ReunionItemDto> Actas { get; set; } = [];
}
