# API Móvil de Gestión de Vocalías — Liga Deportiva Barrial La Armenia

Documentación técnica de los endpoints REST implementados en el proyecto monolítico `.NET 9` (`LigaArmenia.Web`) para ser consumidos por la aplicación móvil Android (Offline-First con Room, Retrofit y WorkManager).

> **Nota de seguridad:** Todos los ejemplos de este documento utilizan exclusivamente datos ficticios. Ningún endpoint expone contraseñas, cédulas (`documento`) ni fechas de nacimiento de jugadores.

---

## 1. Autenticación y autorización

- **Esquema:** `Bearer` JWT (`Authorization: Bearer <accessToken>`).
- **Roles habilitados para la app móvil:** `VOCAL` (con perfil activo en `ldbla.vocales`) y `ADMINISTRADOR`.
- **Validación en servidor:** En cada petición se valida la firma, expiración, estado activo de la cuenta, permisos RBAC y asignación al partido (`ldbla.designaciones_vocalia`).
- **Secretos requeridos en backend (User Secrets / variables de entorno):**
  - `Jwt:Key` (>= 32 caracteres), `Jwt:Issuer`, `Jwt:Audience`, `Jwt:ExpirationMinutes`.
  - `QrToken:SecretKey` (>= 32 caracteres) para generación determinista de tokens QR (`HMAC-SHA256`).

### 1.1. `POST /api/auth/login`
- **Acceso:** Público (`AllowAnonymous`, con rate limiting).
- **Request:**
```json
{
  "correo": "vocal.demo@ejemplo.org",
  "password": "PasswordDemo#2026"
}
```
- **Response `200 OK`:**
```json
{
  "accessToken": "eyJhbGciOiJIUzI1NiIs...",
  "tokenType": "Bearer",
  "expiresAtUtc": "2026-11-29T21:00:00Z",
  "usuario": {
    "id": 10,
    "nombres": "Ana Vocal",
    "correo": "vocal.demo@ejemplo.org",
    "activo": true,
    "vocalId": 3,
    "roles": ["VOCAL"],
    "permisos": ["partidos.consultar", "vocalias.consultar", "vocalias.registrar"]
  }
}
```
- **Errores:** `401 Unauthorized`, `403 Forbidden` (rol web no autorizado en móvil), `429 Too Many Requests`, `503 Service Unavailable`.

### 1.2. `GET /api/auth/me`
- **Acceso:** JWT Bearer.
- **Response `200 OK`:** Objeto `UserProfileApiDto` con el perfil vigente del usuario autenticado.

---

## 2. Consulta de partidos asignados

### `GET /api/movil/partidos`
- **Autenticación:** JWT Bearer.
- **Permiso:** `partidos.consultar`.
- **Aislamiento:** Un usuario `VOCAL` solo recibe los partidos donde `designaciones_vocalia.vocal_id` coincide con su `vocalId`. Un `ADMINISTRADOR` recibe todos los partidos con designación.
- **Query params opcionales:**
  - `fecha` (`YYYY-MM-DD`): filtra por fecha programada.
  - `incluirCerrados` (`bool`, default `false`): si es `false` oculta partidos cerrados/aprobados.

- **Response `200 OK`:**
```json
{
  "generadoEnUtc": "2026-11-29T19:50:00Z",
  "partidos": [
    {
      "partidoId": 105,
      "temporadaId": 1,
      "campeonato": "2026-2027",
      "categoriaId": 1,
      "categoriaCodigo": "SENIOR_A",
      "categoriaNombre": "Sénior A",
      "disciplina": "SENIOR",
      "serie": "A",
      "etapa": 1,
      "etapaNombre": "Etapa 1",
      "fase": "REGULAR",
      "grupoFase": null,
      "fechaProgramada": "2026-11-29",
      "horaInicio": "10:00:00",
      "horaFin": "11:45:00",
      "equipoLocal": { "id": 12, "nombre": "Club Deportivo Ejemplo A" },
      "equipoVisitante": { "id": 18, "nombre": "Club Deportivo Ejemplo B" },
      "equipoResponsableVocalia": { "id": 25, "nombre": "Club Deportivo Ejemplo C" },
      "vocalDesignado": { "vocalId": 3, "nombres": "Ana Vocal" },
      "arbitroPrincipal": null,
      "estadoPartido": "PROGRAMADO",
      "vocaliaId": null,
      "estadoVocalia": null,
      "versionVocalia": null
    }
  ]
}
```
- **Errores:** `401 Unauthorized`, `403 Forbidden`.

---

## 3. Precarga de información para vocalía offline

