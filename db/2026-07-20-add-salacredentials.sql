-- Credentials each sala (terminal) uses to authenticate against the Central API.
--
-- Run manually against the target database. The schema pre-exists and is not
-- EF-managed, so there is no matching EF migration.
--
-- One row per sala. `api_key_hash` is a BCrypt hash of the raw API key; the raw
-- key is given to the sala and never stored here. `activo` allows revoking a
-- terminal at runtime -- AuthService only accepts active credentials, so a
-- compromised or decommissioned sala is disabled with a single UPDATE and no
-- redeploy.
--
-- `sala_id` is the canonical short code for the venue (SALA1, ALICANTE). It
-- becomes the `sala` claim in the sala's JWT, so keep it stable: renaming it
-- invalidates the terminal's identity.

CREATE TABLE IF NOT EXISTS `salacredentials` (
  `sala_id`      varchar(64)  NOT NULL,
  `api_key_hash` varchar(255) NOT NULL,
  `activo`       tinyint(1)   NOT NULL DEFAULT 1,
  PRIMARY KEY (`sala_id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8;
