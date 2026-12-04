-- liquibase formatted sql

-- changeset david-baillie:0005-006-cads-e2e-business-key-sequence splitStatements:false context:local,test

CREATE SEQUENCE IF NOT EXISTS cads.e2e_business_key_seq 
    AS bigint
    START WITH 900000000
    INCREMENT BY 1
    MINVALUE 900000000
    MAXVALUE 999999999
    NO CYCLE;

COMMENT ON SEQUENCE cads.e2e_business_key_seq IS
    'Reserved business-key range for e2e-generated test data, all tables. Never use for production data.';

DO $grant$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'cads_data_service') THEN
        GRANT USAGE, SELECT, UPDATE ON SEQUENCE cads.e2e_business_key_seq TO cads_data_service;
    END IF;
END
$grant$;