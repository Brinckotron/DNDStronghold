# Phase 0B desktop verification

**Closed 18 December 2026.** This is the desktop baseline for Phase 1A. Windows, .NET SDK 8.0.400. Tested on one 1920 x 1080 monitor at 125% (120 DPI), working area 1920 x 1020. No desktop settings changed. The 800 x 600 requirement in the [original baseline](../README.md) is retired, not a new supported layout.

## What changed

- `MainDashboard.Window.cs`, `MainDashboard.cs`, `Utils/DesktopLayout.cs`: fit initial windows to the working area, remember normal bounds and maximized state in a per-user `window.json` under Local AppData, and choose desktop layouts from the available client dimensions and font height. No campaign settings or saves are involved.
- `MainDashboard.DashboardTab.cs`, `MainDashboard.PayrollAndRationing.cs`, `MainDashboard.DmTools.cs`: compact and standard use two top panels plus a controls footer. Expanded groups management, Save and Load in a third top panel. Hidden DM buttons no longer require manual row heights.
- `MainDashboard.BuildingsTab.cs`, `MainDashboard.ResourcesTab.cs`, `MainDashboard.TradeTab.cs`, `MainDashboard.WeeklyReportTab.cs`: measured headers, actions, column sizing, scrollable secondary details and adaptable splits. Select a row and use the context menu (right-click or Shift+F10) > View full row for truncated cells.
- `Forms/AddBuildingForm.cs`, `WorkerAssignmentDialog.cs`, `ConstructionCrewAssignmentDialog.cs`, `AvailableProjectsDialog.cs`, `TradeDestinationPickerDialog.cs`, `TradeMissionCargoDialog.cs`: owned, resizable dialogs and measured action rows. Available Projects shows the list alongside the scrollable description with setup underneath. No new commit path or assignment preview.

## Checks

- `dotnet build DNDStronghold-WinForms/DNDStrongholdApp`: 0 errors, 497 warnings versus 545 on `8db3767`. Compared warning messages by file and text ignoring line numbers; no additions.
- `dotnet test DNDStronghold-WinForms/DNDStrongholdApp.Tests`: 821 passed, 0 failed, 0 skipped. `DesktopLayoutTests.cs` adds working-area checks for a laptop taskbar, an owner near a negative-coordinate monitor edge and a previously undersized window.
- In the original build, selecting Food at 800 x 600 produced 200 column-width notifications before the diagnostic stopped it. The production list alternated between 200 and 221 px of client width at 10 px height. The stack included `ResizeProductionSourcesColumns`, `ListView.SetColumnWidth` and `Control.OnSizeChanged`. The new helper reserves scrollbar space from the outer width and queues a single sizing pass after layout. Resources also uses the whole tab height.
- A local STA harness loaded disposable preset saves and displayed the actual forms. It alternated a **forced** 800 x 600 and 1440 x 960 twenty times, checked Food stayed selected and selected Wood then Food each time without a stall. All four Buildings sections and the selected Trade Office survived maximize/restore. Separate launches restored normal bounds (42,45,1440,960) and maximized state with those restore bounds. The harness used its own product preferences.
- DM off/on through the dashboard visibility refresh. Tab and Escape through WinForms key handling returned Cancel for all five dialogs. Enter and Space each moved a worker in separate draft checks; Cancel left two live workers, and the Space check confirmed focus returned to Buildings. Right-click on the route Send cell retained selection without launching a mission. Trade Mission, Establish Trade Route and Trade Fair each cancelled without starting a project or occupying the route.

## Rendered evidence

[Before](before/) uses an isolated build of `8db3767` except for the NPC comparison, taken immediately before the Skills adjustment. [After](after/) contains the revised forms. PNGs were captured with `PrintWindow`, not accessibility-tree snapshots. Random names, rates and market events differ. The `dm-` infix denotes DM on. `small-` and `normal-` refer to the owner; `min-` refers to the dialog itself.

| View | Outer / client pixels | Examples |
|---|---|---|
| Compact | 1200 x 800 / 1182 x 753 | [Resources before](before/small-dm-resources.png) / [after](after/small-dm-resources.png), [shortage warnings](after/small-dm-shortage.png), [expanded Projects](after/small-expanded-Projects.png) |
| Standard | 1440 x 960 / 1422 x 913 | [Dashboard](after/normal-dm-dashboard.png), [Trade](after/normal-dm-trade.png), [Report](after/normal-report.png) |
| Maximized | Windows outer frame 1938 x 1038 at (-9,-9); client 1920 x 991 | [Before](before/max-dm-dashboard.png) / [after](after/max-dm-dashboard.png). Native resize borders extend outside the work area, not the actions. |
| Assignments | Worker 1050 x 650, min 850 x 550; crew 800 x 700, min 650 x 550 | [Worker](after/min-worker.png), [crew](after/min-crew.png) |
| Available Projects | 1150 x 850, min 950 x 700 | [Before](before/normal-projects.png) / [after](after/normal-projects.png), [minimum](after/min-projects.png), [establish](after/min-EstablishTradeRoute.png), [repeat](after/min-TradeFair.png) |
| Trade dialogs | Destination 850 x 550, min 700 x 450; cargo 1100 x 700, min 950 x 600 | [Destination](after/min-destination.png), [cargo](after/min-cargo.png) |

Dialog clients were 18 px narrower and 47 px shorter than the outer sizes. Checked top-left owner positioning and opened project setup from the bottom-right edge. Used 60-character names, an eightfold project description, zero stocks, signed changes, occupied and empty routes. The project screenshots use the final list/detail split from the edge run. Local raw runs and logs are under `artifacts/phase0/` (`beforeB`, `afterB`, `smoke2`, `edge`); these are ignored, not required to build.

## Closeout refinements

- `MainDashboard.NpcsTab.cs`: label widths now follow content and Skills/Bio share the remaining height 60/40. With a populated test roster, Skills grew from 302 x 206 to 384 x 249 at 1200 x 800 and from 373 x 286 to 492 x 345 at 1440 x 960. Verified DM off/on, scrollable Bio and visible XP. Compare [compact before](before/npc-1200-True.png) / [after](after/npc-1200-True.png) and [standard before](before/npc-1440-False.png) / [after](after/npc-1440-False.png). The filename suffix is DM mode.
- `MainDashboard.BuildingsTab.cs`: the State cell fills left to right from the existing completion percentage. Only UnderConstruction is renamed, to Building. [Compact](after/small-progress.png) shows 25% and 45% building, 55% upgrading and 75% repairing alongside complete rows. [Standard](after/normal-progress.png) shows the selected fill. Sorting by State kept the selected quarry and original status priority. [Maximized](after/max-limits.png) shows 0% and 100% after refresh. The repair and boundary percentages were injected into disposable display data, not simulated work or ETA calculations. These images supersede the earlier Buildings captures for State rendering.

## Remaining checks

These are **non-blocking compatibility checks**, not passes. Native 1366 x 768 at 100% and 125%, 1920 x 1080 at 100% and 150%, and mixed-DPI monitor transfers are unverified. A forced 1366 x 708 window on the primary monitor exercised short layouts but is not a replacement for those checks. Exhaustive keyboard traversal was deferred; the harness did not cover every tab stop, Shift+F10 path, commit/shortcut or the DM password prompt. The primary desktop gate is closed. Phase 1A has not started.
