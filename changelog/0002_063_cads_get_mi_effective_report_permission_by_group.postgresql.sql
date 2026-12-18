-- liquibase formatted sql

-- changeset schema:0002-063-cads-get-mi-effective-report-permission-by-group-01 splitStatements:false

-- select cads.get_mi_effective_report_permission('mip-viewer-user@internal.test', 'gb_statistical_reports', NULL);
-- select cads.get_mi_effective_report_permission('mip-viewer-user@internal.test', 'gb_statistical_reports', 'gb_cattle_deaths');
-- select cads.get_mi_effective_report_permission('mip-viewer-user@internal.test', NULL, 'gb_cattle_deaths');

DROP FUNCTION IF EXISTS cads.get_mi_effective_report_permission(text, text, text);

CREATE OR REPLACE FUNCTION cads.get_mi_effective_report_permission(
	p_external_subject text,
    p_group_key text,
	p_report_key text)
RETURNS TABLE(report_id uuid, report_key text, title text, description text,
			  is_active boolean, display_name text, external_subject text, granted boolean)
LANGUAGE sql
STABLE
AS $function$
SELECT
	rep.report_id,
	rep.report_key,
	rep.title,
	rep.description,
	COALESCE(rep.is_active, false),
	u.display_name,
	COALESCE(u.external_subject_normalized, u.external_subject),
	true AS granted
FROM cads.mi_user AS u
JOIN cads.mi_permission AS p 
	ON (p.permission_key = 'REPORT_VIEW'::text)
JOIN cads.mi_report AS rep
	ON (p_report_key IS NULL OR rep.report_key = p_report_key)
WHERE u.external_subject_normalized = p_external_subject
	-- The report belongs to the requested group.
	AND EXISTS (
		SELECT 1
		FROM cads.mi_report_group_map AS rgm
		JOIN cads.mi_report_group AS rg
			ON rg.group_id = rgm.group_id
		WHERE rgm.report_id = rep.report_id
			AND (p_group_key IS NULL OR rg.group_key = p_group_key)
	)
	-- A direct user setting wins; otherwise any role that grants it.
	AND COALESCE(
		(SELECT upr.granted
		FROM cads.mi_user_report_permission AS upr
		WHERE upr.user_id = u.user_id
           AND upr.report_id = rep.report_id
           AND upr.permission_id = p.permission_id),
		EXISTS (
			SELECT 1
			FROM cads.mi_user_role AS ur
			JOIN cads.mi_role_report_permission AS rpr
				ON rpr.role_id = ur.role_id
			WHERE ur.user_id = u.user_id
				AND rpr.report_id = rep.report_id
				AND rpr.permission_id = p.permission_id
				AND rpr.granted)
	)
$function$;

DROP FUNCTION IF EXISTS cads.get_mi_effective_report_group_permission(text, text);

-- select cads.get_mi_effective_report_group_permission('mip-viewer-user@internal.test', NULL);
-- select cads.get_mi_effective_report_group_permission('mip-viewer-user@internal.test', 'gb_statistical_reports');

CREATE OR REPLACE FUNCTION cads.get_mi_effective_report_group_permission(
	p_external_subject text,
	p_group_key text)
RETURNS TABLE(group_id uuid, group_key text, title text, display_order int, 
			  external_subject text, granted boolean)
LANGUAGE sql
STABLE
AS $function$
SELECT
	rg.group_id,
	rg.group_key,
	rg.title,
	rg.display_order,
	COALESCE(u.external_subject_normalized, u.external_subject),
	true AS granted
FROM cads.mi_user AS u
JOIN cads.mi_permission AS p 
	ON (p.permission_key = 'REPORT_VIEW'::text)
JOIN cads.mi_report_group AS rg
	ON (p_group_key IS NULL OR rg.group_key = p_group_key)
WHERE u.external_subject_normalized = p_external_subject
  -- at least one report in the group is effectively viewable by this user
  AND EXISTS (
        SELECT 1
        FROM cads.mi_report_group_map AS rgm
        WHERE rgm.group_id = rg.group_id
          AND COALESCE(
                -- a direct user setting for this report wins ...
                (SELECT upr.granted
                 FROM cads.mi_user_report_permission AS upr
                 WHERE upr.user_id       = u.user_id
                   AND upr.report_id     = rgm.report_id
                   AND upr.permission_id = p.permission_id),
                -- ... otherwise any role that grants it
                EXISTS (
                    SELECT 1
                    FROM cads.mi_user_role AS ur
                    JOIN cads.mi_role_report_permission AS rpr ON rpr.role_id = ur.role_id
                    WHERE ur.user_id        = u.user_id
                      AND rpr.report_id     = rgm.report_id
                      AND rpr.permission_id = p.permission_id
                      AND rpr.granted)))
ORDER BY rg.display_order, rg.title
$function$;
