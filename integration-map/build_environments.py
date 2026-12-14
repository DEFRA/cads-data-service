#!/usr/bin/env python3
"""Builds a per-environment view of the CADS integrations from cdp-app-config.

Run from anywhere:  python integration-map/build_environments.py [path to cdp-app-config/services]
Only the settings named below are read. Account, tenant and client IDs are compared, never printed.
"""
import html
import json
import re
import sys
from pathlib import Path

SKILL = Path(__file__).resolve().parent
REPO = SKILL.parent
PARENT = REPO.parent
CONFIG = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else PARENT / "cdp-app-config" / "services"
OUT = REPO / "docs" / "integration-map"
ENVS = ["dev", "test", "perf-test", "ext-test", "prod"]

CDS, BRIDGE, ADMIN, MIS, LIS = ("cads-data-service", "cads-bridge", "cads-admin-frontend",
                                "cads-mis", "lis-api-cattle")


def read_env(service, env):
    path = CONFIG / service / env / f"{service}.env"
    values = {}
    defaults = CONFIG / service / "defaults.env"
    for file in (defaults, path):
        if not file.exists():
            continue
        for line in file.read_text(encoding="utf-8-sig").splitlines():
            line = line.strip()
            if line and not line.startswith("#") and "=" in line:
                key, value = line.split("=", 1)
                values[key.strip()] = value.strip()
    return values


def read_appsettings(relative):
    text = (PARENT / relative).read_text(encoding="utf-8-sig")
    flat = {}

    def walk(node, prefix):
        for key, value in node.items():
            if isinstance(value, dict):
                walk(value, f"{prefix}{key}__")
            else:
                flat[f"{prefix}{key}"] = str(value).lower() if isinstance(value, bool) else str(value)

    walk(json.loads(re.sub(r"(?m)^\s*//.*$", "", text)), "")
    return flat


cds_default = read_appsettings(f"{CDS}/src/Cads.Cds/appsettings.json")
bridge_default = read_appsettings(f"{BRIDGE}/CadsBridge/appsettings.json")
sqs_admin = (PARENT / ADMIN / "src/server/common/clients/requests/sqs-admin.js").read_text(encoding="utf-8")
admin_passes_bridge = "'bridge'" in sqs_admin

# (service, label, key, default taken from code)
FLAGS = [
    (CDS, "Basic API key accepted", "AuthenticationConfiguration__ApiKey__Enabled", cds_default),
    (CDS, "AWS STS accepted", "AuthenticationConfiguration__AwsSts__Enabled", cds_default),
    (CDS, "Cognito accepted", "AuthenticationConfiguration__Cognito__Enabled", cds_default),
    (CDS, "Entra ID accepted", "AuthenticationConfiguration__AzureAD__Enabled", cds_default),
    (CDS, "Admin endpoints (db, queues)", "Modules__SystemAdmin__EnableAdminEndpoints", cds_default),
    (CDS, "Promotion endpoints", "Modules__SystemAdmin__EnablePromotionEndpoints", cds_default),
    (CDS, "Generation endpoints", "Modules__SystemAdmin__EnableGenerationEndpoints", cds_default),
    (CDS, "GraphQL endpoints", "Modules__SystemAdmin__EnableGraphQlEndpoints", cds_default),
    (CDS, "MI report jobs", "Modules__MiBff__EnableReporting", cds_default),
    (BRIDGE, "Basic API key accepted", "AuthenticationConfiguration__ApiKey__Enabled", bridge_default),
    (BRIDGE, "AWS STS accepted", "AuthenticationConfiguration__AwsSts__Enabled", bridge_default),
    (BRIDGE, "Entra ID accepted", "AuthenticationConfiguration__AzureAD__Enabled", bridge_default),
    (BRIDGE, "Admin endpoints", "EnableAdminEndpoints", bridge_default),
    (BRIDGE, "Data seeding import endpoints", "EnableDataSeedingImportEndpoints", bridge_default),
    (BRIDGE, "Test support endpoints", "EnableTestSupportEndpoints", bridge_default),
    (ADMIN, "Auth debug endpoints", "OIDC_ENABLE_DEBUG_ENDPOINTS", {"OIDC_ENABLE_DEBUG_ENDPOINTS": "false"}),
    (MIS, "Auth debug endpoints", "OIDC_ENABLE_DEBUG_ENDPOINTS", {"OIDC_ENABLE_DEBUG_ENDPOINTS": "false"}),
]