### `GET /api/movil/partidos/{id}/precarga`
- **Autenticación:** JWT Bearer.
- **Permiso:** `partidos.consultar` + asignación al partido (`VocaliaAssignmentRequirement`).
- **Descripción:** Retorna en un solo JSON toda la información necesaria para trabajar sin conexión en Room, incluyendo tokens QR opacos (`LDBLA-J1-...`) generados con `HMAC-SHA256` sin exponer cédulas ni fechas de nacimiento.

- **Response `200 OK` (resumida con datos ficticios):**
```json
{
  "generadoEnUtc": "2026-11-29T19:55:00Z",
  "versionPrecarga": "v1-9a8b7c6d5e4f3a2b",
  "partido": {
    "partidoId": 105,
    "temporadaId": 1,
    "campeonato": "2026-2027",
    "categoriaId": 1,
    "categoriaCodigo": "SENIOR_A",
    "categoriaNombre": "Sénior A",
    "disciplina": "SENIOR",
    "serie": "A",
    "etapa": 1,
    "etapaNombre": "Etapa 1",
    "etapaFormato": "TODOS_CONTRA_TODOS",
    "fase": "REGULAR",
    "grupoFase": null,
    "fechaProgramada": "2026-11-29",
    "horaInicio": "10:00:00",
    "horaFin": "11:45:00",
    "estadoPartido": "PROGRAMADO",
    "equipoResponsableVocalia": { "id": 25, "nombre": "Club Deportivo Ejemplo C" },
    "vocalDesignado": { "vocalId": 3, "nombres": "Ana Vocal" },
    "arbitros": {
      "principal": null,
      "linea1": null,
      "linea2": null
    }
  },
  "vocaliaExistente": null,
  "equipoLocal": {
    "id": 12,
    "nombre": "Club Deportivo Ejemplo A",
    "jugadores": [
      {
        "jugadorEquipoId": 401,
        "jugadorId": 88,
        "nombres": "Juan Pérez",
        "codigoQr": "LDBLA-J1-a8F3k2Lm9PqR4sT6uVwXyZ",
        "ultimoNumeroCamiseta": 10,
        "estadoInscripcion": "ACTIVA",
        "consideradoJuvenil": false,
        "habilitadoNomina": true,
        "habilitadoParaPartido": true,
        "motivosInhabilitacion": [],
        "sancionesVigentes": []
      }
    ]
  },
  "equipoVisitante": {
    "id": 18,
    "nombre": "Club Deportivo Ejemplo B",
    "jugadores": []
  },
  "catalogos": {
    "estadosVocaliaRevision": [
      "BORRADOR",
      "PENDIENTE_REVISION",
      "EN_REVISION",
      "OBSERVADA",
      "APROBADA"
    ],
    "estadosSancion": ["PREVENTIVA", "ACTIVA", "CUMPLIDA", "ANULADA"],
    "tiposEventoConfirmados": [
      "GOL",
      "AUTOGOL",
      "AMARILLA",
      "ROJA",
      "DOBLE_AMARILLA",
      "SUSTITUCION",
      "INCIDENTE"
    ]
  }
}
```
- **Errores:** `400 Bad Request`, `401 Unauthorized`, `403 Forbidden`, `404 Not Found`, `503 Service Unavailable` (si falta `QrToken:SecretKey`).

---

## 4. Sincronización transaccional e idempotente de vocalía

### `POST /api/movil/vocalias/sincronizar`
- **Autenticación:** JWT Bearer.
- **Permiso:** `vocalias.registrar` + asignación al partido (`VocaliaAssignmentRequirement`).
- **Alcance MVP:** Cabecera de vocalía, árbitros, horas reales, marcador de cancha, no presentación, informes, observaciones de capitanes, incidentes generales, alineaciones y eventos. *(Fuera de alcance inicial: pagos, deudas, firmas y archivos adjuntos.)*

#### Reglas y validaciones
- `uuidSync` de vocalía, alineaciones y eventos: generados una sola vez en Android y persistidos en Room.
- `numeroCamiseta`: entero entre `1` y `99`, único por equipo en la vocalía.
- Máximo `1` capitán por equipo.
- Minutos (`minuto`, `minutoEntrada`, `minutoSalida`): `>= 0` cuando se informen; `minutoSalida >= minutoEntrada`.
- `golesLocalCancha` y `golesVisitanteCancha`: deben informarse ambos o quedar ambos `null`. En partidos disputados (`!noPresentoLocal && !noPresentoVisitante`) ambos son obligatorios junto a `inicioRealUtc < finRealUtc`.
- `eventos[].tipo`: `GOL`, `AUTOGOL`, `AMARILLA`, `ROJA`, `DOBLE_AMARILLA`, `SUSTITUCION`, `INCIDENTE`.
- Todos los eventos requieren `jugadorEquipoId`, excepto `INCIDENTE`.
- `SUSTITUCION` requiere `jugadorEquipoId` y `jugadorRelacionadoId` distintos pertenecientes al mismo equipo. En otros tipos, `jugadorRelacionadoId` debe ser `null`.
- Si el marcador difiere de la suma de eventos `GOL`/`AUTOGOL`, o si un participante tiene un cambio posterior de habilitación/sanción, **se conserva toda la información** y se informa en `advertencias[]` para revisión de la Comisión Técnica.
- Al sincronizar exitosamente, `vocalias.estado` y `partidos.estado` pasan a `PENDIENTE_REVISION` (sin modificar resultados oficiales ni aprobar automáticamente).

