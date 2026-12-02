using LigaArmenia.Application.DTOs.Common;
using LigaArmenia.Application.DTOs.Competencia;
using LigaArmenia.Application.Interfaces.Repositories;
using LigaArmenia.Application.Interfaces.Security;
using LigaArmenia.Domain.Constants;
using LigaArmenia.Domain.Rules;
using LigaArmenia.Web.Services;
using LigaArmenia.Web.ViewModels.Competencia;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LigaArmenia.Web.Controllers;

[Authorize]
public sealed class CompetenciaController(ICompetenciaRepository competencia, ICurrentUserService usuario,
    IAuthorizationService autorizacion) : Controller
{
    [HttpGet]
    [Authorize(Policy = SystemPermissions.PartidosConsultar)]
    public async Task<IActionResult> Index(short? categoriaId, short? etapa, CancellationToken ct)
    {
        var filtro = await FiltroAsync(categoriaId, etapa, ct);
        var puedeGestionar = await TienePermiso(SystemPermissions.PartidosGestionar);
        var equipos = puedeGestionar && filtro.Categoria is not null
            ? await competencia.EquiposAsync(filtro.Categoria.Id, ct)
            : [];
        return View(new CalendarioViewModel(filtro, await PartidosAsync(filtro, false, ct), equipos, puedeGestionar));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = SystemPermissions.PartidosGestionar)]
    public async Task<IActionResult> Generar(GenerarCalendarioViewModel entrada, CancellationToken ct)
    {
        if (usuario.UserId is not long usuarioId)
            return Forbid();

        var resultado = !ModelState.IsValid || entrada.PrimerSabado is not { } fecha
            ? OperationResult.Fail("Completa la categoría, la etapa y un sábado inicial válido.")
            : await competencia.GenerarAsync(new GenerarCalendario(entrada.CategoriaId, entrada.Etapa, fecha,
                entrada.Equipos, entrada.Grupo, entrada.Fase), usuarioId, ct);

        TempData[resultado.Succeeded ? "SuccessMessage" : "ErrorMessage"] = resultado.Message;
        return RedirectToAction(nameof(Index), new { entrada.CategoriaId, entrada.Etapa });
    }

    [HttpGet]
    [Authorize(Policy = SystemPermissions.PartidosConsultar)]
    public async Task<IActionResult> Editar(long id, CancellationToken ct)
    {
        var partido = await competencia.PartidoAsync(id, ct);
        if (partido is null)
            return NotFound();

        var model = new EditarPartidoViewModel
        {
            Fecha = partido.Fecha, HorarioId = partido.Turno?.Id ?? 0,
            LocalId = partido.LocalId, VisitanteId = partido.VisitanteId
        };
        await CargarPartidoAsync(model, partido, await TienePermiso(SystemPermissions.PartidosGestionar), ct);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = SystemPermissions.PartidosGestionar)]
    public async Task<IActionResult> Editar(long id, EditarPartidoViewModel model, CancellationToken ct)
    {
        if (usuario.UserId is not long usuarioId)
            return Forbid();
        var partido = await competencia.PartidoAsync(id, ct);
        if (partido is null)
            return NotFound();

        if (ModelState.IsValid && model.Fecha is { } fecha)
        {
            var resultado = await competencia.EditarAsync(new EditarPartido(id, fecha, model.HorarioId,
                model.LocalId, model.VisitanteId, model.Motivo), usuarioId, ct);
            if (resultado.Succeeded)
            {
                TempData["SuccessMessage"] = resultado.Message;
                return RedirectToAction(nameof(Editar), new { id });
            }
            ModelState.AddModelError(string.Empty, resultado.Message ?? "No se pudo modificar el partido.");
        }

        await CargarPartidoAsync(model, partido, true, ct);
        return View(model);
    }

    [HttpGet]
    [Authorize(Policy = SystemPermissions.PosicionesConsultar)]
    public async Task<IActionResult> Posiciones(short? categoriaId, short? etapa, CancellationToken ct) =>
        View(await PosicionesAsync(categoriaId, etapa, false, ct));

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Publico(short? categoriaId, short? etapa, CancellationToken ct) =>
        View("Posiciones", await PosicionesAsync(categoriaId, etapa, true, ct));

    [HttpGet]
    [Authorize(Policy = SystemPermissions.ReportesConsultar)]
    public async Task<IActionResult> Reportes(short? categoriaId, short? etapa, CancellationToken ct)
    {
        var filtro = await FiltroAsync(categoriaId, etapa, ct);
        var verVocalias = await TienePermiso(SystemPermissions.VocaliasConsultar);
        return View(new ReportesViewModel(filtro, await TienePermiso(SystemPermissions.SancionesConsultar), verVocalias,
            verVocalias ? (await PartidosAsync(filtro, false, ct)).Where(p => p.TieneVocalia).ToList() : []));
    }

    [HttpGet]
    [Authorize(Policy = SystemPermissions.ReportesConsultar)]
    public async Task<IActionResult> Imprimir(short? categoriaId, short? etapa, string tipo, CancellationToken ct)
    {
        if (tipo is not ("programacion" or "resultados"))
            return NotFound();

        var filtro = await FiltroAsync(categoriaId, etapa, ct);
        var partidos = await PartidosAsync(filtro, true, ct);
        var resultados = tipo == "resultados";
        var estado = resultados ? VocaliaMovilReglas.PartidoAprobado : VocaliaMovilReglas.PartidoProgramado;
        var titulo = resultados ? "Resultados oficiales" : "Programación de partidos";
        return View(new ReportePartidosViewModel(titulo, filtro, partidos.Where(p => p.Estado == estado).ToList(), resultados));
    }

    [HttpGet]
    [Authorize(Policy = SystemPermissions.ReportesConsultar)]
    [Authorize(Policy = SystemPermissions.SancionesConsultar)]
    public async Task<IActionResult> ImprimirSanciones(string? estado, CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(estado) && !SancionEstados.Valores.Contains(estado))
            return BadRequest();
        Response.Headers.CacheControl = "no-store";
        ViewData["Estado"] = estado;
        return View(await competencia.SancionesAsync(string.IsNullOrEmpty(estado) ? null : estado, ct));
    }

    [HttpGet]
    [Authorize(Policy = SystemPermissions.ReportesConsultar)]
    [Authorize(Policy = SystemPermissions.VocaliasConsultar)]
    public async Task<IActionResult> VocaliaPdf(long id, CancellationToken ct)
    {
        var vocalia = await competencia.VocaliaAsync(id, ct);
        if (vocalia is null)
        {
            TempData["ErrorMessage"] = "Este partido todavía no tiene una vocalía registrada.";
            var partido = await competencia.PartidoAsync(id, ct);
            return partido is null ? NotFound() : RedirectToAction(nameof(Reportes),
                new { partido.CategoriaId, partido.Etapa });
        }

        Response.Headers.CacheControl = "no-store";
        return File(VocaliaPdfDocument.Generar(vocalia), "application/pdf", $"vocalia-{id}.pdf");
    }

    private async Task<PosicionesViewModel> PosicionesAsync(short? categoriaId, short? etapa, bool publico, CancellationToken ct)
    {
        var filtro = await FiltroAsync(categoriaId, etapa, ct);
        var posiciones = filtro.Categoria is { } categoria && filtro.Etapa is { } fase
            ? await competencia.PosicionesAsync(categoria.Id, fase.Numero, ct)
            : [];
        var goleadores = filtro.Categoria is { } campeonato
            ? await competencia.GoleadoresAsync(campeonato.Id, ct)
            : [];
        return new PosicionesViewModel(filtro, posiciones, goleadores, await PartidosAsync(filtro, true, ct), publico);
    }

    private async Task<FiltroCompetencia> FiltroAsync(short? categoriaId, short? etapa, CancellationToken ct)
    {
        var categorias = await competencia.CategoriasAsync(ct);
        var categoria = categorias.FirstOrDefault(c => c.Id == categoriaId)
            ?? categorias.FirstOrDefault(c => c.Serie == 'A')
            ?? categorias.FirstOrDefault();
        if (categoria is null)
            return new FiltroCompetencia(categorias, null, null);

        if (categoria.Etapas.Count == 0)
            categoria = categoria with { Etapas = [new(1, "Etapa 1", CalendarioReglas.TodosContraTodos)] };
        var fase = categoria.Etapas.FirstOrDefault(e => e.Numero == etapa) ?? categoria.Etapas[0];
        return new FiltroCompetencia(categorias, categoria, fase);
    }

    private Task<IReadOnlyList<PartidoCompetencia>> PartidosAsync(FiltroCompetencia filtro, bool publico, CancellationToken ct) =>
        filtro.Categoria is { } categoria && filtro.Etapa is { } etapa
            ? competencia.PartidosAsync(categoria.Id, etapa.Numero, publico, ct)
            : Task.FromResult<IReadOnlyList<PartidoCompetencia>>([]);

    private async Task CargarPartidoAsync(EditarPartidoViewModel model, PartidoCompetencia partido, bool gestionar, CancellationToken ct)
    {
        model.Partido = partido;
        model.PuedeGestionar = gestionar && partido.Editable;
        model.Historial = await competencia.HistorialAsync(partido.Id, ct);
        if (!model.PuedeGestionar)
            return;

        model.Turnos = await competencia.TurnosAsync(ct);
        if (partido.EquiposEditables)
        {
            var equipos = (await competencia.EquiposAsync(partido.CategoriaId, ct)).ToList();
            if (equipos.All(e => e.Id != partido.LocalId))
                equipos.Add(new(partido.LocalId, partido.Local));
            if (equipos.All(e => e.Id != partido.VisitanteId))
                equipos.Add(new(partido.VisitanteId, partido.Visitante));
            model.Equipos = equipos;
        }
    }

    private async Task<bool> TienePermiso(string permiso) => (await autorizacion.AuthorizeAsync(User, permiso)).Succeeded;
}
