-- Corrige FKs de reunion_id que apuntaban por error a public.reuniones
-- en lugar de ldbla.reuniones (causa PostgresException 23503 fk_revision_reunion).

BEGIN;

ALTER TABLE ldbla.revisiones_vocalia DROP CONSTRAINT IF EXISTS fk_revision_reunion;
ALTER TABLE ldbla.revisiones_vocalia
  ADD CONSTRAINT fk_revision_reunion
  FOREIGN KEY (reunion_id) REFERENCES ldbla.reuniones(id);

ALTER TABLE ldbla.cargos_partido DROP CONSTRAINT IF EXISTS fk_cargo_reunion;
ALTER TABLE ldbla.cargos_partido
  ADD CONSTRAINT fk_cargo_reunion
  FOREIGN KEY (reunion_id) REFERENCES ldbla.reuniones(id);

ALTER TABLE ldbla.sanciones_jugador DROP CONSTRAINT IF EXISTS fk_sancion_reunion;
ALTER TABLE ldbla.sanciones_jugador
  ADD CONSTRAINT fk_sancion_reunion
  FOREIGN KEY (reunion_id) REFERENCES ldbla.reuniones(id);

COMMIT;
