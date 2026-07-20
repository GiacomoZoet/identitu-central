-- Adds the sala (venue) column to the access log.
--
-- Run manually against the target database. The schema pre-exists and is not
-- EF-managed, so there is no matching EF migration.
--
-- Until now nothing recorded WHICH sala an entry came from. `evento` was being
-- read as the sala by StatsService, but it actually holds the access outcome
-- ('ACCESO PERMITIDO - usuario NO registrado'), so the dashboard's sala filter
-- was listing outcomes. This column separates the two concerns:
--
--   sala    -> which venue (SALA1, ALICANTE), from the sala's JWT claim
--   evento  -> what happened (the access outcome text)
--
-- Values match `salacredentials`.`sala_id`.

ALTER TABLE `controlstatics`
  ADD COLUMN `sala` varchar(64) NOT NULL DEFAULT '' AFTER `evento`;

-- Every filtered dashboard query narrows by sala and date, so index the pair.
CREATE INDEX `idx_controlstatics_sala_fecha` ON `controlstatics` (`sala`, `fecha`);

-- Historical rows predate multi-sala and have no way to be attributed, so they
-- stay blank. GetSalasAsync skips blanks, so they do not pollute the dashboard
-- filter -- but they will not match any sala filter either.
--
-- If all existing data belongs to one known venue, backfill it by uncommenting
-- the statement below and substituting the real sala_id:
--
--   UPDATE `controlstatics` SET `sala` = 'SALA1' WHERE `sala` = '';
