-- Dos canchas: sénior (A y B) e infantil/femenino.
-- El mismo horario puede usarse a la vez si el partido es en la otra cancha.

CREATE TABLE IF NOT EXISTS ldbla.canchas (
    id smallserial PRIMARY KEY,
    codigo varchar(20) NOT NULL,
    nombre varchar(80) NOT NULL,
    CONSTRAINT uq_canchas_codigo UNIQUE (codigo)
);

INSERT INTO ldbla.canchas (codigo, nombre)
VALUES
    ('SENIOR', 'Cancha sénior'),
    ('FORMATIVA', 'Cancha infantil y femenino')
ON CONFLICT (codigo) DO NOTHING;

ALTER TABLE ldbla.partidos
    ADD COLUMN IF NOT EXISTS cancha_id smallint;

UPDATE ldbla.partidos AS partido
SET cancha_id = cancha.id
FROM ldbla.categorias AS categoria
JOIN ldbla.canchas AS cancha
    ON cancha.codigo = CASE
        WHEN categoria.codigo IN ('SENIOR_A', 'SENIOR_B') THEN 'SENIOR'
        ELSE 'FORMATIVA'
    END
WHERE partido.categoria_id = categoria.id
  AND partido.cancha_id IS NULL;

ALTER TABLE ldbla.partidos
    ALTER COLUMN cancha_id SET NOT NULL;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint WHERE conname = 'fk_partidos_cancha'
    ) THEN
        ALTER TABLE ldbla.partidos
            ADD CONSTRAINT fk_partidos_cancha
            FOREIGN KEY (cancha_id) REFERENCES ldbla.canchas (id);
    END IF;
END $$;

ALTER TABLE ldbla.partidos DROP CONSTRAINT IF EXISTS uq_partidos_unica_cancha;

CREATE UNIQUE INDEX IF NOT EXISTS uq_partidos_cancha_horario
    ON ldbla.partidos (fecha, horario_id, cancha_id);
