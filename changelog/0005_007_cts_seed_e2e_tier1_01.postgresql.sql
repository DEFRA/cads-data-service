-- liquibase formatted sql

-- changeset e2e:0005-007-cts-seed-e2e-tier1-01 context:local,integration,test
-- comment: Tier 1 parent rows for the CADS e2e suite (ct_location_identifiers,
--          ct_location_party_rels, ct_location_relationships scenarios).
--          Read-only for the e2e suite: never updated, deleted or torn down.
--
-- ## Test Data Range
-- The reserved range for seeded data keys is 800000001 to 800000099.
-- The reserved range for generated test file data keys is 900000000 to 999999999.
--
-- Block allocation for tables shared between seed files:
--   integration seed       800000001-800000019
--   births seed            800000021-800000035
--   animals-on-holding     800000041-800000049
--   e2e Tier 1 (this file) 800000091-800000099
-- The e2e generated-key sequence (cads.e2e_business_key_seq) starts at 900000000 or above.

-- Locations: one parent for identifiers; two for the parent/child relationship scenario.
-- loc_lty_id uses the lowest existing location type, so no environment-specific ID is hard-coded.
INSERT INTO cts.ct_locations (
    loc_id, loc_lty_id, loc_effective_from, loc_current_status, loc_current_user,
    loc_current_modified_date, loc_version, row_number
)
SELECT v.loc_id, (SELECT min(lty_id) FROM cts.ct_location_types),
       '2024-01-01'::date, '1', 'e2e-seed', '2026-12-03'::date, 1, v.rn
FROM (VALUES (800000091, 1), (800000092, 2), (800000093, 3)) AS v(loc_id, rn);

-- Parties: parent for ct_location_party_rels.
INSERT INTO cts.ct_parties (
    par_id, par_initials, par_surname, par_effective_from_date, par_current_status,
    par_current_user, par_current_modified_date, par_version, row_number
) VALUES
      (800000091, 'E', 'E2E-SEED-ONE', '2024-01-01', '1', 'e2e-seed', '2026-12-03', 1, 1),
      (800000092, 'E', 'E2E-SEED-TWO', '2024-01-01', '1', 'e2e-seed', '2026-12-03', 1, 2);

-- Location/party relationship type: type FK for ct_location_party_rels.
INSERT INTO cts.ct_location_party_rel_types (
    lpt_id, lpt_code, lpt_description, lpt_current_status,
    lpt_current_user, lpt_current_modified_date, lpt_version, row_number
) VALUES
      (800000091, 'ES', 'E2E seed party relationship type', '1', 'e2e-seed', '2026-12-03', 1, 1);

-- Location/location relationship type: type FK for ct_location_relationships.
INSERT INTO cts.ct_location_rel_types (
    lrt_id, lrt_code, lrt_description, lrt_current_status,
    lrt_current_user, lrt_current_modified_date, lrt_version, row_number
) VALUES
      (800000091, 'ES', 'E2E seed location rel type', '1', 'e2e-seed', '2026-12-03', 1, 1);