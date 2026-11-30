using LigaArmenia.Application.DTOs.Competencia;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace LigaArmenia.Web.Services;

public static class VocaliaPdfDocument
{
    private const int JugadoresPorCara = 17;
    private const int EventosPorCara = 7;
    private const int LimiteNombre = 42;
    private const int LimiteEvento = 98;
    private const int LimiteInforme = 130;
    private const string Vacio = "—";

    public static byte[] Generar(VocaliaImprimible vocalia)
    {
        var partido = vocalia.Partido;
        var eventos = vocalia.Eventos.Select(TextoEvento).ToList();
        var anexoAlineaciones = RequiereAnexo(vocalia.Local) || RequiereAnexo(vocalia.Visitante);
        var anexoEventos = eventos.Count > EventosPorCara || eventos.Any(e => e.Length > LimiteEvento);
        var anexoInformes = vocalia.Informes.Any(i => Normalizar(i.Texto).Length > LimiteInforme);
        var tieneAnexo = anexoAlineaciones || anexoEventos || anexoInformes;

        return Document.Create(documento =>
        {
            documento.Page(pagina =>
            {
                Configurar(pagina, vocalia, "Anverso · Partido y alineaciones");
                pagina.Content().Column(columna =>
                {
                    columna.Spacing(10);
                    columna.Item().Text($"{Resumen(partido.Local, 72)} – {Resumen(partido.Visitante, 72)}")
                        .FontSize(17).Bold();
                    columna.Item().Text($"{vocalia.Categoria} · Etapa {partido.Etapa} · {partido.Fase.Replace('_', ' ')}"
                        + (partido.Grupo is { } grupo ? $" · Grupo {grupo}" : ""));
                    columna.Item().Text($"Fecha: {partido.Fecha:dd/MM/yyyy}    Horario: {partido.Turno?.Nombre ?? Vacio}");
                    columna.Item().Text($"Vocal: {Resumen(vocalia.Vocal, 80)}    Equipo responsable: {Resumen(vocalia.EquipoResponsable, 72)}");
                    columna.Item().Text($"Árbitro principal: {Resumen(vocalia.ArbitroPrincipal, 90)}");
                    columna.Item().Text($"Asistentes: {Resumen(vocalia.ArbitroLinea1, 75)} / {Resumen(vocalia.ArbitroLinea2, 75)}");
                    columna.Item().Text($"Marcador en cancha: {Marcador(vocalia.GolesLocalCancha, vocalia.GolesVisitanteCancha)}"
                        + $"     Marcador oficial: {Marcador(partido.GolesLocal, partido.GolesVisitante)}").Bold();
                    columna.Item().Row(fila =>
                    {
                        fila.Spacing(14);
                        fila.RelativeItem().Element(c => Alineacion(c, partido.Local, vocalia.Local, true));
                        fila.RelativeItem().Element(c => Alineacion(c, partido.Visitante, vocalia.Visitante, true));
                    });
                    if (anexoAlineaciones)
                        columna.Item().Text("Las nóminas completas se incluyen en el anexo.").Italic();
                });
                pagina.Footer().AlignRight().Text("Cara 1 de 2");
            });
            documento.Page(pagina =>
            {
                Configurar(pagina, vocalia, "Reverso · Eventos, informes y firmas");
                pagina.Content().Column(columna =>
                {
                    columna.Spacing(6);
                    columna.Item().Text($"{Resumen(partido.Local, 72)} – {Resumen(partido.Visitante, 72)}").FontSize(14).Bold();
                    columna.Item().PaddingTop(4).Text("Eventos del partido").Bold();
                    if (eventos.Count == 0)
                        columna.Item().Text("Sin eventos registrados.");
                    foreach (var evento in eventos.Take(EventosPorCara))
                        columna.Item().Text(Resumen(evento, LimiteEvento));
                    columna.Item().PaddingTop(8).Text("Informes y observaciones").Bold();
                    foreach (var (titulo, texto) in vocalia.Informes)
                    {
                        columna.Item().Column(seccion =>
                        {
                            seccion.Item().Text(titulo).SemiBold();
                            seccion.Item().Text(Resumen(texto, LimiteInforme));
                        });
                    }
                    if (tieneAnexo)
                        columna.Item().PaddingTop(5).Text("Los detalles que exceden el espacio se incluyen en el anexo.").Italic();
                });
                pagina.Footer().Column(columna =>
                {
                    columna.Spacing(17);
                    columna.Item().Row(fila =>
                    {
                        fila.Spacing(24);
                        fila.RelativeItem().Element(c => Firma(c, "Capitán local"));
                        fila.RelativeItem().Element(c => Firma(c, "Capitán visitante"));
                    });
                    columna.Item().Row(fila =>
                    {
                        fila.Spacing(24);
                        fila.RelativeItem().Element(c => Firma(c, "Árbitro"));
                        fila.RelativeItem().Element(c => Firma(c, "Vocal"));
                    });
                    columna.Item().AlignRight().Text("Cara 2 de 2");
                });
            });
            if (tieneAnexo)
            {
                documento.Page(pagina =>
                {
                    Configurar(pagina, vocalia, "Anexo · Detalle de la vocalía");
                    pagina.Content().Column(columna =>
                    {
                        columna.Spacing(8);
                        if (anexoAlineaciones)
                        {
                            columna.Item().Element(c => Alineacion(c, partido.Local, vocalia.Local, false));
                            columna.Item().Element(c => Alineacion(c, partido.Visitante, vocalia.Visitante, false));
                        }
                        if (anexoEventos)
                        {
                            columna.Item().Text("Eventos del partido").Bold();
                            foreach (var evento in eventos)
                                columna.Item().Text(evento);
                        }
                        if (anexoInformes)
                        {
                            foreach (var (titulo, texto) in vocalia.Informes.Where(i => Normalizar(i.Texto).Length > LimiteInforme))
                            {
                                columna.Item().Text(titulo).Bold();
                                columna.Item().Text(texto);
                            }
                        }
                    });
                    pagina.Footer().AlignRight().Text(texto =>
                    {
                        texto.Span("Página ");
                        texto.CurrentPageNumber();
                    });
                });
            }
        }).GeneratePdf();
    }

