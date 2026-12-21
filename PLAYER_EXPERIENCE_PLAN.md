# Stronghold player experience: implementation handoff

**Status: Phases 0, 0B, 0C, 1A, 1B, 2 and 3 closed. Phase 4 not started.** Target: .NET 8 WinForms. Based on the four priorities in [the user system map](USER_SYSTEM_MAP.md), not the abandoned React implementation plan. Use the [Phase 0B closeout](PLAYER_EXPERIENCE_BASELINE/0B/README.md) as the desktop baseline. Original review at `47d68ab`; use method names below rather than line numbers.

## Delivery order

| Batch | The question a player must be able to answer | Deliverable | Relative effort |
|---|---|---|---|
| 0 | Can I still see and operate everything? | Baseline, test saves and layout safeguards | Small |
| 0B | Can I use the dashboard windowed and maximized? | Desktop layout remediation and verification | Large |
| 0C | Can I read the choices, understand the consequences and reach the actions? | Dialog inventory and targeted layout fixes | Large |
| 1A / 1B | What changes if I commit these people? | Read-only comparisons, then worker, crew and project UI | Large |
| 2 | How long will stocks last, and what can I do? | Resource outlook, explanations and links | Medium |
| 3 | How do I start a project or open a route? | Guided entry points into existing workflows | Medium |
| 4 | What do morale and reputation actually change? | Visible stats, consequences and actionable thresholds | Medium |
| 5 | Do all four still work together? | Integrated walkthrough and evidence | Small |

Work in order. Keep each batch independently reviewable and buildable. Do not have multiple agents edit the same dashboard partials at once. On handoff, record the last completed batch, changed files, tests, screenshot locations, outstanding problems and next unchecked item. Check boxes only after the stated behavior is verified.

**Scope decision:** make existing consequences visible and actionable. Do not silently rebalance morale, reputation, hunger, market prices or combat. Do not add a mission system, rewrite the dashboard, change saves or introduce dependencies. A new morale-dependent abandonment chance, for example, would need a separate balance decision. No new saved data is required here.

## 0. Establish the UI baseline before changing controls

Paths below are relative to `DNDStronghold-WinForms/DNDStrongholdApp/`; tests are in the sibling `DNDStrongholdApp.Tests/`. Read `AGENTS.md` first. Use matching `MainDashboard.*` and `GameStateService.*` partials, not generated designer code. Use `BuildingTypeService.GetInstance().GetBuildingData()` for building definitions, never a second file reader.