def analyse(env):
    c, b, a, m, l = (read_env(s, env) for s in (CDS, BRIDGE, ADMIN, MIS, LIS))
    audience = lambda cfg: cfg.get("AuthenticationConfiguration__AzureAD__Audience", "").removeprefix("api://")
    on = lambda cfg, key, default: cfg.get(key, default.get(key, "false")).lower() == "true"
    edges = []  # (from, to, label, state) where state is ok, problem or other

    def token_edge(caller, callee, token_for, target, label):
        if not token_for:
            edges.append((caller, callee, "sign-in not configured", "problem"))
        elif token_for != audience(target):
            edges.append((caller, callee, f"{label}<br/>audience mismatch", "problem"))
        else:
            edges.append((caller, callee, f"Entra ID<br/>{label}", "ok"))

    token_for = a.get("AZURE_CLIENT_CADS_CDS_ID", "")
    token_edge("admin", "cds", token_for, c, "admin scopes")
    sent = a.get("AZURE_CLIENT_CADS_BRIDGE_ID", "") if admin_passes_bridge else token_for
    token_edge("admin", "bridge", sent, b, "admin.queue.manager")

    reports = "reports.read"
    if not on(c, "Modules__MiBff__EnableReporting", cds_default):
        reports += "<br/>report jobs off"
    token_edge("mis", "cds", m.get("AZURE_CLIENT_CADS_CDS_ID", ""), c, reports)

    if CDS in b.get("ApiClients__CdsApi__BaseUrl", ""):
        sts = on(b, "ApiClients__CdsApi__Sts__Enabled", bridge_default)
        edges.append(("bridge", "cds", "AWS STS" if sts else "Basic API key", "ok"))

    target = l.get("CadsApi__BaseUrl", "")
    if CDS in target:
        edges.append(("lis", "cds", "Basic API key", "ok"))
        lis_target = "data service"
    elif "lis-fake-service" in target or not target:
        edges.append(("lis", "fake", "fake service", "other"))
        lis_target = "fake (dev)" if ".dev." in target and env != "dev" else "fake"
    else:
        edges.append(("lis", "fake", "unrecognised target", "problem"))
        lis_target = "unrecognised"

    if on(c, "AuthenticationConfiguration__Cognito__Enabled", cds_default):
        edges.append(("gateway", "cds", "Cognito", "other"))

    checks = {
        "Admin UI token matches data service": token_for == audience(c) and bool(token_for),
        "Admin UI token matches bridge": sent == audience(b) and bool(sent),
        "MIS token matches data service": m.get("AZURE_CLIENT_CADS_CDS_ID", "") == audience(c) != "",
    }
    return {"cfg": {CDS: c, BRIDGE: b, ADMIN: a, MIS: m, LIS: l},
            "edges": edges, "checks": checks, "lis": lis_target}


NODES = {"admin": "cads-admin-frontend", "mis": "cads-mis", "lis": "lis-api-cattle", "bridge": "cads-bridge",
         "cds": "cads-data-service", "fake": "lis-fake-service", "gateway": "API Gateway<br/>(callers not visible)"}


def mermaid(edges):
    used = {n for e in edges for n in e[:2]}
    lines = ["flowchart LR"] + [f'    {n}["{NODES[n]}"]' for n in NODES if n in used]
    styles = []
    for index, (source, target, label, state) in enumerate(edges):
        arrow = "-.->" if state == "other" else "-->"
        lines.append(f'    {source} {arrow}|"{label}"| {target}')
        if state == "problem":
            styles.append(f"    linkStyle {index} stroke:#c62828,stroke-width:3px")
    return "\n".join(lines + styles)


