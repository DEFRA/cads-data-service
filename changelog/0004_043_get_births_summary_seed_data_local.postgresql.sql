-- liquibase formatted sql

-- changeset andy:0004-043-get-births-summary-seed-data-local-01 context:local
--
-- ## Test Data Range
-- The reserved range for seeded data keys is 800000001 to 800000099.
-- The reserved range for generated test file data keys is 900000000 to 999999999.
--
-- Key plan for the tables this file shares with other seed files:
--   ct_locations : 800000021 to 800000035 (this file's block)
-- Single-owner tables keep their own keys:
--   ct_valid_applications : 800000001
--   ct_registered_animals : 820000000 + (group_id * 1000) + birth_number (bulk seed, outside the 99-key block)

INSERT INTO cts.ct_locations (
    loc_id,
    loc_cty_id,
    loc_effective_from,
    loc_current_status,
    loc_current_user,
    loc_current_modified_date,
    loc_version,
    row_number
)
SELECT 800000020 + n, cty, DATE '2024-01-01', '1', 'seed', DATE '2026-04-23', 1, n
FROM (VALUES (1,45),(2,55),(3,6),(4,46),(5,55),(6,66),(7,7),(8,23),
             (9,16),(10,11),(11,38),(12,6),(13,84),(14,86),(15,19)) AS v(n, cty);

INSERT INTO cts.ct_valid_applications (
    vap_id,
    vap_current_status,
    vap_current_user,
    vap_current_modified_date,
    vap_application_type,
    vap_receipt_date,
    vap_cts_indicator,
    vap_version,
    row_number
) VALUES (
             800000001,
             '1',
             'seed',
             '2026-04-23',
             'B',
             '2024-01-01',
             'Y',
             1,
             1
         );

WITH template_WL1131_Cattle_Registrations (
                                           group_id,
                                           birth_date,
                                           sex,
                                           number_of_births
    ) AS (
    VALUES
        (1, '2024-01-01'::date, 'F', 19),
        (2, '2024-01-01'::date, 'M', 4),
        (3, '2024-01-01'::date, 'M', 59),
        (4, '2024-02-01'::date, 'F', 80),
        (5, '2024-02-01'::date, 'F', 17),
        (6, '2024-02-01'::date, 'F', 2),
        (7, '2024-03-01'::date, 'F', 57),
        (8, '2024-03-01'::date, 'M', 218),
        (9, '2024-03-01'::date, 'F', 20),
        (10, '2024-04-01'::date, 'M', 17),
        (11, '2024-04-01'::date, 'M', 11),
        (12, '2024-04-01'::date, 'F', 178),
        (13, '2024-05-01'::date, 'F', 17),
        (14, '2024-05-01'::date, 'M', 35),
        (15, '2024-05-01'::date, 'F', 11)
)
INSERT INTO cts.ct_registered_animals (
    ran_id,
    ran_current_user,
    ran_current_status,
    ran_current_modified_date,
    ran_cts_indicator,
    ran_passport_or_licence,
    ran_sex,
    ran_birth_date,
    ran_brd_id,
    ran_loc_id_passport,
    ran_vap_id,
    ran_version,
    row_number
)
SELECT
    820000000 + (group_id * 1000) + generated_birth.birth_number,
    'seed',
    '1',
    '2026-04-23',
    'Y',
    'P',
    sex,
    birth_date,
    20,
    800000020 + group_id,
    800000001,
    1,
    (group_id * 1000) + generated_birth.birth_number
FROM template_WL1131_Cattle_Registrations
         CROSS JOIN LATERAL generate_series(1, number_of_births) AS generated_birth(birth_number);

-- rollback DELETE FROM cts.ct_registered_animals WHERE ran_id BETWEEN 820001001 AND 820015999;
-- rollback DELETE FROM cts.ct_valid_applications WHERE vap_id = 800000001;
-- rollback DELETE FROM cts.ct_locations WHERE loc_id BETWEEN 800000021 AND 800000035;