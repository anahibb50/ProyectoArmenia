using LigaArmenia.Application.DTOs.Common;
using LigaArmenia.Application.DTOs.Designaciones;
using LigaArmenia.Application.Interfaces.Persistence;
using LigaArmenia.Application.Interfaces.Repositories;
using LigaArmenia.Application.Interfaces.Security;
using LigaArmenia.Application.Interfaces.Services;
using LigaArmenia.Application.Services;
using LigaArmenia.Domain.Entities;
using LigaArmenia.Domain.Rules;
using Moq;

namespace LigaArmenia.Application.Tests;

public sealed class DesignacionVocaliaServiceTests
{
    private const long PartidoId = 10;
    private const long LocalId = 100;
    private const long VisitanteId = 200;
    private const long VocalActualId = 1;
    private const long VocalNuevoId = 2;
    private const long ActorId = 99;

    private readonly Mock<IDesignacionVocaliaRepository> _repo = new();
    private readonly Mock<IVocalService> _vocalService = new();
    private readonly Mock<ITransactionRunner> _tx = new();
    private readonly Mock<ICurrentUserService> _currentUser = new();
    private readonly DesignacionVocaliaService _sut;

    public DesignacionVocaliaServiceTests()
    {
        _currentUser.SetupGet(x => x.UserId).Returns(ActorId);
        _tx.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task<OperationResult>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<OperationResult>> action, CancellationToken ct) => action(ct));

        _sut = new DesignacionVocaliaService(
            _repo.Object,
            _vocalService.Object,
            _tx.Object,
            _currentUser.Object);
    }

    [Fact]
    public async Task Designar_sin_designacion_previa_crea_fila_y_registra_auditoria()
    {
        SetupPartidoSinDesignacion();
        SetupDetalleModificable(vocalId: null);
        SetupDiaDondeResponsableEs(400);
        SetupVocalActivo(VocalNuevoId, "Nuevo Vocal", 400);

        DesignacionesVocalium? creada = null;
        _repo.Setup(r => r.AddDesignacionAsync(It.IsAny<DesignacionesVocalium>(), It.IsAny<CancellationToken>()))
            .Callback<DesignacionesVocalium, CancellationToken>((d, _) => creada = d)
            .Returns(Task.CompletedTask);
        _repo.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var result = await _sut.DesignarAsync(new GuardarDesignacionDto
        {
            PartidoId = PartidoId,
            EquipoResponsableId = 400,
            VocalId = VocalNuevoId,
            Observaciones = "Jornada 1"
        });

        Assert.True(result.Succeeded, result.Message);
        Assert.NotNull(creada);
        Assert.Equal(PartidoId, creada!.PartidoId);
        Assert.Equal(400, creada.EquipoResponsableId);
        Assert.Equal(VocalNuevoId, creada.VocalId);
        Assert.Equal(ActorId, creada.CreadoPor);
        Assert.Equal(ActorId, creada.ActualizadoPor);
        Assert.Equal("Jornada 1", creada.Observaciones);
        _repo.Verify(r => r.AddCambioAsync(It.IsAny<CambiosDesignacionVocal>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Designar_rechaza_duplicado_cuando_ya_hay_vocal()
    {
        SetupPartidoConDesignacion(VocalActualId, LocalId);
        SetupDetalleModificable(vocalId: VocalActualId);
        SetupVocalActivo(VocalNuevoId, "Otro");

        var result = await _sut.DesignarAsync(new GuardarDesignacionDto
        {
            PartidoId = PartidoId,
            EquipoResponsableId = LocalId,
            VocalId = VocalNuevoId
        });

        Assert.False(result.Succeeded);
        Assert.Contains("sustitución", result.Message!, StringComparison.OrdinalIgnoreCase);
        _repo.Verify(r => r.AddDesignacionAsync(It.IsAny<DesignacionesVocalium>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Sustituir_actualiza_vocal_y_escribe_historial_con_actor_y_fecha()
    {
        var existing = SetupPartidoConDesignacion(VocalActualId, LocalId);
        SetupDetalleModificable(vocalId: VocalActualId);
        SetupVocalActivo(VocalNuevoId, "Sustituto");

        CambiosDesignacionVocal? cambio = null;
        _repo.Setup(r => r.AddCambioAsync(It.IsAny<CambiosDesignacionVocal>(), It.IsAny<CancellationToken>()))
            .Callback<CambiosDesignacionVocal, CancellationToken>((c, _) => cambio = c)
            .Returns(Task.CompletedTask);
        _repo.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var before = DateTime.UtcNow.AddSeconds(-2);
        var result = await _sut.SustituirAsync(new GuardarDesignacionDto
        {
            PartidoId = PartidoId,
            EquipoResponsableId = VisitanteId,
            VocalId = VocalNuevoId,
            MotivoSustitucion = "Sustitución semanal",
            Observaciones = "Cambio de turno"
        });
        var after = DateTime.UtcNow.AddSeconds(2);

        Assert.True(result.Succeeded);
        Assert.Equal(VocalNuevoId, existing.VocalId);
        Assert.Equal(VisitanteId, existing.EquipoResponsableId);
        Assert.Equal(ActorId, existing.ActualizadoPor);
        Assert.Equal("Cambio de turno", existing.Observaciones);

        Assert.NotNull(cambio);
        Assert.Equal(PartidoId, cambio!.PartidoId);
        Assert.Equal(VocalActualId, cambio.VocalAnteriorId);
        Assert.Equal(VocalNuevoId, cambio.VocalNuevoId);
        Assert.Equal(LocalId, cambio.EquipoAnteriorId);
        Assert.Equal(VisitanteId, cambio.EquipoNuevoId);
        Assert.Equal("Sustitución semanal", cambio.Motivo);
        Assert.Equal(ActorId, cambio.CambiadoPor);
        Assert.Equal(ActorId, cambio.CreadoPor);
        Assert.InRange(cambio.RegistradoEn, before, after);
    }

    [Fact]
    public async Task Designar_rechaza_equipo_que_no_participa()
    {
        SetupPartidoSinDesignacion();
        SetupDetalleModificable(vocalId: null);
        SetupDiaDondeResponsableEs(400);
        SetupVocalActivo(VocalNuevoId, "Vocal", 400);

        var result = await _sut.DesignarAsync(new GuardarDesignacionDto
        {
            PartidoId = PartidoId,
            EquipoResponsableId = 999,
            VocalId = VocalNuevoId
        });

        Assert.False(result.Succeeded);
        Assert.Contains("siguiente encuentro", result.Message!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Designar_rechaza_vocal_inactivo()
    {
        SetupPartidoSinDesignacion();
        SetupDetalleModificable(vocalId: null);
        _repo.Setup(r => r.GetVocalActivoAsync(VocalNuevoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Vocale?)null);

        var result = await _sut.DesignarAsync(new GuardarDesignacionDto
        {
            PartidoId = PartidoId,
            EquipoResponsableId = LocalId,
            VocalId = VocalNuevoId
        });

        Assert.False(result.Succeeded);
        Assert.Contains("inactivo", result.Message!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Sustituir_rechaza_cuando_partido_o_vocalia_bloqueados()
    {
        SetupPartidoConDesignacion(VocalActualId, LocalId);
        _repo.Setup(r => r.GetDetalleAsync(PartidoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DesignacionDetalleDto
            {
                PartidoId = PartidoId,
                EquipoLocalId = LocalId,
                EquipoVisitanteId = VisitanteId,
                VocalId = VocalActualId,
                PuedeModificarse = false,
                MotivoBloqueo = "La vocalía del encuentro ya fue aprobada. No se modifica la designación para preservar el historial."
            });

        var result = await _sut.SustituirAsync(new GuardarDesignacionDto
        {
            PartidoId = PartidoId,
            EquipoResponsableId = LocalId,
            VocalId = VocalNuevoId,
            MotivoSustitucion = "Intento bloqueado"
        });

        Assert.False(result.Succeeded);
        Assert.Contains("aprobada", result.Message!, StringComparison.OrdinalIgnoreCase);
        _repo.Verify(r => r.AddCambioAsync(It.IsAny<CambiosDesignacionVocal>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Designar_funciona_sin_registro_en_vocalias()
    {
        SetupPartidoSinDesignacion();
        SetupDetalleModificable(vocalId: null);
        SetupDiaDondeResponsableEs(400);
        SetupVocalActivo(VocalNuevoId, "Vocal sin acta", 400);
        _repo.Setup(r => r.AddDesignacionAsync(It.IsAny<DesignacionesVocalium>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _repo.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var result = await _sut.DesignarAsync(new GuardarDesignacionDto
        {
            PartidoId = PartidoId,
            EquipoResponsableId = 400,
            VocalId = VocalNuevoId
        });

        Assert.True(result.Succeeded);
        _repo.Verify(r => r.AddDesignacionAsync(It.IsAny<DesignacionesVocalium>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Sustituir_exige_motivo()
    {
        SetupPartidoConDesignacion(VocalActualId, LocalId);
        SetupDetalleModificable(vocalId: VocalActualId);
        SetupVocalActivo(VocalNuevoId, "Sustituto");

        var result = await _sut.SustituirAsync(new GuardarDesignacionDto
        {
            PartidoId = PartidoId,
            EquipoResponsableId = LocalId,
            VocalId = VocalNuevoId,
            MotivoSustitucion = "   "
        });

        Assert.False(result.Succeeded);
        Assert.Contains("motivo", result.Message!, StringComparison.OrdinalIgnoreCase);
    }

    private void SetupPartidoSinDesignacion()
    {
        var partido = new Partido
        {
            Id = PartidoId,
            EquipoLocalId = LocalId,
            EquipoVisitanteId = VisitanteId,
            Fecha = new DateOnly(2026, 12, 5),
            Estado = "PROGRAMADO",
            DesignacionesVocalium = null,
            Vocalias = null
        };

        _repo.Setup(r => r.GetPartidoForUpdateAsync(PartidoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(partido);
        _repo.Setup(r => r.GetByPartidoIdAsync(PartidoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((DesignacionesVocalium?)null);
    }

    private DesignacionesVocalium SetupPartidoConDesignacion(long vocalId, long equipoId)
    {
        var designacion = new DesignacionesVocalium
        {
            Id = 55,
            PartidoId = PartidoId,
            VocalId = vocalId,
            EquipoResponsableId = equipoId,
            Observaciones = "Original"
        };

        var partido = new Partido
        {
            Id = PartidoId,
            EquipoLocalId = LocalId,
            EquipoVisitanteId = VisitanteId,
            Estado = "PROGRAMADO",
            DesignacionesVocalium = designacion
        };

        _repo.Setup(r => r.GetPartidoForUpdateAsync(PartidoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(partido);
        _repo.Setup(r => r.GetByPartidoIdAsync(PartidoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(designacion);

        return designacion;
    }

    private void SetupDetalleModificable(long? vocalId)
    {
        _repo.Setup(r => r.GetDetalleAsync(PartidoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DesignacionDetalleDto
            {
                PartidoId = PartidoId,
                EquipoLocalId = LocalId,
                EquipoVisitanteId = VisitanteId,
                EquipoLocalNombre = "BOYS",
                EquipoVisitanteNombre = "GIRLS",
                VocalId = vocalId,
                PuedeModificarse = true
            });
    }

    private void SetupVocalActivo(long id, string nombres, long? equipoId = null)
    {
        _repo.Setup(r => r.GetVocalActivoAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Vocale { Id = id, Nombres = nombres, Activo = true, EquipoId = equipoId });
    }

    private void SetupDiaDondeResponsableEs(long equipoResponsableId)
    {
        _repo.Setup(r => r.GetPartidosDelDiaAsync(
                new DateOnly(2026, 12, 5),
                null,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<PartidoVocaliaDia>
            {
                new(
                    PartidoId,
                    "SENIOR_A",
                    new TimeOnly(8, 0),
                    LocalId,
                    "Local",
                    VisitanteId,
                    "Visitante",
                    false,
                    true),
                new(
                    PartidoId + 1,
                    "SENIOR_B",
                    new TimeOnly(10, 0),
                    300,
                    "Otro",
                    equipoResponsableId,
                    "Responsable",
                    false,
                    true)
            });
    }
}
