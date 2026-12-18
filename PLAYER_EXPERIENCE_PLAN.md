# Stronghold player experience: implementation handoff

**Status: planned, not implemented.** Target: .NET 8 WinForms. Based on the four priorities in [the user system map](USER_SYSTEM_MAP.md), not the abandoned React implementation plan. Baseline inspected at `47d68ab`; use method names below rather than line numbers.

## Delivery order

| Batch | The question a player must be able to answer | Deliverable | Relative effort |
|---|---|---|---|
| 0 | Can I still see and operate everything? | Baseline, test saves and layout safeguards | Small |
| 1A / 1B | What changes if I commit these people? | Read-only comparisons, then worker, crew and project UI | Large |
| 2 | How long will stocks last, and what can I do? | Resource outlook, explanations and links | Medium |
| 3 | How do I start a project or open a route? | Guided entry points into existing workflows | Medium |
| 4 | What do morale and reputation actually change? | Visible stats, consequences and actionable thresholds | Medium |
| 5 | Do all four still work together? | Integrated walkthrough and evidence | Small |

Work in order. Keep each batch independently reviewable and buildable. Do not have multiple agents edit the same dashboard partials at once. On handoff, record the last completed batch, changed files, tests, screenshot locations, outstanding problems and next unchecked item. Check boxes only after the stated behavior is verified.

**Scope decision:** make existing consequences visible and actionable. Do not silently rebalance morale, reputation, hunger, market prices or combat. Do not add a mission system, rewrite the dashboard, change saves or introduce dependencies. A new morale-dependent abandonment chance, for example, would need a separate balance decision. No new saved data is required here.

## 0. Establish the UI baseline before changing controls

Paths below are relative to `DNDStronghold-WinForms/DNDStrongholdApp/`; tests are in the sibling `DNDStrongholdApp.Tests/`. Read `AGENTS.md` first. Use matching `MainDashboard.*` and `GameStateService.*` partials, not generated designer code. Use `BuildingTypeService.GetInstance().GetBuildingData()` for building definitions, never a second file reader.

- [ ] From the repository root run `dotnet build DNDStronghold-WinForms/DNDStrongholdApp` and `dotnet test DNDStronghold-WinForms/DNDStrongholdApp.Tests`. Record actual results and warning baseline. The previous review passed 818 tests. Close running app instances you started before rebuilding.
- [ ] From the app folder run `dotnet run -- p` for initial play, `dotnet run -- p1` for populated history and ongoing work. Use disposable saves, never overwrite a campaign or edit a shared catalog to make fixtures.
- [ ] Capture before images of Dashboard, Buildings (Workforce and Projects expanded), worker and crew dialogs, Available Projects, Resources, Weekly Report, Trade and destination/cargo dialogs. Include DM Mode on and off for panels with conditional buttons. Record outer window size, display scale and working area. List existing clipping separately from regressions.
- [ ] Prepare reusable examples: no office or routes; free staffed office; occupied route plus busy office; food deficit and material shortage; high and low morale; long NPC, building and settlement names. Use test builders for rule combinations that are awkward to reach in the UI.

### Layout contract for every batch

The main form declares an 800 x 600 minimum but starts around 1228 x 921. Available Projects starts at 980 x 860 with an 860 x 720 minimum. The two assignment dialogs are fixed at 800 x 500 and 500 x 600. **These are outer sizes, not space available to controls.** The taskbar, borders, menu, Next Turn and status strip all consume space.