    private static void Configurar(PageDescriptor pagina, VocaliaImprimible vocalia, string subtitulo)
    {
        pagina.Size(PageSizes.A4);
        pagina.Margin(36);
        pagina.DefaultTextStyle(x => x.FontSize(10));
        pagina.Header().PaddingBottom(13).BorderBottom(1).PaddingBottom(8).Column(columna =>
        {
            columna.Item().Text("Liga Barrial La Armenia").FontSize(18).Bold();
            columna.Item().Text($"Vocalía n.º {vocalia.Id} · {vocalia.Estado.Replace('_', ' ')}").FontSize(11);
            columna.Item().Text(subtitulo).FontSize(11).SemiBold();
        });
    }

    private static void Alineacion(IContainer contenedor, string equipo, IReadOnlyList<AlineacionImprimible> jugadores,
        bool anverso)
    {
        contenedor.Column(columna =>
        {
            columna.Spacing(2);
            columna.Item().Text(anverso ? Resumen(equipo, LimiteNombre) : equipo).SemiBold();
            columna.Item().Table(tabla =>
            {
                tabla.ColumnsDefinition(columnas =>
                {
                    columnas.ConstantColumn(25);
                    columnas.RelativeColumn();
                    columnas.ConstantColumn(54);
                });
                tabla.Header(cabecera =>
                {
                    cabecera.Cell().Element(CeldaCabecera).Text("N.º");
                    cabecera.Cell().Element(CeldaCabecera).Text("Jugador");
                    cabecera.Cell().Element(CeldaCabecera).Text("Condición");
                });
                var seleccion = anverso ? jugadores.Take(JugadoresPorCara) : jugadores;
                foreach (var jugador in seleccion)
                {
                    tabla.Cell().Element(Celda).Text(jugador.Camiseta.ToString());
                    tabla.Cell().Element(Celda).Text(anverso ? Resumen(jugador.Nombre, LimiteNombre) : jugador.Nombre);
                    tabla.Cell().Element(Celda).Text((jugador.Titular ? "Titular" : "Suplente")
                        + (jugador.Capitan ? " · C" : ""));
                }
            });
            if (jugadores.Count == 0)
                columna.Item().Text("Sin alineación registrada.").Italic();
        });
    }

    private static IContainer Celda(IContainer c) => c.BorderBottom(0.5f).PaddingVertical(3).PaddingHorizontal(2);
    private static IContainer CeldaCabecera(IContainer c) => Celda(c).Background(Colors.Grey.Lighten3);

    private static void Firma(IContainer c, string cargo) =>
        c.PaddingTop(15).BorderTop(1).PaddingTop(4).AlignCenter().Text(cargo);

    private static bool RequiereAnexo(IReadOnlyList<AlineacionImprimible> jugadores) =>
        jugadores.Count > JugadoresPorCara || jugadores.Any(j => Normalizar(j.Nombre).Length > LimiteNombre);

    private static string Marcador(short? local, short? visitante) =>
        local.HasValue && visitante.HasValue ? $"{local} – {visitante}" : Vacio;

    private static string TextoEvento(EventoImprimible e)
    {
        var minuto = e.Minuto is short valor ? $"{valor}′" : "Sin minuto";
        return string.Join(" · ", new[] { minuto, e.Tipo.Replace('_', ' '), e.Equipo, e.Jugador,
            e.JugadorRelacionado, e.Motivo, e.Observaciones }.Where(s => !string.IsNullOrWhiteSpace(s)));
    }

    private static string Normalizar(string? valor) =>
        string.Join(' ', (valor ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string Resumen(string? valor, int limite)
    {
        var texto = Normalizar(valor);
        if (texto.Length == 0)
            return Vacio;
        if (texto.Length <= limite)
            return texto;
        var longitud = char.IsHighSurrogate(texto[limite - 1]) ? limite - 1 : limite;
        return texto[..longitud] + "…";
    }
}