#### Idempotencia y correcciones
- **Primera sincronización (`vocaliaId: null`, `versionEsperada: null`):** crea la vocalía y retorna `201 Created` (`resultado: "SINCRONIZADA"`).
- **Reintento idéntico (mismo `uuidSync` y mismo contenido):** verificado antes del chequeo de cierre; no duplica ni modifica registros y retorna `200 OK` (`resultado: "YA_SINCRONIZADA"`).
- **Corrección autorizada (`BORRADOR` u `OBSERVADA`):** debe mantener el mismo `uuidSync` y enviar explícitamente `vocaliaId` y `versionEsperada` vigentes. Actualiza con concurrencia optimista (`version` incrementada por trigger PostgreSQL), reemplaza alineaciones limpiamente, actualiza eventos preservando FKs existentes en `cargos_partido` (marcando `valido = false` los eliminados que tengan cargos), conserva el historial de `revisiones_vocalia` y retorna `200 OK` (`resultado: "SINCRONIZADA"`).
- **Conflictos (`409 Conflict`, `resultado: "CONFLICTO"`):**
  - Mismo `uuidSync` con contenido diferente sobre vocalía en `PENDIENTE_REVISION`, `EN_REVISION` o `APROBADA`.
  - Otro `uuidSync` intentando registrar una vocalía para un partido que ya tiene vocalía.
  - `versionEsperada` desactualizada (incluyendo cambios hechos desde el portal web).
  - Colisión de `uuidSync` perteneciente a otro partido u otra vocalía.

#### Request JSON (ejemplo ficticio)
```json
{
  "uuidSync": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "partidoId": 2,
  "vocaliaId": null,
  "versionEsperada": null,
  "inicioRealUtc": "2026-11-29T15:05:00Z",
  "finRealUtc": "2026-11-29T16:50:00Z",
  "arbitroPrincipal": "Carlos Méndez",
  "arbitroLinea1": "Luis Paredes",
  "arbitroLinea2": "Jorge Ríos",
  "golesLocalCancha": 2,
  "golesVisitanteCancha": 1,
  "noPresentoLocal": false,
  "noPresentoVisitante": false,
  "informeArbitro": "Encuentro desarrollado con normalidad.",
  "informeVocal": "Alineaciones verificadas y encuentro cerrado sin novedades.",
  "observacionesCapitanLocal": null,
  "observacionesCapitanVisitante": null,
  "incidentesGenerales": null,
  "alineaciones": [
    {
      "uuidSync": "11111111-1111-4111-8111-111111111111",
      "equipoId": 7,
      "jugadorEquipoId": 101,
      "numeroCamiseta": 10,
      "titular": true,
      "capitan": true,
      "participo": true,
      "presentoCarnet": true,
      "minutoEntrada": null,
      "minutoSalida": 70
    },
    {
      "uuidSync": "11111111-1111-4111-8111-111111111112",
      "equipoId": 7,
      "jugadorEquipoId": 102,
      "numeroCamiseta": 15,
      "titular": false,
      "capitan": false,
      "participo": true,
      "presentoCarnet": true,
      "minutoEntrada": 70,
      "minutoSalida": null
    },
    {
      "uuidSync": "11111111-1111-4111-8111-111111111113",
      "equipoId": 8,
      "jugadorEquipoId": 201,
      "numeroCamiseta": 9,
      "titular": true,
      "capitan": true,
      "participo": true,
      "presentoCarnet": true,
      "minutoEntrada": null,
      "minutoSalida": null
    }
  ],
  "eventos": [
    {
      "uuidSync": "22222222-2222-4222-8222-222222222221",
      "equipoId": 7,
      "jugadorEquipoId": 101,
      "jugadorRelacionadoId": null,
      "tipo": "GOL",
      "minuto": 18,
      "motivo": null,
      "observaciones": null
    },
    {
      "uuidSync": "22222222-2222-4222-8222-222222222222",
      "equipoId": 8,
      "jugadorEquipoId": 201,
      "jugadorRelacionadoId": null,
      "tipo": "GOL",
      "minuto": 35,
      "motivo": null,
      "observaciones": null
    },
    {
      "uuidSync": "22222222-2222-4222-8222-222222222223",
      "equipoId": 8,
      "jugadorEquipoId": 201,
      "jugadorRelacionadoId": null,
      "tipo": "AMARILLA",
      "minuto": 52,
      "motivo": "Juego brusco",
      "observaciones": null
    },
    {
      "uuidSync": "22222222-2222-4222-8222-222222222224",
      "equipoId": 7,
      "jugadorEquipoId": 101,
      "jugadorRelacionadoId": 102,
      "tipo": "SUSTITUCION",
      "minuto": 70,
      "motivo": null,
      "observaciones": null
    },
    {
      "uuidSync": "22222222-2222-4222-8222-222222222225",
      "equipoId": 7,
      "jugadorEquipoId": 102,
      "jugadorRelacionadoId": null,
      "tipo": "GOL",
      "minuto": 81,
      "motivo": null,
      "observaciones": null
    }
  ]
}
```

