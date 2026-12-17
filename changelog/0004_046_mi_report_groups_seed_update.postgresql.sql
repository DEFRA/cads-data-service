-- liquibase formatted sql

-- changeset dev_db_build:0004-046-mi-report-groups-seed-update-01 splitStatements:false

-- 1. Rename the existing groups in place (keeps group_id).
update cads.mi_report_group
set group_key     = 'gb_statistical_reports',
    title         = 'GB Statistical Reports',
    display_order = 1
where group_key = 'bcms';

update cads.mi_report_group
set group_key     = 'demo_reports',
    title         = 'DEMO Reports',
    display_order = 3
where group_key = 'example_reports_and_templates';

-- 2. Add the new group (skipped if it already exists).
insert into cads.mi_report_group (group_id, group_key, title, display_order)
select gen_random_uuid(), 'cads_gb_reports', 'CADS GB Reports', 2
where not exists (
    select 1 from cads.mi_report_group where group_key = 'cads_gb_reports'
);

-- 3. Create the "Holding overview" report.
insert into cads.mi_report (report_id, report_key, title, description)
select gen_random_uuid(),
       'cads_holding_overview',
       'Holding overview',
       'Details animals on holding, movements, births and deaths'
where not exists (
    select 1 from cads.mi_report where report_key = 'cads_holding_overview'
);

-- 4. Grant MI_ADMIN the right to view the report.
insert into cads.mi_role_report_permission (role_id, report_id, permission_id, granted)
select r.role_id, rep.report_id, p.permission_id, true
from cads.mi_role r
join cads.mi_report rep
    on rep.report_key = 'cads_holding_overview'
join cads.mi_permission p
    on p.permission_key = 'REPORT_VIEW'
where r.role_key = 'MI_ADMIN'
  and not exists (
      select 1
      from cads.mi_role_report_permission x
      where x.role_id = r.role_id
        and x.report_id = rep.report_id
        and x.permission_id = p.permission_id
  );

-- 5. Rebuild the mappings for the three groups from the rules.
delete from cads.mi_report_group_map
where group_id in (
    select group_id from cads.mi_report_group
    where group_key in ('gb_statistical_reports', 'demo_reports', 'cads_gb_reports')
);

insert into cads.mi_report_group_map (group_id, report_id)
select grp.group_id, rep.report_id
from cads.mi_report_group grp
join cads.mi_report rep
    on rep.report_key in ('gb_cattle_registrations', 'gb_cattle_deaths', 'gb_cattle_imports')
where grp.group_key = 'gb_statistical_reports';

insert into cads.mi_report_group_map (group_id, report_id)
select grp.group_id, rep.report_id
from cads.mi_report_group grp
join cads.mi_report rep
    on rep.report_key not in ('gb_cattle_registrations', 'gb_cattle_deaths', 'gb_cattle_imports', 'cads_holding_overview')
where grp.group_key = 'demo_reports';

insert into cads.mi_report_group_map (group_id, report_id)
select grp.group_id, rep.report_id
from cads.mi_report_group grp
join cads.mi_report rep
    on rep.report_key = 'cads_holding_overview'
where grp.group_key = 'cads_gb_reports';

-- rollback delete from cads.mi_report_group_map where group_id in (select group_id from cads.mi_report_group where group_key in ('gb_statistical_reports', 'demo_reports', 'cads_gb_reports'));
-- rollback delete from cads.mi_role_report_permission where report_id in (select report_id from cads.mi_report where report_key = 'cads_holding_overview');
-- rollback delete from cads.mi_report where report_key = 'cads_holding_overview';
-- rollback delete from cads.mi_report_group where group_key = 'cads_gb_reports';
-- rollback update cads.mi_report_group set group_key = 'bcms', title = 'BCMS', display_order = 1 where group_key = 'gb_statistical_reports';
-- rollback update cads.mi_report_group set group_key = 'example_reports_and_templates', title = 'Example Reports and Templates', display_order = 2 where group_key = 'demo_reports';
-- rollback insert into cads.mi_report_group_map (group_id, report_id) select grp.group_id, rep.report_id from cads.mi_report_group grp join cads.mi_report rep on rep.report_key in ('gb_cattle_deaths', 'gb_cattle_registrations', 'gb_cattle_imports') where grp.group_key = 'bcms';
-- rollback insert into cads.mi_report_group_map (group_id, report_id) select grp.group_id, rep.report_id from cads.mi_report_group grp join cads.mi_report rep on rep.report_key not in ('gb_cattle_deaths', 'gb_cattle_registrations', 'gb_cattle_imports') where grp.group_key = 'example_reports_and_templates';
