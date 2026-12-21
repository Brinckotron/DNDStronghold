# Phase 3 verification - 21 December 2026

`dotnet build DNDStronghold-WinForms/DNDStrongholdApp --no-incremental`: 476 warnings (previously 477), 0 errors. `dotnet test DNDStronghold-WinForms/DNDStrongholdApp.Tests`: 857 passed, 0 failed or skipped. A disposable copy of the app under `bin/Debug` ran `sim` with 23 initial residents to week 30 without exceptions.

## Behavior

- `Services/TradeGuidance.cs` uses catalog project options, office staffing and route eligibility. Nine `TradeGuidanceTests.cs` cases cover Keep and campaign restrictions, incomplete and damaged sites, staff, level and missing projects, office preference, busy and ready states, project counts, route availability, stale selections and custom destination restrictions.
- `MainDashboard.TradeTab.cs` and `MainDashboard.DmTools.cs` show the next action and route-specific reason. `MainDashboard.BuildingsTab.cs` places Projects before the office route list, reusing the measured section header. `Forms/AvailableProjectsDialog.cs` checks eligibility again before the existing start and charge. No changes to save format, shared catalogs, prices, probabilities or completion rules.
- Local STA harness on disposable data: began with no routes, followed Trade to the existing project picker, cancelled custom, destination and project dialogs, then selected an available catalog settlement. One establishment project took 100 gold (500 to 400). Viewed its expanded Projects section, set the fixture countdown to zero and resolved via `FinishProject` with a supplied roll of 20. One route opened. This was not a manual week-by-week playthrough.
- Cancelling cargo and setup preserved the selected route, balance and free office. Dispatching 12 gold for 12 gold took the balance from 400 to 388, with one mission and its ID on the route. Occupied, closed-only and quarantined selections disabled the button and Send cell and rejected the double-click and cell handlers. A second open route remained usable and selected across refresh and DM switching.
- Cancelled the multi-office picker, reopened it and chose West by name. A custom destination (catalog saving unchecked) started there only, charging 100 once. Verified assignment cancellation, damaged-office navigation, active project expansion and Stop/Complete button states. No automated confirmation of the Stop/Complete prompts.

## Rendered checks

1920 x 1080 at 125% (120 DPI), working area 1920 x 1020. Small views are 1200 x 800 with DM tools; standard views are 1440 x 960 without them. Resized, maximized, restored and opened dialogs from a window near the screen edge. The event duration column initially disappeared on restore with DM tools enabled; constraining the event layout column fixed it. Verified both column widths fit and inspected the quarantine capture.

| Surface | Before: small / standard | After: small / standard |
|---|---|---|
| Trade | [small](before/trade-small.png) / [standard](before/trade.png) | [small](after/trade-small.png) / [standard](after/trade.png) |
| No routes | [small](before/empty-small.png) / [standard](before/empty.png) | [small](after/empty-small.png) / [standard](after/empty.png) |
| Buildings | [small](before/buildings-small.png) / [standard](before/buildings.png) | [small](after/buildings-small.png) / [standard](after/buildings.png) |

- [Compact rates](after/rates.png), [maximized](after/max.png), [no office](after/no-office.png), [damaged](after/damaged.png), [busy](after/busy.png), [ready](after/ready.png).
- [Active project](after/active.png), [expanded options](after/expanded.png), [office choice](after/choose.png), [minimum choice](after/choose-small.png), [setup](after/establish.png), [destination](after/destination.png), [custom](after/custom.png).
- [Occupied](after/occupied.png), [closed](after/closed.png), [quarantine and alternate](after/quarantine.png).

Tab, Enter, Space and Escape exercised using WinForms controls and dialog handlers. Other native resolutions, mixed DPI moves, exhaustive keyboard traversal and manual mouse hit testing remain unverified. No work on Phase 4 or the Missions placeholder.
