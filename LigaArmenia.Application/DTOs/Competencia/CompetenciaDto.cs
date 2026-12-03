namespace LigaArmenia.Application.DTOs.Competencia;

public sealed record EtapaCompetencia(short Numero, string Nombre, string Formato);
public sealed record CategoriaCompetencia(short Id, string Temporada, string Nombre, char? Serie,
    IReadOnlyList<EtapaCompetencia> Etapas);
public sealed record EquipoCompetencia(long Id, string Nombre);
public sealed record TurnoCompetencia(short Id, TimeOnly Inicio, TimeOnly Fin)
{
    public string Nombre => $"{Inicio:HH:mm} – {Fin:HH:mm}";
}

public sealed record PartidoCompetencia(long Id, short CategoriaId, short Etapa, string Fase, string? Grupo,
    DateOnly? Fecha, TurnoCompetencia? Turno, long LocalId, string Local, long VisitanteId, string Visitante,
    string Estado, short? GolesLocal, short? GolesVisitante, bool Editable, bool EquiposEditables, bool TieneVocalia,
    string Cancha);

public sealed record PosicionCompetencia(string Equipo, string Fase, string? Grupo, long Pj,
    long Pg, long Pe, long Pp, long Gf, long Gc, long Dg, long Pts);

public sealed record GoleadorCompetencia(string Equipo, string Jugador, int Goles);

public sealed record GenerarCalendario(short CategoriaId, short Etapa, DateOnly PrimerSabado,
    IReadOnlyList<long> Equipos, string? Grupo, string? Fase);

public sealed record EditarPartido(long Id, DateOnly Fecha, short HorarioId,
    long LocalId, long VisitanteId, string Motivo);

public sealed record CambioCompetencia(DateOnly? FechaAnterior, DateOnly? FechaNueva,
    TimeOnly? HoraAnterior, TimeOnly? HoraNueva, string Motivo, string? Usuario, DateTime RegistradoEn);

public sealed record SancionImprimible(string Jugador, string Estado, string Motivo, string? Articulo,
    int Impuestos, int Cumplidos);

public sealed record AlineacionImprimible(string Nombre, short Camiseta, bool Titular, bool Capitan);
public sealed record EventoImprimible(short? Minuto, string Tipo, string Equipo, string? Jugador,
    string? JugadorRelacionado, string? Motivo, string? Observaciones);

public sealed record VocaliaImprimible(long Id, PartidoCompetencia Partido, string Categoria,
    string? Vocal, string? EquipoResponsable, string? ArbitroPrincipal, string? ArbitroLinea1, string? ArbitroLinea2,
    short? GolesLocalCancha, short? GolesVisitanteCancha, string Estado,
    IReadOnlyList<AlineacionImprimible> Local, IReadOnlyList<AlineacionImprimible> Visitante,
    IReadOnlyList<EventoImprimible> Eventos, IReadOnlyList<(string Titulo, string? Texto)> Informes);
