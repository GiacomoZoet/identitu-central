-- Adds sex and nationality to the client directory, so the dashboard can filter
-- activity by them.
--
-- Run manually against the target database. The schema pre-exists and is not
-- EF-managed, so there is no matching EF migration.
--
-- Values:
--   sex          M | F | X, empty for unknown (ICAO MRZ convention)
--   nationality  ISO 3166-1 alpha-2 (ES, RO, MA), empty for unknown

ALTER TABLE `clients`
  ADD COLUMN `sex`         char(1) NOT NULL DEFAULT '' AFTER `date_of_birth`,
  ADD COLUMN `nationality` char(2) NOT NULL DEFAULT '' AFTER `sex`;

-- Backfill. DNI/NIF is a Spanish national ID, so those holders are Spanish.
-- TIE and passport holders are known non-Spanish, but the document type does not
-- say which country, so they stay blank rather than being guessed at.
UPDATE `clients` SET `nationality` = 'ES'
  WHERE `document_type` = 'DNI/NIF' AND `nationality` = '';

-- No-ops at the current table size; present for when the directory grows, since
-- every filtered dashboard query resolves matching codes through these columns.
CREATE INDEX `idx_clients_sex`         ON `clients` (`sex`);
CREATE INDEX `idx_clients_nationality` ON `clients` (`nationality`);