1. **Fit the actual working area.** Check `MainDashboard.InitializeDashboard` and every touched dialog after autoscaling. Use the owner's `Screen.WorkingArea` and current `ClientSize`. Cap initial size and position to the usable monitor; where an old minimum exceeds it, provide a compact layout and a reachable smaller minimum. Never raise the main minimum to hide overflow. Preserve WinForms font scaling, system colors and the existing visual style.
2. **Give every new control a place.** Use a dock-filled `TableLayoutPanel` with measured `AutoSize` header/footer, remaining space for content, and margins. Use a wrapping `FlowLayoutPanel` for actions where helpful. Never overlay a control, use negative widths, reduce font size, or assume a fixed pixel row fits scaled text. Do not append text to a fixed-height label without accommodating wrapping.
3. **Prefer a short summary plus a resizable details dialog.** Keep primary actions, Cancel/Close and any blocking reason visible. When content no longer fits, move secondary detail into tabs or a scrollable body with a fixed action area. Measure the actual available width against preferred content size, not monitor resolution. Restore the wide view when space returns. Never let a list collapse to a header only.
4. **Protect readability.** Fit essential list columns to available client width after borders and scrollbars; keep signs, units, totals and action captions intact. Allow scrolling for secondary columns. Long names may use ellipsis only if the full value is available by keyboard as well as mouse. Warnings require words, not color alone. No tooltip-only instructions. Preserve `Tag` lookups, focus, selected IDs, tab order, Enter/Escape and existing double-click shortcuts.
5. **Avoid layout churn.** Construct controls once. Update values in place; use `SuspendLayout`/`ResumeLayout` and list `BeginUpdate`/`EndUpdate` in balanced pairs. Recalculate on resize, font/DPI and DM visibility changes. Avoid recursive resize handlers and duplicate subscriptions. Hidden actions must release space; inspect `MainDashboard.DmTools.UpdateDMButtonVisibility` for code that resets fixed row heights.

### Required visual checks

| Check | Minimum exercise |
|---|---|
| Small | 800 x 600 outer main window at 100%; dialogs at smallest supported working area. Check every action without dragging the window off-screen. |
| Laptop | 1366 x 768 desktop with taskbar, 100% and 125%; open dialogs from a non-maximized parent near a screen edge. |
| Large / scaled | 1920 x 1080 at 100% and 150%; resize down and back, maximize/restore, and move between different-DPI monitors if available. |
| Content stress | DM on/off, empty and populated lists, 60-character names, multi-digit signed changes, active warnings, expanded sections and a long project description. |
| Keyboard | Reach every new action with Tab; activate with Enter/Space; Escape without unintended commit; verify focus returns to the originating item. |

For each batch, capture matching before/after views of affected screens at small and normal sizes plus a high-DPI example. Inspect the rendered text, not just the accessibility tree. Fail for overlap, missing buttons, cropped numbers, labels obscuring values, unreachable rows, off-screen dialog actions or lost selection. Fix existing defects that prevent the new path from working; document unrelated ones. If a scale or device cannot be tested, mark it **unverified**, not passed. Do not change the user's desktop settings to run tests.

## 1A. Build a trustworthy assignment comparison

**Implementation surface:** `Services/GameStateService.BuildingsAndNpcs.cs`, `Services/GameStateService.Turn.cs`, `Models/Building.cs`, `Services/UpkeepService.cs`, `Services/CombatService.cs`. Suggested new file: `Services/AssignmentPreviewService.cs`. Keep UI strings out of calculations.

- [ ] Trace `ExecuteAssignWorkersToBuilding`, `ExecuteAssignConstructionCrewToBuilding`, `Building.StartProject` and `UpdateProductionAndConsumptionRates`. Extract only the assignment and calculation steps needed in both preview and commit. Keep command execution, journal writing, costs, notifications and randomness out of preview.
- [ ] Define an input of building ID, operation (regular, crew or project), proposed worker IDs and optional draft project. Return before/after values plus affected building IDs and reasons. Compare against the state when the dialog opened, not the previous checkbox state. Use stable IDs, not display names.
- [ ] Evaluate on isolated working data. Copy all mutable worker, assignment, project, resource and building records touched by calculations; do not replace the singleton, serialize the whole save per click or share mutable lists. Preserve the Steward, protected project workers and separate crews. Use the same eligibility, slot and duplicate rules as commit. Do not introduce transfers from other sites.
- [ ] Compute whole-hold **base** output, wages, other upkeep and net per resource, construction points/week where relevant, eligible project workers, defense, perception and fighters away. Use `UpkeepService.GetOperableBuildingIds` for shared material priority and `CombatService.Calculate` for defense. A change at one site can shutter another. Never subtract salaries twice. Distinguish one-time project cost from recurring changes.
- [ ] Isolate deterministic production before `Building.ApplyMoraleProductionEffects`. `UpdateProduction` can roll and set journal text; `CalculateProduction` is also used for material allocation and must not be assumed equivalent. Reuse actual production rules without rolling. Compare both sides on that same basis. Label estimates "Base rates, before random morale effects." Do not call `OnGameStateChanged`, advance time, roll rewards or reserve a route to preview.
- [ ] For draft projects, apply known work/absence effects and known costs to the copy only. If cargo or destination is not yet chosen, say what is excluded. Never invent a delivery or success result. Unavailable values are "Not known yet", not zero.