#### Response JSON (`201 Created` / `200 OK`)
```json
{
  "sincronizada": true,
  "resultado": "SINCRONIZADA",
  "vocaliaId": 42,
  "partidoId": 2,
  "uuidSync": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "version": 1,
  "estadoVocalia": "PENDIENTE_REVISION",
  "estadoPartido": "PENDIENTE_REVISION",
  "recibidaEnUtc": "2026-11-29T18:10:00Z",
  "advertencias": [],
  "errores": []
}
```
- **Códigos HTTP:** `201 Created`, `200 OK`, `400 Bad Request`, `401 Unauthorized`, `403 Forbidden`, `404 Not Found`, `409 Conflict`, `500 Internal Server Error`.

---

## 5. Consulta del estado de vocalía

### `GET /api/movil/vocalias/{id}/estado`
- **Parámetro de ruta:** `id` = identificador de la **vocalía** (`ldbla.vocalias.id`), no del partido.
- **Autenticación:** JWT Bearer.
- **Permiso:** `vocalias.consultar` + autorización de propiedad/asignación (`VocaliaAssignmentRequirement` sobre `VocaliaResourceType.Vocalia`, que verifica `ADMINISTRADOR`, `vocalias.creado_por == userId`, o designación del partido para `vocalId`).
- **Naturaleza:** Exclusivamente de lectura (`AsNoTracking()`).

#### Reglas de negocio
- Diferencia `estadoSincronizacion` (`"RECIBIDA"`) del estado de negocio `estadoVocalia` (`BORRADOR`, `PENDIENTE_REVISION`, `EN_REVISION`, `OBSERVADA`, `APROBADA`) y `estadoPartido`.
- `puedeCorregirse` es `true` únicamente cuando:
  1. `estadoVocalia` es `BORRADOR` u `OBSERVADA` y ni la vocalía ni el partido están aprobados (`aprobadaEnUtc == null`).
  2. El usuario autenticado cuenta con el permiso `vocalias.registrar`.
- Cuando `puedeCorregirse` es `true`, `versionParaCorreccion` entrega la versión exacta que Android debe enviar en `versionEsperada` junto con `vocaliaId` y el mismo `uuidSync` en `POST /api/movil/vocalias/sincronizar`.
- `observacionesComisionTecnica` y `ultimaRevision` se obtienen de la última fila en `ldbla.revisiones_vocalia` (campo `fundamento`), sin exponer notas internas de actas de `ldbla.reuniones`.

#### Response JSON (`200 OK`, ejemplo con datos ficticios — estado `OBSERVADA`)
```json
{
  "vocaliaId": 1,
  "partidoId": 2,
  "uuidSync": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "version": 2,
  "estadoSincronizacion": "RECIBIDA",
  "estadoVocalia": "OBSERVADA",
  "estadoPartido": "OBSERVADO",
  "enviadaRevisionEnUtc": "2026-11-29T18:10:00Z",
  "ultimaActualizacionEnUtc": "2026-12-01T23:15:00Z",
  "aprobadaEnUtc": null,
  "puedeCorregirse": true,
  "versionParaCorreccion": 2,
  "observacionesComisionTecnica": "Confirmar el minuto del segundo gol del equipo local.",
  "ultimaRevision": {
    "revisionId": 5,
    "reunionId": 3,
    "decision": "OBSERVADA",
    "tipoResultado": null,
    "golesLocalResueltos": null,
    "golesVisitanteResueltos": null,
    "observacionesComisionTecnica": "Confirmar el minuto del segundo gol del equipo local.",
    "revisadaEnUtc": "2026-12-01T23:15:00Z"
  }
}
```
- **Códigos HTTP:** `200 OK`, `400 Bad Request`, `401 Unauthorized`, `403 Forbidden`, `404 Not Found`.
