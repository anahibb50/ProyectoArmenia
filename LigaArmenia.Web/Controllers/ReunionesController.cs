using LigaArmenia.Application.DTOs.Reuniones;
using LigaArmenia.Application.Interfaces.Services;
using LigaArmenia.Domain.Constants;
using LigaArmenia.Domain.Rules;
using LigaArmenia.Web.ViewModels.Reuniones;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LigaArmenia.Web.Controllers;

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ReunionesController(IReunionService service) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var panel = await service.GetPanelAsync(ct);
        if (panel is null) return Forbid();
        return View(new ReunionIndexViewModel { Panel = panel, Fecha = ReglasJugador.Hoy() });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(ReunionIndexViewModel model, CancellationToken ct)
    {
        var panel = await service.GetPanelAsync(ct);
        if (panel is null) return Forbid();
        if (!string.IsNullOrWhiteSpace(model.Tipo) && !panel.Tipos.Contains(model.Tipo)) return Forbid();
        if (ModelState.IsValid && model.Fecha.HasValue)
        {
            var result = await service.RegisterAsync(new NuevaReunionDto(model.Fecha.Value,
                model.Tipo, model.NumeroActa, model.Observaciones), ct);
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = result.Message;
                return RedirectToAction(nameof(Index));
            }
            foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error);
        }
        model.Panel = panel;
        return View(model);
    }

    [HttpGet, Authorize(Policy = SystemPermissions.VocaliasRevisar)]
    public async Task<IActionResult> Revision(string? estado, CancellationToken ct)
    {
        if (!ModelState.IsValid || (!string.IsNullOrEmpty(estado) && !ReunionReglas.EstadoRevisionValido(estado)))
        {
            TempData["ErrorMessage"] = "Seleccione un estado de revisión válido.";
            return RedirectToAction(nameof(Revision));
        }
        var items = await service.GetVocaliasAsync(string.IsNullOrEmpty(estado) ? null : estado, ct);
        if (items is null) return Forbid();
        return View(new RevisionIndexViewModel(items, estado));
    }

    [HttpGet, Authorize(Policy = SystemPermissions.VocaliasRevisar)]
    public async Task<IActionResult> Detalle(long id, CancellationToken ct)
    {
        if (id <= 0) return BadRequest();
        var item = await service.GetVocaliaAsync(id, ct);
        if (item is null) return NotFound();
        var historial = await service.GetHistorialAsync(id, ct);
        return historial is null ? Forbid() : View(new VocaliaDetalleViewModel(item, historial));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = SystemPermissions.VocaliasRevisar)]
    public async Task<IActionResult> Iniciar(long id, int version, CancellationToken ct)
    {
        if (!ModelState.IsValid || id <= 0 || version <= 0) return BadRequest();
        var result = await service.IniciarRevisionAsync(id, version, ct);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Detalle), new { id });
    }

    [HttpGet, Authorize(Policy = SystemPermissions.VocaliasRevisar)]
    public async Task<IActionResult> Resolver(long id, CancellationToken ct)
    {
        if (id <= 0 || !ModelState.IsValid) return BadRequest();
        var item = await service.GetVocaliaAsync(id, ct);
        if (item is null) return NotFound();
        if (!item.PuedeResolver) return RedirectToAction(nameof(Detalle), new { id });
        var panel = await service.GetPanelAsync(ct);
        if (panel is null) return Forbid();
        return View(new ResolverVocaliaViewModel { Detalle = item, Version = item.Version,
            Actas = panel.Actas.Where(a => a.Tipo == ReunionReglas.Tecnica && !string.IsNullOrWhiteSpace(a.NumeroActa)).ToList() });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = SystemPermissions.VocaliasRevisar)]
    public async Task<IActionResult> Resolver(long id, ResolverVocaliaViewModel model, CancellationToken ct)
    {
        if (id <= 0) return BadRequest();
        var item = await service.GetVocaliaAsync(id, ct);
        if (item is null) return NotFound();
        if (!item.PuedeResolver || item.Version != model.Version)
        {
            TempData["ErrorMessage"] = "La vocalía cambió. Revise el informe actualizado.";
            return RedirectToAction(nameof(Detalle), new { id });
        }
        if (ModelState.IsValid && model.ReunionId.HasValue)
        {
            var result = await service.ResolverVocaliaAsync(new ResolverVocaliaDto(id, model.Version,
                model.ReunionId.Value, model.Decision, model.GolesLocal, model.GolesVisitante,
                model.TipoResultado, model.Fundamento), ct);
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = result.Message;
                return RedirectToAction(nameof(Detalle), new { id });
            }
            foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error);
        }
        var panel = await service.GetPanelAsync(ct);
        if (panel is null) return Forbid();
        model.Detalle = item;
        model.Actas = panel.Actas.Where(a => a.Tipo == ReunionReglas.Tecnica && !string.IsNullOrWhiteSpace(a.NumeroActa)).ToList();
        return View(model);
    }
}