def rows(results):
    """Each cell is (text, differs-from-default-or-wrong)."""
    out = []
    for service, label, key, default in FLAGS:
        base = default.get(key, "false").lower()
        cells = []
        for env in ENVS:
            value = results[env]["cfg"][service].get(key, base).lower()
            cells.append(("on" if value == "true" else "off", value != base))
        out.append((service, label, "on" if base == "true" else "off", cells))
    for label in results[ENVS[0]]["checks"]:
        out.append(("tokens", label, "-",
                    [("yes" if results[e]["checks"][label] else "NO", not results[e]["checks"][label]) for e in ENVS]))
    out.append((LIS, "CADS API target", "fake",
                [(results[e]["lis"], results[e]["lis"] != "fake") for e in ENVS]))
    return out


def main():
    if not CONFIG.is_dir():
        raise SystemExit(f"Config folder not found: {CONFIG}")
    results = {env: analyse(env) for env in ENVS}
    table = rows(results)
    header = ["Service", "Setting", "Code default"] + ENVS
    note = ("Built from cdp-app-config and code defaults. Secrets held outside that folder are not read. "
            "Bold or shaded cells differ from the code default, or are a failed token check.")

    md = ["# CADS integrations by environment", "", note, "", "## Configuration differences", "",
          "| " + " | ".join(header) + " |", "|" + "---|" * len(header)]
    for service, label, base, cells in table:
        md.append("| " + " | ".join([service, label, base] + [f"**{t}**" if d else t for t, d in cells]) + " |")
    for env in ENVS:
        md += ["", f"## {env}", "", "```mermaid", mermaid(results[env]["edges"]), "```"]
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / "environments.md").write_text("\n".join(md) + "\n", encoding="utf-8")

    # The HTML view reuses the Mermaid library already embedded in integration-map.html.
    source = (OUT / "integration-map.html").read_text(encoding="utf-8")
    start = source.index("<script>") + len("<script>")
    library = source[start:source.rindex("</script>\n<script>mermaid.initialize")]

    body = [f"<h1>CADS integrations by environment</h1><p>{note} Red lines need attention.</p>",
            "<h2>Configuration differences</h2><table><tr>" + "".join(f"<th>{h}</th>" for h in header) + "</tr>"]
    for service, label, base, cells in table:
        body.append(f"<tr><td>{service}</td><td>{label}</td><td>{base}</td>" + "".join(
            f'<td class="{"d" if d else ""}">{html.escape(t)}</td>' for t, d in cells) + "</tr>")
    body.append("</table>")
    for env in ENVS:
        body.append(f'<h2>{env}</h2><pre class="mermaid">{html.escape(mermaid(results[env]["edges"]), quote=False)}</pre>')
    css = ("body{font-family:Segoe UI,system-ui,sans-serif;max-width:1200px;margin:2rem auto;padding:0 1rem;"
           "background:#fff;color:#1c1c1c}table{border-collapse:collapse;width:100%;font-size:14px}"
           "td,th{border:1px solid #ccc;padding:5px 8px;text-align:left}th{background:#f3f3f3}"
           "td.d{background:#ffe7a8;font-weight:600}.mermaid{text-align:center}")
    (OUT / "environments.html").write_text(
        f'<!doctype html>\n<html lang="en"><head><meta charset="utf-8"><title>CADS by environment</title>'
        f"<style>{css}</style></head><body>\n" + "\n".join(body) +
        f"\n<script>{library}</script>\n<script>mermaid.initialize({{startOnLoad:true}});</script>\n</body></html>",
        encoding="utf-8")
    print(f"Wrote environments.md and environments.html to {OUT}")


if __name__ == "__main__":
    main()
