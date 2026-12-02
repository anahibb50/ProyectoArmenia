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
        short? categoriaId,
        string? serie,
        string? estadoDesignacion,
        int page = 1,
        CancellationToken cancellationToken = default)
    {
        var result = await _service.SearchPagedAsync(
            new DesignacionFilterDto
            {
                Fecha = fecha,
                CategoriaId = categoriaId,
                Serie = serie,
                EstadoDesignacion = estadoDesignacion,
                Page = page,
                PageSize = 20
            },
            cancellationToken);

        var categorias = await _service.GetCategoriasAsync(cancellationToken);

        return View(new DesignacionIndexViewModel
        {
            Fecha = fecha,
            CategoriaId = categoriaId,
            Serie = serie,
            EstadoDesignacion = estadoDesignacion,
            Page = result.Page,
            PageSize = result.PageSize,
            TotalFiltered = result.TotalFiltered,
            TotalPages = result.TotalPages,
            TotalSinDesignar = result.TotalSinDesignar,
            TotalDesignados = result.TotalDesignados,
            TotalSustituidos = result.TotalSustituidos,
            Items = result.Items,
            Categorias = categorias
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

        var vocales = await _service.GetVocalesDisponiblesAsync(cancellationToken);
        return View(new DesignarVocalViewModel
        {
            PartidoId = partidoId,
            EquipoResponsableId = detalle.EquipoResponsableId ?? detalle.EquipoLocalId,
            Observaciones = detalle.Observaciones,
            Detalle = detalle,
            Vocales = vocales
        });
    }

    [HttpPost]
    [Authorize(Policy = SystemPermissions.PartidosGestionar)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Designar(DesignarVocalViewModel model, CancellationToken cancellationToken = default)
    {
        var detalle = await _service.GetDetalleAsync(model.PartidoId, cancellationToken);
        var vocales = await _service.GetVocalesDisponiblesAsync(cancellationToken);
        model.Detalle = detalle;
        model.Vocales = vocales;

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
