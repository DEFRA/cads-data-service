---
name: integration-map
description: Builds or refreshes a "who calls who" map of a system, showing service-to-service calls, auth schemes and scopes across the repositories listed in repositories.yml. Use when asked who calls an endpoint, what access a service needs, or after changing endpoints, policies or API clients.
---

# Integration map

Read `repositories.yml` beside this file first. It lists the repositories, where to write the map
and any facts that cannot be read from code.

If a listed repository is not available, say so and keep its existing rows, marked as not rechecked.
If code calls a service that is not listed, include it and suggest adding it.

## Steps

1. **Endpoints.** In each `api` repository, list each route with its policy. Include route group prefixes,
   the configuration flag that registers it, and controller and action level attributes.
2. **Policies.** Read how each policy is built: which schemes it accepts and which claims satisfy it.
   Do not infer this from the policy name.
3. **Callers.** Find each outbound client. Record the path, method and the token or key actually sent.
   Trace which token a call really uses; do not rely on comments.
4. **Match** calls to endpoints. Flag calls with no endpoint, scopes that do not match and tokens
   issued for a different API.
5. **Write** the map. Every line must come from a file you read. Mark anything from deployment
   configuration or API Gateway as not visible.
   Label anything taken from `notes` as stated by the team.
6. **Compare** with the previous map and list what changed.
7. **Update the browser view.** `integration-map.html`, beside the map, holds the same diagram and tables with
   the Mermaid library embedded. Change only its page content, so it matches the Markdown.
8. **Environments.** Run `python build_environments.py` (beside this file) to rebuild `environments.md` and
   `environments.html` from `cdp-app-config`. The script covers only the settings and calls it names,
   so add to it when a service, call or setting is added.

## Rules

- Never copy secrets, keys or client secrets into the output.
- Do not read `.env` files. The exception is the `<service>.env` files under `environment_config`, which the
  step 8 script reads for named, non-secret settings. Never write an account, tenant or client ID into the output.
- Keep security concerns out of the map. Report them to the person who asked.