- [x] From the repository root run `dotnet build DNDStronghold-WinForms/DNDStrongholdApp` and `dotnet test DNDStronghold-WinForms/DNDStrongholdApp.Tests`. Record actual results and warning baseline. The previous review passed 818 tests. Close running app instances you started before rebuilding.
- [x] From the app folder run `dotnet run -- p` for initial play, `dotnet run -- p1` for populated history and ongoing work. Use disposable saves, never overwrite a campaign or edit a shared catalog to make fixtures.
- [x] Capture before images of Dashboard, Buildings (Workforce and Projects expanded), worker and crew dialogs, Available Projects, Resources, Weekly Report, Trade and destination/cargo dialogs. Include DM Mode on and off for panels with conditional buttons. Record outer window size, display scale and working area. List existing clipping separately from regressions.
- [x] Prepare reusable examples: no office or routes; free staffed office; occupied route plus busy office; food deficit and material shortage; high and low morale; long NPC, building and settlement names. Use test builders for rule combinations that are awkward to reach in the UI.
- [x] Record [baseline failures and unverified configurations](PLAYER_EXPERIENCE_BASELINE/README.md#open-checks). Phase 0B replaces the 800 x 600 gate with supported desktop checks; recheck failures before 1A.

## 0B. Responsive desktop remediation

- [x] Diagnose Resources stalls and stabilize column sizing.
- [x] Fit windows to the working area, restore dashboard placement outside campaign saves and select compact, standard or expanded layouts using available client space.
- [x] Reflow Dashboard, Buildings, Resources, Trade and Weekly Report without changing game actions.
- [x] Make worker (1050 x 650), crew (800 x 700), Available Projects (1150 x 850), destination (850 x 550) and cargo (1100 x 700) resizable with measured actions. Target minimums respectively 850 x 550, 650 x 550, 950 x 700, 700 x 450 and 950 x 600, capped to working area.
- [x] Verify build, tests, small/default/maximized views, resizing, DM toggles, selection and keyboard behavior on the primary display. See [results and limits](PLAYER_EXPERIENCE_BASELINE/0B/README.md).
- [x] Enlarge the NPC Skills list while retaining the scrollable Bio. Verify the Buildings State fill for construction, repairs and upgrades, retaining percentages, time estimates and sorting.
- [x] Close Phase 0B against the primary desktop criteria. Outstanding compatibility checks are recorded separately, not claimed as passed.

### Layout contract for every batch

The revised desktop target is a 1200 x 800 minimum and 1440 x 960 default, bounded by usable working area. Primary display: 1920 x 1080 at 125%. **These are outer sizes, not space available to controls.** The taskbar, borders, menu, Next Turn and status strip all consume space.

1. **Fit the actual working area.** Check `MainDashboard.InitializeDashboard` and every touched dialog after autoscaling. Use the owner's `Screen.WorkingArea` and current `ClientSize`. Cap initial size and position to the usable monitor; where an old minimum exceeds it, provide a compact layout and a reachable smaller minimum. Never raise the main minimum to hide overflow. Preserve WinForms font scaling, system colors and the existing visual style.
2. **Give every new control a place.** Use a dock-filled `TableLayoutPanel` with measured `AutoSize` header/footer, remaining space for content, and margins. Use a wrapping `FlowLayoutPanel` for actions where helpful. Never overlay a control, use negative widths, reduce font size, or assume a fixed pixel row fits scaled text. Do not append text to a fixed-height label without accommodating wrapping.
3. **Prefer a short summary plus a resizable details dialog.** Keep primary actions, Cancel/Close and any blocking reason visible. When content no longer fits, move secondary detail into tabs or a scrollable body with a fixed action area. Measure the actual available width against preferred content size, not monitor resolution. Restore the wide view when space returns. Never let a list collapse to a header only.
4. **Protect readability.** Fit essential list columns to available client width after borders and scrollbars; keep signs, units, totals and action captions intact. Allow scrolling for secondary columns. Long names may use ellipsis only if the full value is available by keyboard as well as mouse. Warnings require words, not color alone. No tooltip-only instructions. Preserve `Tag` lookups, focus, selected IDs, tab order, Enter/Escape and existing double-click shortcuts.
5. **Avoid layout churn.** Construct controls once. Update values in place; use `SuspendLayout`/`ResumeLayout` and list `BeginUpdate`/`EndUpdate` in balanced pairs. Recalculate on resize, font/DPI and DM visibility changes. Avoid recursive resize handlers and duplicate subscriptions. Hidden actions must release space; inspect `MainDashboard.DmTools.UpdateDMButtonVisibility` for code that resets fixed row heights.

### Visual acceptance and compatibility

Required for visual changes: build and full tests without new warnings, primary desktop checks at 1920 x 1080 and 125%, usable primary actions, no freezes or regressions, and unchanged gameplay and save compatibility. Exercise keyboard behavior for the affected actions. Other native configurations and exhaustive keyboard traversal are additional compatibility checks, not prerequisites when unavailable or deferred. Record actual defects separately; a known failure is not an unverified check.

| Check | Minimum exercise |
|---|---|
| Small | 1200 x 800 outer main window; dialogs at smallest supported working area. Check every action without dragging the window off-screen. |
| Standard / expanded | 1440 x 960 and maximized on the primary desktop; resize down and back, maximize/restore, open dialogs from a non-maximized parent near a screen edge. |
| Additional compatibility | 1366 x 768 with taskbar at 100% and 125%; 1920 x 1080 at 100% and 150%; mixed-DPI monitor transfers and exhaustive keyboard traversal when available. |
| Content stress | DM on/off, empty and populated lists, 60-character names, multi-digit signed changes, active warnings, expanded sections and a long project description. |
| Keyboard | Reach every new action with Tab; activate with Enter/Space; Escape without unintended commit; verify focus returns to the originating item. |

For each batch, capture matching before/after views of affected screens at small and normal sizes plus a high-DPI example. Inspect the rendered text, not just the accessibility tree. Fail for overlap, missing buttons, cropped numbers, labels obscuring values, unreachable rows, off-screen dialog actions or lost selection. Fix existing defects that prevent the new path from working; document unrelated ones. If a scale or device cannot be tested, mark it **unverified**, not passed. Do not change the user's desktop settings to run tests.

## 0C. Dialog audit and standardization

- [x] 0C.1 Inventory named, nested and inline dialogs, identify callers, record sizing and keyboard defaults, and capture representative before views. See [inventory and findings](PLAYER_EXPERIENCE_BASELINE/0C/README.md).
- [x] 0C.2 Restore obscured actions and inputs first: Repair, Upgrade, Edit NPC and the setup picker. Check Add Building in both modes and Add NPC alongside them. All fixed dialogs are resizable with working-area-aware fitting; Repair/Upgrade show "needed · in stock" per cost line; Edit NPC restores the Traits checklist and Condition fields; Add Building verified in normal and DM modes unchanged. See [after views](PLAYER_EXPERIENCE_BASELINE/0C/after).
- [x] 0C.3 Make choices and consequences readable: event decisions, arrivals, building availability, Trade Fair, payroll and rationing. Event choices now stack vertically with wrapping labels and a permanently reachable "Decide later"; the story area is sized to its content. Payroll and rationing gained proportional columns and clearly named actions ("Mark selected for layoff", "Set Rations", "Confirm Changes"); rationing now honors Enter/Escape. See [after views](PLAYER_EXPERIENCE_BASELINE/0C/after). Pre-turn warnings remain to be reviewed in 0C.4.
- [x] 0C.4 Check the remaining active paths, especially combat, project rolls, magic and editor variants. 26 dialogs plus both inline pre-turn warnings captured; only five small fixes were needed (Rally skip button, morale effect row height, healer combo text, market-events columns, wrapped warning heights). Everything else verified compliant. See [after views](PLAYER_EXPERIENCE_BASELINE/0C/after).
- [x] 0C.5 Compare affected dialogs against the evidence, record deferred items, verify commit/cancel behavior and run build/tests before closing. Commit/cancel contracts re-verified on all modified dialogs; deferred items recorded in the [0C README](PLAYER_EXPERIENCE_BASELINE/0C/README.md); build 0 errors, 821 tests pass.

Prioritize readable text, efficient use of space and clear decisions over uniform dimensions. Keep primary actions outside scrolling content. Apply the desktop acceptance criteria above, preserving forced choices and all existing gameplay rules.

## 1A. Build a trustworthy assignment comparison

**Implementation surface:** `Services/GameStateService.BuildingsAndNpcs.cs`, `Services/GameStateService.Turn.cs`, `Models/Building.cs`, `Services/UpkeepService.cs`, `Services/CombatService.cs`. Suggested new file: `Services/AssignmentPreviewService.cs`. Keep UI strings out of calculations.

- [x] Trace `ExecuteAssignWorkersToBuilding`, `ExecuteAssignConstructionCrewToBuilding`, `Building.StartProject` and `UpdateProductionAndConsumptionRates`. Extract only the assignment and calculation steps needed in both preview and commit. Keep command execution, journal writing, costs, notifications and randomness out of preview.
- [x] Define an input of building ID, operation (regular, crew or project), proposed worker IDs and optional draft project. Return before/after values plus affected building IDs and reasons. Compare against the state when the dialog opened, not the previous checkbox state. Use stable IDs, not display names.
- [x] Evaluate on isolated working data. Copy all mutable worker, assignment, project, resource and building records touched by calculations; do not replace the singleton, serialize the whole save per click or share mutable lists. Preserve the Steward, protected project workers and separate crews. Use the same eligibility, slot and duplicate rules as commit. Do not introduce transfers from other sites.
- [x] Compute whole-hold **base** output, wages, other upkeep and net per resource, construction points/week where relevant, eligible project workers, defense, perception and fighters away. Use `UpkeepService.GetOperableBuildingIds` for shared material priority and `CombatService.Calculate` for defense. A change at one site can shutter another. Never subtract salaries twice. Distinguish one-time project cost from recurring changes.
- [x] Isolate deterministic production before `Building.ApplyMoraleProductionEffects`. `UpdateProduction` can roll and set journal text; `CalculateProduction` is also used for material allocation and must not be assumed equivalent. Reuse actual production rules without rolling. Compare both sides on that same basis. Label estimates "Base rates, before random morale effects." Do not call `OnGameStateChanged`, advance time, roll rewards or reserve a route to preview.
- [x] For draft projects, apply known work/absence effects and known costs to the copy only. If cargo or destination is not yet chosen, say what is excluded. Never invent a delivery or success result. Unavailable values are "Not known yet", not zero.

**Gate:** Add `AssignmentPreviewTests.cs` using `Builders.cs`. Compare a preview to a real commit on equivalent holds at Fair morale. Cover adding/removing the last worker, locked Steward/project staff, crew-only edits, competing facilities with scarce materials, Patrol, Trade Mission and Reconnaissance. Repeat the same preview at extreme morale: identical results, unchanged live assignments, stocks, XP, magic, occupancy, journal, week and report. No preview notifications.

### 1A verification and handoff

- 2026-12-20: `dotnet build DNDStronghold-WinForms/DNDStrongholdApp --no-incremental` returned 495 warnings (0C: 497), 0 errors. `dotnet test DNDStronghold-WinForms/DNDStrongholdApp.Tests` passed 836, 0 failed/skipped. An isolated copy of the built app ran `dotnet DNDStrongholdApp.dll sim`: "Reached week 30. No exceptions." Local report: `bin/Debug/phase1a.CBWxoE/sim-week30.txt`; the existing report was not overwritten.
- [15 preview cases](DNDStronghold-WinForms/DNDStrongholdApp.Tests/AssignmentPreviewTests.cs): Fair-morale commit parity for staffing, protected IDs, crew work, competing Quarry/Mine, Patrol, Reconnaissance, Trade Mission and production diverted to projects. Also checked unknown and unaffordable costs, worker limits, opening-state stability and repeated drafts at morale 0/100 with full campaign equality and zero notifications.
- Changed [AssignmentPreviewService](DNDStronghold-WinForms/DNDStrongholdApp/Services/AssignmentPreviewService.cs), `Models/Building.cs`, `Models/NPC.cs`, `Services/CombatService.cs` and `Services/GameStateService.{BuildingsAndNpcs,Economy,Events,Projects,Turn}.cs`, plus the tests and this checklist. No form, catalog or save changes. No affected screens for captures or keyboard checks.
- Next: 1B compact summary and Impact details. Create one service per dialog opening. Use `CommitWorkerIds` for valid drafts: the live command already retains the Steward, so submitting the Steward again can duplicate that worker. Project selection and ability to work are distinct. Planning points are the first working week's labor, excluding one-off magic. Keep route and cargo validation in the launch path.
- Presentation remains in 1B: label `BaseRate` values "Base rates, before random morale effects." Show `Issue` instead of an unavailable `After`, "Not known yet" for pending cargo cost, and name exclusions from `CargoPending` / `DestinationPending`. No reward or delivery is forecast.

## 1B. Put the comparison where workers are chosen

| Active surface | Integration point | Layout decision |
|---|---|---|
| `Forms/WorkerAssignmentDialog.cs` | `LoadNPCs`, assign/unassign and both double-click paths; use the same final ID set as OK | Keep both lists and transfer controls. Replace the fixed 85/15 split with flexible body and measured footer. |
| `Forms/ConstructionCrewAssignmentDialog.cs` | Initial selection, `AssignWorkerToCrew`, `UnassignWorkerFromCrew`, OK and Skip | Preserve both lists; replace the fixed info row with a wrapping summary and keep buttons outside scrolling content. |
| `Forms/AvailableProjectsDialog.cs` | `RefreshSetup`, `UpdateLiveFields`, worker checks, project, difficulty and route changes | Reflow the fixed details/extra rows. At short heights use separate selection/setup pages with a persistent summary and Begin/Cancel footer. This is the live project worker picker, not `ProjectWorkerAssignmentDialog`. |

- [x] Show one compact, labeled comparison and an **Impact details** button. Example: `Food +6/wk | Wages +2 gold/wk`. In compact mode prioritize the highest-risk warning and the button. Details show `Measure / Before / After / Change`, affected sites and reasons. Show "No change" for an unchanged draft. No extra confirmation on every edit.
- [x] Refresh after the final checked state is available; suppress callbacks during list rebuilds. Ensure the last toggle counts. Check `Forms/AddBuildingForm.cs` and `MainDashboard.BuildingsTab.cs` for all crew callers. Skipping a crew after buying a building must not refund or undo the earlier purchase.
- [x] When cargo is finalized, show known one-off cost and worker absence before dispatch in `TradeMissionCargoDialog`. Keep its existing value/balance validation. Commit only through the existing OK/Begin paths, once. Closing details must never confirm the parent.

**Gate:** Test mouse and keyboard changes, cancel/reopen, Skip, new build, repair, upgrade, regular management and project launch from both Trade and Buildings. Verify before/after rates at Fair morale and check no extra journal entries, duplicated charges or changed assignment on cancel. Run the visual checks.

**Closed 2026-12-20:** [Phase 1B evidence, paths and compatibility limits](PLAYER_EXPERIENCE_BASELINE/1B/README.md). Next: Phase 2 read-only resource forecast.

## 2. Explain resource outlook and shortages

**Implementation surface:** `MainDashboard.ResourcesTab.cs`, `MainDashboard.WeeklyReportTab.cs`, `MainDashboard.PayrollAndRationing.cs`, `Models/Journal.cs`, `Services/UpkeepService.cs`. Suggested new files: `Services/ResourceForecastService.cs`, `Forms/ResourceForecastDialog.cs`.

- [x] Define a read-only forecast from stock and existing displayed weekly production/consumption. Do not recalculate or reroll production on opening. For live data use current rates; unlike batch 1 these are the current outlook, not a hypothetical base-rate comparison.
- [x] Compute `net = production - consumption`, `raw = stock + net`, `projected = max(0, raw)`, `shortfall = max(0, -raw)`. For positive stock and negative net show `floor(stock / -net)` full weeks covered at constant rates. The first uncovered week is one later. Zero stock with negative net covers zero weeks. For nonnegative net say "Not declining at current rates", not "safe forever". Use widened arithmetic.
- [x] Example checks: `26 food, -13/wk` covers two full weeks, first gap in week three; `4 food, -13/wk` shows zero full weeks, projected zero and a nine-food gap. Exact break-even is not a shortage. Distinguish a current zero balance from an unmet expense.
- [x] Keep **actual blockers** separate from trend estimates. Reuse the food check in `CheckForFoodShortage`, payroll and structural bankruptcy checks, and `ListShutteredBuildings`/material gap logic. Account for allocation order even when total stock looks sufficient. Do not claim a future automatic shutdown from a linear trend. Never count uncertain cargo, project yields or events as recurring income.
- [x] In Resources, give the selected item a short outlook and **Forecast** action. The existing 35% details pane is narrow: use a measured action strip and a resizable detail view, not more fixed rows or columns. Keep both source lists usable, including DM adjustments. Show top causes, recurring vs one-time changes, and scheduled cargo separately with remaining time, expected amount if known and risk. Link to the relevant building, rations, payroll or Trade using existing handlers after closing the modal.
- [x] Wire actions to `ShowBuildingInTab`, `ShowRationingDialog` and `ShowPayrollDialog`. Add a small `ShowTradeInTab` helper in `MainDashboard.TradeTab.cs` to select Trade and optionally restore a route by ID. Reuse it in batches 3 and 4. Do not start transactions or change DM Mode on navigation.
- [x] In Weekly Report, retain the current resource double-click path. Add a keyboard-reachable forecast action for the selected resource in a measured header or compact action menu. Latest uses live values. Archived uses only `ResourceChange.CurrentAmount` and `SavedOutlook` rates/amounts for that report. If missing, show "Outlook unavailable for this week". No live cargo, live causes or edit actions on history. Do not widen the five-column list.

**Gate:** Add forecast arithmetic and archived-vs-live tests. Cover a due caravan that cannot satisfy the current food check, material competition, a timed adjustment expiring, and payroll versus bankruptcy. Change stock after a report, then advance: latest updates, older weeks remain historical. Confirm forecasts do not alter Next Turn gating. Run the visual checks.

**Closed 2026-12-20:** [Phase 2 evidence and limits](PLAYER_EXPERIENCE_BASELINE/2/README.md). Next: Phase 3 project and trade guidance.

## 3. Make projects and trade discoverable

**Implementation surface:** `MainDashboard.TradeTab.cs`, `MainDashboard.BuildingsTab.cs`, `Forms/AvailableProjectsDialog.cs`, `Forms/TradeDestinationPickerDialog.cs`, `Forms/TradeMissionCargoDialog.cs`, `Commands/Commands.cs`.

- [x] Resolve the next action from current state, independent of UI. Use `GetAvailableProjectsCommand`, `TradeService.CanSendCaravan`, actual office status and selected route ID. Reuse `OpenAvailableProjectsDialog` and `OpenTradeMissionForRoute`; do not add another project launcher or bypass costs, reputation, worker choice or cargo validation.
- [x] Put the first-route guidance in the existing Trade detail area when no route is selected. Keep **Establish route** reachable even with existing routes. Reflow the current 150/72 pixel summaries and 40 pixel button row into measured actions and a flexible list. In compact mode use a details page rather than squeezing rates below paragraphs. Preserve Edit route and Manage events in DM Mode.

| State | Visible reason and action |
|---|---|
| No office | "Build a Trade Office" opens Buildings. Explain Keep or campaign restrictions without granting access. |
| Office incomplete or damaged | Show its status and open that building. Do not create another office automatically. |
| Project unavailable at this level | Explain the level/catalog restriction; do not silently select a different project. |
| No assigned workers | "Assign workers" selects the office and opens Workforce management. |
| All suitable offices busy | Show project and time remaining or "Ready to complete"; open that site's Projects section. |
| Free staffed office | "Establish route" opens Available Projects with `Establish Trade Route` preselected. If multiple qualify, prefer selected eligible office, otherwise offer a named choice. |
| Selected route closed, occupied or quarantined | Show the specific reason and remaining time if known. Disable dispatch consistently for button, Send cell and double-click. Keep other eligible routes usable. |
| Dispatch possible | "Send caravan" uses the existing Trade Mission path, selected route and worker setup. |

- [x] In Buildings make the collapsed Projects heading show availability, current work or the reason nothing can start. Use the existing expandable area for explanatory text, not another fixed-height group. Replace fragile `Width - constant` positioning in touched headers with a flexible text cell and measured action cell. Keep Complete, Cancel, Stop and Repeat behavior.
- [x] Preserve selection by ID through refresh, cancel and return. Revalidate before launch. For custom destinations and multiple offices keep existing duplicate, in-progress and reputation checks. Never call Begin automatically or spend on navigation.

**Gate:** Test every state in the table plus multiple offices, custom routes, no routes, only closed routes, missing catalog project, cancel at each nested dialog, and switching DM Mode. Walk from a fresh Trade screen to a first route and then a caravan without knowing the Buildings shortcut. Confirm one cost, one project and correct occupancy. Run the visual checks.

**Closed 2026-12-21:** [Phase 3 evidence and limits](PLAYER_EXPERIENCE_BASELINE/3/README.md). Next: Phase 4 morale and reputation.

## 4. Make morale and reputation actionable

**Implementation surface:** `MainDashboard.DashboardTab.cs`, `MainDashboard.DmTools.cs`, `Services/GameStateService.Morale.cs`, `Models/Building.cs`, `Services/TableRollMath.cs`, `Services/TradeService.cs`, `Services/TradeDestinationService.cs`, `Services/ProjectResolutionService.cs`. Suggested new view: `Forms/StandingDetailsDialog.cs` titled **Morale and reputation**.

- [ ] Dashboard currently has seven information rows beside management actions in a 30% height region. Replace the existing morale display with a keyboard-focusable summary showing both values, e.g. `Morale 50/100 | Reputation 10`. In compact mode use two measured lines or a short labeled link with both numbers. Do not append an eighth fixed row. Let the information body scroll if necessary; keep solvency, defense, perception, rationing, payroll and DM Adjust morale accessible.
- [ ] Open a read-only, resizable two-tab dialog. **Morale** shows current status, resting point, drift direction, hold state, starvation, timed effects and known weekly effects. Explain which parts a hold suppresses and which events still apply. Link to rations for starvation. Do not expose DM-only text or adjustment controls.
- [ ] Extract reusable pure calculations where necessary: `GetMoraleBaseline` currently writes state. Explain actual primary production bonus/penalty odds using the same source as `ApplyMoraleProductionEffects`, without rolling. Keep status thresholds distinct from `TableRollMath.MoraleBand` (e.g. 60 is Fair but has a +1 configured roll bonus). Never imply a universal d20 bonus or starvation departure protection.
- [ ] **Reputation** shows current value, configured roll band, actual non-gold outbound trade modifier, Trade Fair contribution and next locked catalog destination(s) with points missing. Use `ReputationBlocks`, waivers, open/pending route checks and `GetDestinations()`. Handle ties and no remaining locks. Do not call a reputation threshold a guaranteed unlock if other requirements remain.
- [ ] Link to Trade using batch 3 navigation. In the destination picker display current vs required reputation with a textual reason, including a waiver when applicable. Preserve custom destination and cancel behavior. Refresh after decisions, DM edits, save/load and week changes without reprocessing effects. Show historical changes only where already recorded.

**Gate:** Test both sides of morale status and roll boundaries, held drift with event modifiers, temporary effects, reputation bands and caps, waived/locked/tied destinations, and no remaining locked settlement. Check opening and closing does not change morale, baseline, stock or journal. Toggle DM visibility and run the visual checks.

## 5. Integrated release checklist

- [ ] Start with a disposable populated hold. Save a checkpoint. Preview a worker change, cancel, repeat and commit. Trace the difference through Resources and Weekly Report. Start a route or caravan through Trade, inspect the forecast, then advance and compare actuals with known uncertainties.
- [ ] Resolve a decision or raid if one occurs. Check crew availability, morale explanations and route state. Save under a new name, reload and verify the same campaign facts. Reopen an archived report and confirm no current-state data leaked in.
- [ ] Run build and full tests again. From the app folder run `dotnet run -- sim` using disposable output if a previous `sim-week30.txt` must be preserved. Verify week 30 and no exceptions, not a specific random outcome. Simulation does not exercise dialog layout.
- [ ] Review the diff for unrelated changes, accidental catalog/saves, duplicate event handlers and new warnings. Update `USER_SYSTEM_MAP.md` only for shipped behavior. Record evidence below or in the implementation handoff. Do not report a visual pass from a successful build alone.

| Batch | Behavior/tests | Small / normal / scaled screenshots | DM and keyboard | Remaining issues / next item |
|---|---|---|---|---|
| 0 | `8db3767`: 545 warnings, 0 errors; 818 passed, 0 failed/skipped; `p`, `p1`, 5 fixture round trips | [125% before images](PLAYER_EXPERIENCE_BASELINE/125pct), [96 DPI diagnostic](PLAYER_EXPERIENCE_BASELINE/96dpi) | DM off/on; Tab and Escape handled in five dialogs | [Historical findings](PLAYER_EXPERIENCE_BASELINE/README.md#open-checks) superseded by 0B |
| 0B | Closed: 497 warnings, 0 errors; 821 passed, 0 failed/skipped; 20 Resources cycles | [Before](PLAYER_EXPERIENCE_BASELINE/0B/before) / [after](PLAYER_EXPERIENCE_BASELINE/0B/after) at 125%, including NPC Skills and building progress | DM off/on, Tab/Escape, worker Enter/Space, cancel and return focus | [Compatibility notes](PLAYER_EXPERIENCE_BASELINE/0B/README.md#remaining-checks) |
| 0C | Closed: 0C.1–0C.5 complete; 497 warnings, 0 errors; 821 passed; commit/cancel contracts verified on all modified dialogs | [26 before views](PLAYER_EXPERIENCE_BASELINE/0C/before) and [68 after views](PLAYER_EXPERIENCE_BASELINE/0C/after) at 125% | Source bindings and selected DM tools, not end-to-end verification | [Findings and deferred items](PLAYER_EXPERIENCE_BASELINE/0C/README.md) |
| 1A | Closed: 495 warnings, 0 errors; 836 passed, 0 failed/skipped; simulation reached week 30 | N/A, calculation service only | N/A, no controls changed | [Verification and 1B handoff](#1a-verification-and-handoff) |
| 1B | Closed: 477 warnings, 0 errors; 837 passed; Fair rates and modal commits checked | [8 before](PLAYER_EXPERIENCE_BASELINE/1B/before) / [23 after](PLAYER_EXPERIENCE_BASELINE/1B/after) at 125% | DM off/on, double-click handlers, Tab/Enter/Space/Escape, details focus return | [Verification limits](PLAYER_EXPERIENCE_BASELINE/1B/README.md); Phase 2 next |
| 2 | 477 warnings, 0 errors; 848 passed; populated simulation reached week 30 | [4 before](PLAYER_EXPERIENCE_BASELINE/2/before) / [13 after](PLAYER_EXPERIENCE_BASELINE/2/after) at 125% | DM off/on; Tab, Enter, Space, Escape, focus return and navigation | [Verification limits](PLAYER_EXPERIENCE_BASELINE/2/README.md); Phase 3 next |
| 3 | 476 warnings, 0 errors; 857 passed; first route and dispatch checked; simulation reached week 30 | [6 before](PLAYER_EXPERIENCE_BASELINE/3/before) / [22 after](PLAYER_EXPERIENCE_BASELINE/3/after) at 125% | DM off/on, Tab/Enter/Space/Escape, route shortcuts and nested cancellation | [Verification limits](PLAYER_EXPERIENCE_BASELINE/3/README.md); Phase 4 next |
| 4 | Pending | Pending | Pending | |
| 5 | Pending | Pending | Pending | |
