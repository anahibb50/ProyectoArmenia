-- Cada equipo tiene un solo usuario de vocal.
-- La designación de un partido usa al vocal del visitante del siguiente horario.

ALTER TABLE ldbla.vocales
    ADD COLUMN IF NOT EXISTS equipo_id bigint;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM pg_constraint
        WHERE conname = 'fk_vocales_equipo'
          AND conrelid = 'ldbla.vocales'::regclass
    ) THEN
        ALTER TABLE ldbla.vocales
            ADD CONSTRAINT fk_vocales_equipo
            FOREIGN KEY (equipo_id) REFERENCES ldbla.equipos (id);
    END IF;
END $$;

CREATE UNIQUE INDEX IF NOT EXISTS uq_vocales_equipo
    ON ldbla.vocales (equipo_id)
    WHERE equipo_id IS NOT NULL;