**Gate:** Add `AssignmentPreviewTests.cs` using `Builders.cs`. Compare a preview to a real commit on equivalent holds at Fair morale. Cover adding/removing the last worker, locked Steward/project staff, crew-only edits, competing facilities with scarce materials, Patrol, Trade Mission and Reconnaissance. Repeat the same preview at extreme morale: identical results, unchanged live assignments, stocks, XP, magic, occupancy, journal, week and report. No preview notifications.

## 1B. Put the comparison where workers are chosen

| Active surface | Integration point | Layout decision |
|---|---|---|
| `Forms/WorkerAssignmentDialog.cs` | `LoadNPCs`, assign/unassign and both double-click paths; use the same final ID set as OK | Keep both lists and transfer controls. Replace the fixed 85/15 split with flexible body and measured footer. |
| `Forms/ConstructionCrewAssignmentDialog.cs` | Initial selection, `AssignWorkerToCrew`, `UnassignWorkerFromCrew`, OK and Skip | Preserve both lists; replace the fixed info row with a wrapping summary and keep buttons outside scrolling content. |
| `Forms/AvailableProjectsDialog.cs` | `RefreshSetup`, `UpdateLiveFields`, worker checks, project, difficulty and route changes | Reflow the fixed details/extra rows. At short heights use separate selection/setup pages with a persistent summary and Begin/Cancel footer. This is the live project worker picker, not `ProjectWorkerAssignmentDialog`. |

- [ ] Show one compact, labeled comparison and an **Impact details** button. Example: `Food +6/wk | Wages +2 gold/wk`. In compact mode prioritize the highest-risk warning and the button. Details show `Measure / Before / After / Change`, affected sites and reasons. Show "No change" for an unchanged draft. No extra confirmation on every edit.
- [ ] Refresh after the final checked state is available; suppress callbacks during list rebuilds. Ensure the last toggle counts. Check `Forms/AddBuildingForm.cs` and `MainDashboard.BuildingsTab.cs` for all crew callers. Skipping a crew after buying a building must not refund or undo the earlier purchase.
- [ ] When cargo is finalized, show known one-off cost and worker absence before dispatch in `TradeMissionCargoDialog`. Keep its existing value/balance validation. Commit only through the existing OK/Begin paths, once. Closing details must never confirm the parent.

**Gate:** Test mouse and keyboard changes, cancel/reopen, Skip, new build, repair, upgrade, regular management and project launch from both Trade and Buildings. Verify before/after rates at Fair morale and check no extra journal entries, duplicated charges or changed assignment on cancel. Run the visual checks.

## 2. Explain resource outlook and shortages

**Implementation surface:** `MainDashboard.ResourcesTab.cs`, `MainDashboard.WeeklyReportTab.cs`, `MainDashboard.PayrollAndRationing.cs`, `Models/Journal.cs`, `Services/UpkeepService.cs`. Suggested new files: `Services/ResourceForecastService.cs`, `Forms/ResourceForecastDialog.cs`.

