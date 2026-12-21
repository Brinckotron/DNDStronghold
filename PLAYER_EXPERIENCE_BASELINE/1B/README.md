# Phase 1B verification - 20 December 2026

Closed on the primary Windows desktop. Next unchecked item: Phase 2, read-only resource forecast. No save, catalog, balance or dependency changes.

## Build and behavior

`dotnet build DNDStronghold-WinForms/DNDStrongholdApp --no-incremental`: 477 warnings (1A: 495), 0 errors. `dotnet test DNDStronghold-WinForms/DNDStrongholdApp.Tests`: 837 passed, 0 failed/skipped. `git diff --check` clean. The preview tests now cover selected vs pending destinations and isolation of missing route rates during cargo setup.

A local STA harness drove the actual modal forms, controls, keyboard and double-click handlers on disposable data. It used a staffed Trade Office, 60-character names, Fair morale, two routes for selection tests and additional sites for construction and material competition. No campaign or shared catalog was saved. These are desktop checks, not additional xUnit cases.

- Removed one merchant: gold output 54 to 42, wages 12 to 11, net 26 to 15 per week. The committed net fell by the displayed 11 and generated one assignment entry. Moving the worker back before OK restored "No change".
- Compared serialized campaign state before and after editing and cancelling worker, crew, project and nested cargo dialogs: identical. Reopened worker management; checked both directions, crew Space transfer, crew cancellation, and No Crew clearing an existing crew.
- Bought a Farm and chose No Crew: still planning, empty crew, each construction cost paid exactly once. Started a repair and an upgrade from the dashboard and assigned crews. Checked regular crew management separately.
- Changed route, project and difficulty. The final uncheck immediately disabled Begin; rechecking enabled it. The alternate five-week route and worker remained selected across project changes. Tested empty staff and routes, a long description and a material allocation that shutters two sites.
- Launched a Trade Mission through the Buildings and Trade dashboard handlers in separate trials. A 12 vs 10 imbalance disabled Send. An equal-value 12-gold transaction showed one worker away and the one-time cost; each launch took 12 gold once, started one project with one worker, occupied the selected route and added no extra journal entry. No delivery was applied.

## Rendered evidence

Windows 1920 x 1080 at 125% (120 DPI), working area 1920 x 1020. PrintWindow captures from a non-maximized dashboard near the screen edge. Exercised 1200 x 800 and 1440 x 960 dashboard sizes, maximize/restore, dialog minimum/default/maximize/restore and DM off/on. Measured the maximized client area rather than the invisible Windows resize border. Fixed a stale table layout on maximize from a compact page; the final [maximized project view](after/projects-max.png) shows both sections without overlap.

| Surface | Before: default / minimum | After: default / minimum | Impact details: default / minimum |
|---|---|---|---|
| Workforce | [1050](before/worker.png) / [850](before/worker-small.png) | [1050](after/worker.png) / [850](after/worker-small.png) | [820](after/worker-impact.png) / [620](after/worker-impact-small.png) |
| Crew | [800](before/crew.png) / [650](before/crew-small.png) | [800](after/crew.png) / [650](after/crew-small.png) | [820](after/crew-impact.png) / [620](after/crew-impact-small.png) |
| Projects | [1150](before/projects.png) / [950](before/projects-small.png) | [1150](after/projects.png) / [950](after/projects-small.png) | [820](after/projects-impact.png) / [620](after/projects-impact-small.png) |
| Cargo | [1100](before/cargo.png) / [950](before/cargo-small.png) | [1100](after/cargo.png) / [950](after/cargo-small.png) | [820](after/cargo-impact.png) / [620](after/cargo-impact-small.png) |

Additional cases: [selection](after/projects-selection.png), [last uncheck](after/projects-unchecked.png), [difficulty](after/projects-establish.png), [empty](after/empty.png), [material warning](after/material-shortage.png), [affected sites](after/material-impact.png).

Tab reached Impact details on all four surfaces. Enter and Space opened it; Escape and Enter dismissed it without accepting the parent. Focus returned to the details button. Escape cancelled the parent. The compact switch was exercised by Space and button activation. No freezes observed. Other native resolutions, scaling, mixed-monitor transfers and exhaustive keyboard traversal remain unverified. Handler-driven checks are not a manual mouse hit-target study.

## Implementation

`Forms/AssignmentImpact.cs` provides the shared summary and details. `Forms/WorkerAssignmentDialog.cs`, `Forms/ConstructionCrewAssignmentDialog.cs`, `Forms/AvailableProjectsDialog.cs` and `Forms/TradeMissionCargoDialog.cs` use opening-state previews. `Forms/AddBuildingForm.cs` and `MainDashboard.BuildingsTab.cs` pass the hold. `Models/Trade.cs` isolates draft market normalization; `Services/AssignmentPreviewService.cs` recognizes a selected route; `Services/CombatService.cs` shares the existing absence rule. Regression coverage is in `DNDStrongholdApp.Tests/AssignmentPreviewTests.cs`. The plan and user map record this delivery.
