using LigaArmenia.Application.DTOs.Designaciones;
using LigaArmenia.Application.Interfaces.Services;
using LigaArmenia.Domain.Constants;
using LigaArmenia.Web.ViewModels.Designaciones;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LigaArmenia.Web.Controllers;

[Authorize]
public sealed class DesignacionesVocaliaController : Controller
{
    private readonly IDesignacionVocaliaService _service;

    public DesignacionesVocaliaController(IDesignacionVocaliaService service)
    {
        _service = service;
    }

    [HttpGet]
    [Authorize(Policy = SystemPermissions.PartidosConsultar)]
    public async Task<IActionResult> Index(
        DateOnly? fecha,
        string? cancha,
        string? estadoDesignacion,
        int page = 1,
        CancellationToken cancellationToken = default)
    {
        var result = await _service.SearchPagedAsync(
            new DesignacionFilterDto
            {
                Fecha = fecha,
                Cancha = cancha,
                EstadoDesignacion = estadoDesignacion,
                Page = page,
                PageSize = 20
            },
            cancellationToken);

        return View(new DesignacionIndexViewModel
        {
            Fecha = fecha,
            Cancha = cancha,
            EstadoDesignacion = estadoDesignacion,
            Page = result.Page,
            PageSize = result.PageSize,
            TotalFiltered = result.TotalFiltered,
            TotalPages = result.TotalPages,
            TotalSinDesignar = result.TotalSinDesignar,
            TotalDesignados = result.TotalDesignados,
            TotalSustituidos = result.TotalSustituidos,
            Items = result.Items
        });
    }

    [HttpGet]
    [Authorize(Policy = SystemPermissions.PartidosGestionar)]
    public async Task<IActionResult> Designar(long partidoId, CancellationToken cancellationToken = default)
    {
        if (partidoId <= 0)
            return BadRequest();

        var detalle = await _service.GetDetalleAsync(partidoId, cancellationToken);
        if (detalle is null)
        {
            TempData["ErrorMessage"] = "El partido solicitado no existe.";
            return RedirectToAction(nameof(Index));
        }

        if (detalle.VocalId is not null)
            return RedirectToAction(nameof(Sustituir), new { partidoId });

        if (!detalle.PuedeModificarse)
        {
            TempData["WarningMessage"] = detalle.MotivoBloqueo;
            return RedirectToAction(nameof(Index));
        }

        var propuesta = await _service.ProponerAsync(partidoId, cancellationToken);
        return View(new DesignarVocalViewModel
        {
            PartidoId = partidoId,
            EquipoResponsableId = propuesta.EquipoResponsableId,
            VocalId = propuesta.VocalId,
            Observaciones = detalle.Observaciones,
            Detalle = detalle,
            Propuesta = propuesta
        });
    }

    [HttpPost]
    [Authorize(Policy = SystemPermissions.PartidosGestionar)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Designar(DesignarVocalViewModel model, CancellationToken cancellationToken = default)
    {
        var detalle = await _service.GetDetalleAsync(model.PartidoId, cancellationToken);
        model.Detalle = detalle;
        model.Propuesta = await _service.ProponerAsync(model.PartidoId, cancellationToken);

        if (detalle is null)
        {
            TempData["ErrorMessage"] = "El partido solicitado no existe.";
            return RedirectToAction(nameof(Index));
        }

        if (!ModelState.IsValid)
            return View(model);

        var result = await _service.DesignarAsync(
            new GuardarDesignacionDto
            {
                PartidoId = model.PartidoId,
                EquipoResponsableId = model.EquipoResponsableId,
                VocalId = model.VocalId,
                Observaciones = model.Observaciones
            },
            cancellationToken);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, error);
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Policy = SystemPermissions.PartidosGestionar)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delegar(
        DateOnly? fecha,
        string? cancha,
        string? estadoDesignacion,
        CancellationToken cancellationToken = default)
    {
        if (fecha is null)
        {
            TempData["ErrorMessage"] = "Elige la fecha del día que quieres delegar.";
            return RedirectToAction(nameof(Index), new { cancha, estadoDesignacion });
        }

        var result = await _service.DelegarDiaAsync(fecha.Value, cancha, cancellationToken);
        if (!result.Succeeded)
            TempData["ErrorMessage"] = result.Message ?? "No se pudieron delegar las vocalías.";
        else
            TempData["SuccessMessage"] = result.Message;

        return RedirectToAction(nameof(Index), new
        {
            fecha = fecha.Value.ToString("yyyy-MM-dd"),
            cancha,
            estadoDesignacion
        });
    }

    [HttpGet]
    [Authorize(Policy = SystemPermissions.PartidosGestionar)]
    public async Task<IActionResult> Sustituir(long partidoId, CancellationToken cancellationToken = default)
    {
        if (partidoId <= 0)
            return BadRequest();

        var detalle = await _service.GetDetalleAsync(partidoId, cancellationToken);
        if (detalle is null)
        {
            TempData["ErrorMessage"] = "El partido solicitado no existe.";
            return RedirectToAction(nameof(Index));
        }

        if (detalle.VocalId is null)
            return RedirectToAction(nameof(Designar), new { partidoId });

        if (!detalle.PuedeModificarse)
        {
            TempData["WarningMessage"] = detalle.MotivoBloqueo;
            return RedirectToAction(nameof(Index));
        }

        var vocales = (await _service.GetVocalesDisponiblesAsync(cancellationToken))
            .Where(v => v.Id != detalle.VocalId)
            .ToList();

        return View(new SustituirVocalViewModel
        {
            PartidoId = partidoId,
            EquipoResponsableId = detalle.EquipoResponsableId ?? detalle.EquipoLocalId,
            VocalId = 0,
            Observaciones = detalle.Observaciones,
            Detalle = detalle,
            Vocales = vocales
        });
    }

    [HttpPost]
    [Authorize(Policy = SystemPermissions.PartidosGestionar)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Sustituir(SustituirVocalViewModel model, CancellationToken cancellationToken = default)
    {
        var detalle = await _service.GetDetalleAsync(model.PartidoId, cancellationToken);
        var vocales = (await _service.GetVocalesDisponiblesAsync(cancellationToken))
            .Where(v => v.Id != detalle?.VocalId)
            .ToList();
        model.Detalle = detalle;
        model.Vocales = vocales;

        if (detalle is null)
        {
            TempData["ErrorMessage"] = "El partido solicitado no existe.";
            return RedirectToAction(nameof(Index));
        }

        if (!ModelState.IsValid)
            return View(model);

        var result = await _service.SustituirAsync(
            new GuardarDesignacionDto
            {
                PartidoId = model.PartidoId,
                EquipoResponsableId = model.EquipoResponsableId,
                VocalId = model.VocalId,
                Observaciones = model.Observaciones,
                MotivoSustitucion = model.MotivoSustitucion
            },
            cancellationToken);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, error);
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    [Authorize(Policy = SystemPermissions.PartidosConsultar)]
    public async Task<IActionResult> Detalle(long partidoId, CancellationToken cancellationToken = default)
    {
        if (partidoId <= 0)
            return BadRequest();

        var detalle = await _service.GetDetalleAsync(partidoId, cancellationToken);
        if (detalle is null)
            return NotFound();

        return View(detalle);
    }
}