- [ ] Define a read-only forecast from stock and existing displayed weekly production/consumption. Do not recalculate or reroll production on opening. For live data use current rates; unlike batch 1 these are the current outlook, not a hypothetical base-rate comparison.
- [ ] Compute `net = production - consumption`, `raw = stock + net`, `projected = max(0, raw)`, `shortfall = max(0, -raw)`. For positive stock and negative net show `floor(stock / -net)` full weeks covered at constant rates. The first uncovered week is one later. Zero stock with negative net covers zero weeks. For nonnegative net say "Not declining at current rates", not "safe forever". Use widened arithmetic.
- [ ] Example checks: `26 food, -13/wk` covers two full weeks, first gap in week three; `4 food, -13/wk` shows zero full weeks, projected zero and a nine-food gap. Exact break-even is not a shortage. Distinguish a current zero balance from an unmet expense.
- [ ] Keep **actual blockers** separate from trend estimates. Reuse the food check in `CheckForFoodShortage`, payroll and structural bankruptcy checks, and `ListShutteredBuildings`/material gap logic. Account for allocation order even when total stock looks sufficient. Do not claim a future automatic shutdown from a linear trend. Never count uncertain cargo, project yields or events as recurring income.
- [ ] In Resources, give the selected item a short outlook and **Forecast** action. The existing 35% details pane is narrow: use a measured action strip and a resizable detail view, not more fixed rows or columns. Keep both source lists usable, including DM adjustments. Show top causes, recurring vs one-time changes, and scheduled cargo separately with remaining time, expected amount if known and risk. Link to the relevant building, rations, payroll or Trade using existing handlers after closing the modal.
- [ ] Wire actions to `ShowBuildingInTab`, `ShowRationingDialog` and `ShowPayrollDialog`. Add a small `ShowTradeInTab` helper in `MainDashboard.TradeTab.cs` to select Trade and optionally restore a route by ID. Reuse it in batches 3 and 4. Do not start transactions or change DM Mode on navigation.
- [ ] In Weekly Report, retain the current resource double-click path. Add a keyboard-reachable forecast action for the selected resource in a measured header or compact action menu. Latest uses live values. Archived uses only `ResourceChange.CurrentAmount` and `SavedOutlook` rates/amounts for that report. If missing, show "Outlook unavailable for this week". No live cargo, live causes or edit actions on history. Do not widen the five-column list.

**Gate:** Add forecast arithmetic and archived-vs-live tests. Cover a due caravan that cannot satisfy the current food check, material competition, a timed adjustment expiring, and payroll versus bankruptcy. Change stock after a report, then advance: latest updates, older weeks remain historical. Confirm forecasts do not alter Next Turn gating. Run the visual checks.

## 3. Make projects and trade discoverable

**Implementation surface:** `MainDashboard.TradeTab.cs`, `MainDashboard.BuildingsTab.cs`, `Forms/AvailableProjectsDialog.cs`, `Forms/TradeDestinationPickerDialog.cs`, `Forms/TradeMissionCargoDialog.cs`, `Commands/Commands.cs`.

- [ ] Resolve the next action from current state, independent of UI. Use `GetAvailableProjectsCommand`, `TradeService.CanSendCaravan`, actual office status and selected route ID. Reuse `OpenAvailableProjectsDialog` and `OpenTradeMissionForRoute`; do not add another project launcher or bypass costs, reputation, worker choice or cargo validation.
- [ ] Put the first-route guidance in the existing Trade detail area when no route is selected. Keep **Establish route** reachable even with existing routes. Reflow the current 150/72 pixel summaries and 40 pixel button row into measured actions and a flexible list. In compact mode use a details page rather than squeezing rates below paragraphs. Preserve Edit route and Manage events in DM Mode.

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

- [ ] In Buildings make the collapsed Projects heading show availability, current work or the reason nothing can start. Use the existing expandable area for explanatory text, not another fixed-height group. Replace fragile `Width - constant` positioning in touched headers with a flexible text cell and measured action cell. Keep Complete, Cancel, Stop and Repeat behavior.
- [ ] Preserve selection by ID through refresh, cancel and return. Revalidate before launch. For custom destinations and multiple offices keep existing duplicate, in-progress and reputation checks. Never call Begin automatically or spend on navigation.

**Gate:** Test every state in the table plus multiple offices, custom routes, no routes, only closed routes, missing catalog project, cancel at each nested dialog, and switching DM Mode. Walk from a fresh Trade screen to a first route and then a caravan without knowing the Buildings shortcut. Confirm one cost, one project and correct occupancy. Run the visual checks.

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
| 0 | Pending | Pending | Pending | Capture baseline |
| 1A / 1B | Pending | Pending | Pending | |
| 2 | Pending | Pending | Pending | |
| 3 | Pending | Pending | Pending | |
| 4 | Pending | Pending | Pending | |
| 5 | Pending | Pending | Pending | |
