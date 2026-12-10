-- liquibase formatted sql

-- changeset schema:0000-014-mi-report-job-expiry splitStatements:false

ALTER TABLE cads.mi_report_job DROP CONSTRAINT mi_report_job_status_chk;
ALTER TABLE cads.mi_report_job ADD CONSTRAINT mi_report_job_status_chk
    CHECK (status IN ('pending', 'processing', 'complete', 'failed', 'expiring', 'expired'));

CREATE INDEX mi_report_job_cleanup_idx ON cads.mi_report_job (updated_at, report_job_id)
    WHERE status = 'complete';

-- changeset schema:0000-014-mi-report-job-expiry-claim-function endDelimiter://

CREATE OR REPLACE FUNCTION cads.claim_expiring_report_jobs(
    p_batch_size INTEGER
)
    RETURNS SETOF cads.mi_report_job
    LANGUAGE sql
AS $$
    WITH claimed AS (
        SELECT report_job_id
        FROM cads.mi_report_job
        WHERE status = 'complete'
          AND updated_at <= NOW() - INTERVAL '30 minutes'
        ORDER BY updated_at, report_job_id
        LIMIT p_batch_size
        FOR UPDATE SKIP LOCKED
    )
    UPDATE cads.mi_report_job AS j
    SET status = 'expiring', updated_at = NOW()
    FROM claimed AS c
    WHERE j.report_job_id = c.report_job_id
    RETURNING j.*;
$$
//
