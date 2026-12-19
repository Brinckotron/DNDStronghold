# Phase 0: before changing controls

**Historical record.** Phase 0 and Phase 0B are closed. See the [Phase 0B closeout](0B/README.md) for current acceptance results, supported sizes and non-blocking compatibility checks.

18 December 2026, Windows, revision `8db3767`, .NET SDK 8.0.400. **Baseline collected, not a visual pass.** Only the plan, this evidence folder and its standalone fixture generator changed. No app, save format, shared catalog or gameplay changes. No after images or new UI regressions to compare yet.

## Verification

- Root: `dotnet build DNDStronghold-WinForms/DNDStrongholdApp` reported 545 warnings and 0 errors. `dotnet test DNDStronghold-WinForms/DNDStrongholdApp.Tests` passed 818, failed 0, skipped 0.
- App directory: launched `dotnet run -- p` and `dotnet run -- p1` separately, confirmed both opened the dashboard and closed both. Initial state was week 0; populated state was week 4 with history, work and a route.
- Captures used a local STA harness against the built app, real WinForms controls and window-only `PrintWindow`, not desktop screenshots. It selected tabs and list items, expanded and scrolled sections, changed DM visibility through the service and dashboard refresh, and showed owned modal forms. This checks rendering, not the password prompt or every launch path.
- A separate 125% run sent Tab then Escape through `ProcessDialogKey` to worker, crew, Available Projects, destination and cargo. All five handled both keys and returned Cancel. This was not a full keyboard walkthrough.

## Reusable saves

From the repo root run `dotnet run --project PLAYER_EXPERIENCE_BASELINE/Fixtures`. The standalone project links the existing test builders. Each run prints a fresh `artifacts/phase0/<unique-id>` directory. All five saves were written, reloaded and checked. Use File > Load State on these disposable files, not a campaign.

| Save | What to inspect |
|---|---|
| `no-office.stronghold` | Keep and Steward; no Trade Office or routes |
| `shortage.stronghold` | Morale 5, no food, negative food rate, staffed Smithy shuttered for materials |
| `free.stronghold` | Morale 95, free staffed level 2 office, no routes |
| `names.stronghold` | Same office plus an open route; merchant, building and settlement names each 60 characters |
| `busy.stronghold` | Same route linked to a two-week Trade Mission on that office. Synthetic occupancy only, not a paid dispatch or a settlement test. |

For populated comparisons use `p1`. Local capture saves in `artifacts/phase0/scaled/` also include `history.stronghold` and `high.stronghold`. These are ignored, not required to run the generator. The captures used larger preset-based examples, not the minimal builder roster. Names and weekly rates vary. For the long-description check the harness repeated the Trade Mission description eight times on the dialog's project copy only.

## Screenshot index

[125pct](125pct/) contains the native before images. `normal-` and `small-` refer to the **owner**. `dm-` means DM on; otherwise off. Each size includes `dashboard`, `buildings`, `Workforce`, `expanded-Projects`, `resources`, `trade` in both modes, plus `report`, `worker`, `crew`, `available-projects`, `destination`, `cargo`, `empty` and `busy`. `normal-warning` shows zero food and a signed deficit. The two small Resources images are first visits before row selection, from separate runs.

One display: 1920 x 1080 at 125% (120 DPI), working area 1920 x 1020. The dashboard opened at (346,49). Maximized/restored, resized down and back; dialogs opened from a non-maximized parent at (0,0). All native outer bounds fit this monitor, **not** necessarily their contents.

| Window | Outer px | Client px |
|---|---|---|
| Dashboard normal | 1228 x 921 | 1210 x 874 |
| Dashboard small | 800 x 600 | 782 x 553 |
| Worker | 800 x 500 | 782 x 453 |
| Crew | 500 x 600 | 482 x 553 |
| Available Projects | 980 x 860 | 962 x 813 |
| Destination | 640 x 420 | 622 x 373 |
| Cargo | 920 x 560 | 902 x 513 |

[96dpi](96dpi/) is a diagnostic only: DPI-unaware process on the same display, logical desktop 1536 x 864, working area 1536 x 816, owner 800 x 600 (784 x 561 client). Dialog outer sizes as above; `small-projects` is Available Projects. Its 860 px height exceeded the logical work area by 44 px, putting the footer below the usable edge. Window-only capture can show pixels below that edge. This does not substitute for native 100%.

## Open checks

**Existing failures, not regressions** (rendered images inspected):

- [Resources](125pct/small-resources.png): at 800 x 600 and 125%, both source lists collapse. [DM on](125pct/small-dm-resources.png) also cuts off Standing income. In the harness, select Food at normal size, leave Resources, shrink and return: the UI stopped responding. On a fresh small window the tab rendered, then selecting Food also stalled. The affected harness processes were stopped. Recheck directly in the app before attributing a cause. Even [96 DPI with DM on](96dpi/small-dm-resources.png) lost the rows.
- [Dashboard](125pct/small-dm-dashboard.png): lower information rows and Save/Load are hidden, management captions cropped, Trade reduced to a header. [Buildings](125pct/small-buildings.png): clipped labels and action captions; [expanded Projects](125pct/small-dm-expanded-Projects.png) obscures Cancel.
- [Trade](125pct/small-dm-trade.png): rates lose their rows and DM market events shrink to a header. [Weekly Report](125pct/small-report.png): projections require horizontal scrolling and the Stronghold summary cuts through a line.
- [Worker](125pct/normal-worker.png) and [crew](125pct/normal-crew.png): clipped footer edges or captions. [Available Projects](125pct/normal-available-projects.png): description has no readable line; route text and guidance run off the right. [Destination](125pct/normal-destination.png) cuts off instructions; [cargo](125pct/normal-cargo.png) truncates notes. Long names truncate on multiple surfaces.

**Unverified:** native 800 x 600 at 100%, smallest supported dialog working area, 1366 x 768 with taskbar at 100% and 125%, 1920 x 1080 at 100% and 150%, and moving between different-DPI monitors. No desktop settings changed. Full Tab order, Enter/Space, return focus, selection retention and every action at constrained sizes remain unverified. Next: repeat the Resources repro and outstanding checks on suitable desktops. Do not treat this baseline as approval to start Phase 1A.
