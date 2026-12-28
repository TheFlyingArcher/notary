---
run: run-specsmd-fire-builder-3f3575-004
work_item: idle-logout-docs-uat
intent: idle-logout
---

# Implementation Plan: Idle logout docs, deploy settings and UAT checklist

Autopilot mode, no checkpoint. This file was written after the changes, not before them as the workflow asks.

- Pass both settings through `deploy/.env.example` and `docker-compose.yml`
- Add a `https (short idle)` launch profile to `Notary.AppHost` and `src/web`
- Write `docs/idle-logout.md` with the settings, Auth0 research and UAT checklist; link it from the README and `ci-cd.md`
