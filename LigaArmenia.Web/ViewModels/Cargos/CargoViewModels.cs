using LigaArmenia.Application.DTOs.Cargos;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using LigaArmenia.Domain.Constants;

namespace LigaArmenia.Web.ViewModels.Cargos;

public sealed record CargoIndexViewModel(IReadOnlyList<CargoDto> Cargos, IReadOnlyList<ActaCargoDto> Actas,
    long? PartidoId, string? Estado, int Pagina);

public sealed class NuevoCargoViewModel
{
    [Range(typeof(long), "1", "9223372036854775807")] public long PartidoId { get; set; }
    public long? EquipoId { get; set; }
    [Required(ErrorMessage = "Seleccione un tipo de cargo.")] public string Tipo { get; set; } = string.Empty;
    [StringLength(CargoReglas.MaximoConcepto)] public string? Concepto { get; set; }
    public long? EventoId { get; set; }
    [BindNever, ValidateNever] public OpcionesCargoDto? Opciones { get; set; }
    [BindNever, ValidateNever] public IReadOnlyList<PartidoCargoDto> Partidos { get; set; } = [];
}

public sealed class PagoCargoViewModel
{
    [Range(typeof(long), "1", "9223372036854775807")] public long CargoId { get; set; }
    [Required, StringLength(11), RegularExpression(@"^[0-9]{1,8}([.,][0-9]{1,2})?$", ErrorMessage = "Ingrese un monto con hasta dos decimales, sin separadores de miles.")]
    public string? Monto { get; set; }
    [Required, StringLength(CargoReglas.MaximoReferencia)] public string Referencia { get; set; } = "";
    [BindNever, ValidateNever] public DetalleCargoDto? Detalle { get; set; }
}
