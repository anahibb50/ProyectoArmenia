using System.ComponentModel.DataAnnotations;
using LigaArmenia.Application.DTOs.Sanciones;
using LigaArmenia.Domain.Constants;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace LigaArmenia.Web.ViewModels.Sanciones;

public sealed class RegistroSancionViewModel
{
    [Required(ErrorMessage = "Seleccione un jugador.")]
    [Range(typeof(long), "1", "9223372036854775807", ErrorMessage = "Seleccione un jugador válido.")]
    [Display(Name = "Jugador")]
    public long? JugadorId { get; set; }

    [Required(ErrorMessage = "Ingrese el motivo.")]
    [StringLength(SancionValidaciones.MaxMotivo, ErrorMessage = "El motivo supera la longitud permitida.")]
    [RegularExpression(@"[\s\S]*\S[\s\S]*", ErrorMessage = "Ingrese un motivo que no esté vacío.")]
    public string Motivo { get; set; } = string.Empty;

    [StringLength(SancionValidaciones.MaxArticulo, ErrorMessage = "El artículo supera la longitud permitida.")]
    [Display(Name = "Artículo del reglamento")]
    public string? Articulo { get; set; }

    [Required(ErrorMessage = "Ingrese los partidos propuestos (0 si están pendientes).")]
    [Range(0, short.MaxValue, ErrorMessage = "Ingrese una cantidad entera no negativa dentro del rango permitido.")]
    [Display(Name = "Partidos propuestos")]
    public short? PartidosImpuestos { get; set; }

    [StringLength(SancionValidaciones.MaxObservaciones, ErrorMessage = "Las observaciones superan la longitud permitida.")]
    public string? Observaciones { get; set; }

    [StringLength(SancionValidaciones.MaxBusqueda, ErrorMessage = "La búsqueda supera la longitud permitida.")]
    public string? Busqueda { get; set; }

    [BindNever, ValidateNever]
    public IReadOnlyList<JugadorSancionDto> Jugadores { get; set; } = Array.Empty<JugadorSancionDto>();
}
