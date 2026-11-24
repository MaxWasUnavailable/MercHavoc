# 12 — Risks & maintenance

| # | Risk | Likelihood | Impact | Mitigation |
|---|---|---|---|---|
| 1 | Game updates break patches (actively developed game) | High | Medium | Events over patches, per-class patching, startup self-check, decompile diff (`tools/decompile.ps1`). |
| 2 | Squad AI: player-specific static state too invasive to isolate | Medium | High | Isolated in MercHavoc.Allies; fallback: enemy-prefab allies ([10](10-squad-ai-and-pilots.md)). |
| 3 | Component damage balance vs enemy weapons tuned for pooled HP | High | Medium | Data-driven section tables; maintainer playtests. |
| 4 | Section maps per chassis are content work | Certain | Medium | Maps derived from `dump-vehicles`; auto-derive for JSON vehicles. |
| 5 | Vanilla save touched by accident | Low | High | Redirected save root, check `Save1` timestamps in a smoke test, atomic writes. |
| 6 | BepInEx 5 on Unity 6 | Low–Med | Blocker | Smoke-tested in P0. |
| 7 | UI cost | High | Medium | IMGUI first, cloned native later ([11](11-ui.md)). |
| 8 | Steam Auto-Cloud syncing the merc save root | Low | Low | Test across a sync. |

Map repetition is **not** tracked as a risk (D11); custom and procedural maps are exploratory ([06](06-procedural-maps.md)).

## After every game update
1. `pwsh tools/decompile.ps1` and diff against the kept previous `.decomp-<stamp>`.
2. Launch and read the self-check report in `LogOutput.log`.
3. Scripted smoke test through the debug channel: new slot → contract → `damage` → `finish-mission` → `dump-state`.
4. Note the supported build GUID in the CHANGELOG.

## Distribution
GitHub releases (+ Nexus). The Steam Workshop only carries JSON vehicle mods.
