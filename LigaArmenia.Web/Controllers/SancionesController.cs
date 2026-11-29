using LigaArmenia.Application.Interfaces.Services;
using LigaArmenia.Application.DTOs.Sanciones;
using LigaArmenia.Web.ViewModels.Sanciones;
using LigaArmenia.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LigaArmenia.Web.Controllers;

[Authorize(Policy = SystemPermissions.SancionesConsultar)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SancionesController(ISancionService sancionService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? busqueda, string? estado, int page = 1,
        int pageSize = 10, CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid || busqueda is { Length: > SancionValidaciones.MaxBusqueda }
            || SancionValidaciones.TieneControlesInvalidos(busqueda)
            || page < 1 || pageSize is < 5 or > 50
            || (!string.IsNullOrWhiteSpace(estado) && !SancionEstados.Valores.Any(v =>
                string.Equals(v, estado.Trim(), StringComparison.OrdinalIgnoreCase))))
        {
            TempData["ErrorMessage"] = "Revise los filtros de búsqueda.";
            return RedirectToAction(nameof(Index));
        }

        var model = await sancionService.SearchPagedAsync(busqueda, estado, page, pageSize,
            cancellationToken);
        return View(model);
    }
    [HttpGet]
    [Authorize(Policy = SystemPermissions.SancionesGestionar)]
    public async Task<IActionResult> Create(string? busqueda, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || busqueda is { Length: > SancionValidaciones.MaxBusqueda }
            || SancionValidaciones.TieneControlesInvalidos(busqueda))
        {
            TempData["ErrorMessage"] = "Revise el texto de búsqueda.";
            return RedirectToAction(nameof(Create));
        }

        var model = new RegistroSancionViewModel { Busqueda = busqueda };
        model.Jugadores = await sancionService.SearchPlayersAsync(busqueda, null, cancellationToken);
        return View(model);
    }

    [HttpPost]
    [Authorize(Policy = SystemPermissions.SancionesGestionar)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(RegistroSancionViewModel model, CancellationToken cancellationToken)
    {
        if (SancionValidaciones.TieneControlesInvalidos(model.Busqueda))
            ModelState.AddModelError(nameof(model.Busqueda), "La búsqueda contiene caracteres no permitidos.");

        if (ModelState.IsValid && model.JugadorId is long jugadorId && model.PartidosImpuestos is short partidos)
        {
            var result = await sancionService.RegisterPreventiveAsync(new RegistroSancionDto(
                jugadorId, model.Motivo, model.Articulo, partidos,
                model.Observaciones), cancellationToken);

            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = result.Message;
                return RedirectToAction(nameof(Index));
            }

            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, error);
        }

        model.Jugadores = await sancionService.SearchPlayersAsync(model.Busqueda, model.JugadorId, cancellationToken);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(long id, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || id <= 0)
            return BadRequest();
        var detalle = await sancionService.GetDetailAsync(id, cancellationToken);
        return detalle is null ? NotFound() : View(detalle);
    }

    [HttpGet]
    [Authorize(Policy = SystemPermissions.SancionesGestionar)]
    public async Task<IActionResult> Resolve(long id, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || id <= 0)
            return BadRequest();
        var detalle = await sancionService.GetDetailAsync(id, cancellationToken);
        if (detalle is null)
            return NotFound();
        if (!detalle.PuedeResolver)
            return RedirectToAction(nameof(Details), new { id });

        var model = new ResolverSancionViewModel
        {
            Detalle = detalle,
            PartidosImpuestos = detalle.PartidosImpuestos > 0 ? detalle.PartidosImpuestos : null,
            Reuniones = await sancionService.GetMeetingsAsync(cancellationToken)
        };
        return View(model);
    }

    [HttpPost]
    [Authorize(Policy = SystemPermissions.SancionesGestionar)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Resolve(long id, ResolverSancionViewModel model, CancellationToken cancellationToken)
    {
        if (id <= 0)
            return BadRequest();
        var detalle = await sancionService.GetDetailAsync(id, cancellationToken);
        if (detalle is null)
            return NotFound();
        if (!detalle.PuedeResolver)
        {
            TempData["ErrorMessage"] = "La sanción ya no está pendiente de resolución.";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (model.Decision == SancionEstados.Activa && model.PartidosImpuestos is null)
            ModelState.AddModelError(nameof(model.PartidosImpuestos), "Ingrese los partidos impuestos.");

        if (ModelState.IsValid && model.ReunionId.HasValue)
        {
            var result = await sancionService.ResolvePreventiveAsync(new ResolverSancionDto(id,
                model.ReunionId.Value, model.Decision, model.PartidosImpuestos, model.Fundamento), cancellationToken);
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = result.Message;
                return RedirectToAction(nameof(Details), new { id });
            }
            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, error);
        }
        model.Detalle = detalle;
        model.Reuniones = await sancionService.GetMeetingsAsync(cancellationToken);
        return View(model);
    }
}
