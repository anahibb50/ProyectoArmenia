using System.Globalization;
using System.Text.RegularExpressions;
using LigaArmenia.Application.DTOs.Cargos;
using LigaArmenia.Application.Interfaces.Services;
using LigaArmenia.Domain.Constants;
using LigaArmenia.Web.ViewModels.Cargos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LigaArmenia.Web.Controllers;

[Authorize(Roles = SystemRoles.Administrador)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CargosController(ICargoService service) : Controller
{
    private static bool IntentarMonto(string? texto, out decimal monto)
    {
        monto = 0m;
        return texto is not null && Regex.IsMatch(texto, @"\A[0-9]{1,8}(?:[.,][0-9]{1,2})?\z") &&
            decimal.TryParse(texto.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out monto) &&
            CargoReglas.MontoValido(monto);
    }

    [HttpGet]
    public async Task<IActionResult> Index(long? partidoId, string? estado, int pagina = 1, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || partidoId is <= 0 || pagina is < 1 or > 10000 ||
            (estado is not null && estado is not ("" or CargoReglas.Propuesto or CargoReglas.Confirmado or CargoReglas.Anulado))) return BadRequest();
        var items = await service.ListAsync(partidoId, estado, pagina, ct);
        var actas = await service.ActasAsync(ct);
        if (items is null || actas is null) return Forbid();
        return View(new CargoIndexViewModel(items, actas, partidoId, estado, pagina));
    }

    [HttpGet]
    public async Task<IActionResult> Create(long? partidoId, CancellationToken ct)
    {
        if (!ModelState.IsValid || partidoId is <= 0) return BadRequest();
        var partidos = await service.PartidosAsync(ct);
        if (partidos is null) return Forbid();
        var opciones = partidoId.HasValue ? await service.OpcionesAsync(partidoId.Value, ct) : null;
        if (partidoId.HasValue && opciones is null) return NotFound();
        return View(new NuevoCargoViewModel { PartidoId = partidoId ?? 0, Partidos = partidos, Opciones = opciones });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfigurarArbitraje(long partidoId, string? costo, CancellationToken ct)
    {
        if (partidoId <= 0) return BadRequest();
        if (!ModelState.IsValid || !IntentarMonto(costo, out var monto))
        {
            TempData["ErrorMessage"] = "Ingrese un costo válido.";
            return RedirectToAction(nameof(Create), new { partidoId });
        }
        var result = await service.ConfigurarArbitrajeAsync(partidoId, monto, ct);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Create), new { partidoId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(NuevoCargoViewModel model, CancellationToken ct)
    {
        var partidos = await service.PartidosAsync(ct);
        if (partidos is null) return Forbid();
        if (model.PartidoId <= 0 || (ModelState.TryGetValue(nameof(model.PartidoId), out var idState) && idState.Errors.Count > 0))
        {
            TempData["ErrorMessage"] = "Seleccione un partido válido.";
            return RedirectToAction(nameof(Create));
        }
        var opciones = await service.OpcionesAsync(model.PartidoId, ct);
        if (opciones is null) return NotFound();
        if (ModelState.IsValid)
        {
            var result = await service.ProponerAsync(new NuevoCargoDto(model.PartidoId, model.EquipoId,
                model.Tipo, model.Concepto, null, model.EventoId), ct);
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = result.Message;
                return RedirectToAction(nameof(Index), new { partidoId = model.PartidoId });
            }
            foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error);
        }
        model.Partidos = partidos;
        model.Opciones = opciones;
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Detalle(long id, CancellationToken ct)
    {
        if (!ModelState.IsValid || id <= 0) return BadRequest();
        var detalle = await service.DetalleAsync(id, ct);
        if (detalle is null) return NotFound();
        return View(new PagoCargoViewModel { CargoId = id, Detalle = detalle });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Pagar(PagoCargoViewModel model, CancellationToken ct)
    {
        if (!IntentarMonto(model.Monto, out var monto))
            ModelState.AddModelError(nameof(model.Monto), "Ingrese un monto positivo, sin separadores de miles y con hasta dos decimales.");
        if (ModelState.IsValid)
        {
            var result = await service.PagarAsync(new NuevoPagoDto(model.CargoId, monto, model.Referencia), ct);
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = result.Message;
                return RedirectToAction(nameof(Detalle), new { id = model.CargoId });
            }
            foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error);
        }
        model.Detalle = await service.DetalleAsync(model.CargoId, ct);
        if (model.Detalle is null) return NotFound();
        return View(nameof(Detalle), model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Resolver(long id, string decision, long? reunionId, string? fundamento, CancellationToken ct)
    {
        if (!ModelState.IsValid || decision is not ("CONFIRMAR" or "ANULAR")) return BadRequest();
        var result = await service.ResolverAsync(id, decision == "CONFIRMAR", reunionId, fundamento, ct);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }
}
