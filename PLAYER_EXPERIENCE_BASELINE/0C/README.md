# Phase 0C.1 - Dialog audit

**Inventory complete, fixes not yet applied.** The application has 57 named secondary forms and four inline forms. Of these 61 definitions, 60 have apparent callers; one looks unused. The main window, Windows file pickers and standard MessageBox prompts are not custom dialogs. Variants of one form count once.

## What players cannot see

| Priority | Rendered evidence | First change to verify |
|---|---|---|
| Blocker | [Repair](before/RepairBuildingDialog.png) shows only the tops of both buttons. [Upgrade](before/UpgradeBuildingDialog.png) cuts through its action text. | Measure the cost and effect rows, reserve a full footer. Show current condition, costs and available stock together, including when unaffordable. |
| Blocker | [Edit NPC](before/EditNPCDialog.png) shows an empty Traits frame. Its content has zero height. The Condition grid gets 58 px; Hunger starts at y=72, followed by Starvation and Rations. | Give both columns usable scrollable bodies. Keep Save and Cancel visible. Check the caster and non-caster variants, including an NPC with several traits. |
| High | [Setup picker](before/ComboBoxDialog.png) places the dropdown and Cancel beyond the right edge. | Size from the prompt and controls, not outer window coordinates. Check all three picker uses. |
| High | [Five long event choices](before/EventDecisionDialog.png) leave most of the story area blank while options 3-5 and Decide later extend to the right. | Stack wrapped choices vertically, share height with the story, and keep deferral visible only when allowed. Test one short choice and a long story too. |
| High | [Available Buildings](before/AvailableBuildingsDialog.png), [Arrivals](before/ArrivalReviewDialog.png) and [Trade Fair](before/TradeFairFocusDialog.png) end their instructions mid-sentence. | Measure wrapped text before assigning list space. Preserve the rule about existing buildings, arrival skill limits and office-level requirements. |
| High | [Payroll](before/ManagePayrollDialog.png) truncates worker names and priorities despite empty space at right. Its three draft controls extend 7 px below their container. [Emergency rationing](before/FoodRationingDialogEmergency.png) clips the lower edge of Apply Changes. | Give columns the spare width. Distinguish editing the selection from committing the whole draft. Keep shortfall, effect and final actions visible at minimum size. |

## Evidence and notation

Source: current WinForms tree including Phase 0B, not the pre-layout HEAD. Enumerated `Form` subclasses, inline construction, nested editors, constructors and modal callers. A constructor reference is evidence of a path, not proof every branch is reachable. The five prior dialogs have [0B evidence](../0B/README.md). No changes to app code, campaigns or catalogs.

[26 PNGs](before/) cover 25 more definitions, including normal and emergency rationing. A local STA harness showed forms with a dashboard owner and captured them via PrintWindow on Windows at 1920 x 1080, 125%, work area 1920 x 1020. Used disposable week-four and shortage data, a farm at 65% condition, five sample arrivals and synthetic long event choices. No actions were committed. Captures assess initial layout, not modal behavior, real owner placement, every tab, keyboard traversal or resizing. Other native displays remain unverified. For ordinary dialogs, a screenshot is not a pass.

**Reading the inventory:** S = short prompt, M = focused task, L = dense management, W = editor workspace. These describe intent, not mandatory sizes. F = fixed, R = resizable. Dimensions are outer pixels unless prefixed `c` for client size; `/` gives explicit minimum, otherwise none declared. A/C = form AcceptButton/CancelButton wiring, `-` = neither, not necessarily a defect. `DM` marks a DM entry or variation. `Seen` = captured here, `Fix` = visible problem, `Check` = source only, `0B` = previously reviewed. The last column identifies the variable content or layout risk to exercise, not a claim of failure unless marked Fix.

## Setup, buildings and projects

| Form | Entry / task | Layout | Keys | Evidence / next check |
|---|---|---|---|---|
| StrongholdSetupDialog | New stronghold | L F 800x600 | AC | Seen: Basic Info only; check roster and resource tabs |
| ComboBoxDialog | Setup building type, status or NPC type | S F 300x150 | AC | Fix: absolute positions exceed client |
| NumericInputDialog | Setup damage/stocks; DM resource adjustment | S F 400x180 | AC | Seen: verify limits and button height |
| TextInputDialog | Rename building, DM password, new catalog type | S F 400x150 | AC | Seen: rename only; check longest prompt |
| AddBuildingForm | Buildings > Add; DM override fields | M F 500x450 or 500x640 | - | Seen: normal empty state; check selected description and DM controls |
| AvailableBuildingsDialog | Tools > Available Buildings | M F c420x520 | AC | Fix: instruction cutoff |
| RepairBuildingDialog | Buildings > Repair | S F 400x200 | AC | Fix: hidden footer |
| UpgradeBuildingDialog | Buildings > Upgrade | M F 400x300 | AC | Fix: clipped action; test many effects |
| MagicAssistDialog | Buildings > magic assistance | M F 520x400 | AC | Check: long caster names and points |
| SelectNPCDialog | Buildings > ambiguous worker name | S F 400x300 | AC | Seen: verify distinguishing details for identical names |
| WorkerAssignmentDialog | Workforce > Manage | L R 1050x650 / 850x550 | AC | 0B: retain two lists |
| ConstructionCrewAssignmentDialog | Build, repair, upgrade or Crew | L R 800x700 / 650x550 | AC | 0B: retain No Crew |
| AvailableProjectsDialog | Buildings or Trade | L R 1150x850 / 950x700 | C | 0B: conditional setup and long descriptions |
| ProjectCompletionDialog | Turn > resolve project | M F c520x340 / 480x300 | A | Check: roll/no-roll variants and outcome text |
| ProjectWorkerAssignmentDialog | No construction site found | M F 500x400 | AC | Inactive candidate; exclude unless a caller emerges |

## People, economy and trade

| Form | Entry / task | Layout | Keys | Evidence / next check |
|---|---|---|---|---|
| AddNPCDialog | DM NPCs > Add | L F 650x700 | AC | Seen: four skill rows at once; balance roster and bio |
| EditNPCDialog | DM NPCs > Edit | L F 940x700 | AC | Fix: inaccessible traits and condition fields |
| BioEditDialog | DM NPCs > Edit Bio | M R 900x700 / 500x400 | AC | Check: long biography and generation tools |
| MagicHealingDialog | Eligible NPC or raid healing | M F 620x520 | AC | Check: both modes, injured roster |
| ManagePayrollDialog | Dashboard or upkeep warning | L R 920x660 / 800x520 | AC | Fix: action strip and names |
| FoodRationingDialog | Dashboard or food warning | L R 950x700 / 900x600 | - | Fix: [normal](before/FoodRationingDialog.png) and emergency footers |
| ShowPayrollPreTurnDialog (inline) | Next Turn > upkeep warning | M F 540xvariable | A | Check: height estimated from newline count, not wrapping |
| ShowPreTurnDialog (inline) | Next Turn > food warning | M F 500xvariable | A | Check: starvation list and subsequent payroll warning |
| TradeDestinationPickerDialog | Establish route > destination | M R 850x550 / 700x450 | AC | 0B: retain availability reasons |
| CustomTradeRouteDialog | Destination > Custom | L R 860x640 / 760x560 | AC | Seen: clarify catalog scope; check grid at minimum |
| TradeMissionCargoDialog | Trade Mission > cargo | L R 1100x700 / 950x600 | AC | 0B: verify totals on later edits |
| TradeFairFocusDialog | Begin Trade Fair | S R 420x360 / 380x320 | AC | Fix: office unlock text cut off |
| DmTradeRouteDialog | DM Trade > Edit route | L R 980x780 / 860x680 | AC | Seen: rates, demand, optional event |
| DmMarketEventsDialog | DM Tools or Trade > Manage events | L R 860x620 / 720x520 | C | Seen: durations and notes |
| MarketEventEditor | Market events > Add | M F 520x360 | AC | Check: event kind and route |

## DM, events and combat

| Form | Entry / task | Layout | Keys | Evidence / next check |
|---|---|---|---|---|
| CustomJournalEntryDialog | DM Journal > Add | M F 480x360 | AC | Seen: check multiline text |
| DmMoraleDialog | DM Tools or Dashboard > Adjust morale | M R 640x560 / 560x480 | AC | Seen: effect buttons tight; check long effects |
| MoraleEffectEditor | Morale > Add effect | S F 420x280 | AC | Check: duration and shift |
| StandingAdjustmentsDialog | DM Tools or Resources > standing income | M R 760x480 / 640x400 | C | Seen: empty list; test long notes |
| StandingAdjustmentEditor | Standing income > Add/Edit | M F 440x420 | AC | Check: duration and signed flows |
| StrongholdEventsDialog | DM Tools > Stronghold Events | L R 760x560 / 640x440 | - | Seen: no active events; test pending choices |
| ArrivalReviewDialog | Stronghold Events > arrival | M R 520x460 | AC | Fix: roster instructions |
| AddSomeone (inline) | Arrivals > Add someone | S F 360x180 | A | Check: absolute positions and name width |
| DepartureDialog | Stronghold Events > Send people away | M R 440x480 | C | Seen: departure reason and checked names |
| EventDecisionDialog | Turn or pending event | M R 640x480 | - | Fix: long choices and optional deferral |
| TableRollPrompt | GameStateService > TableRollDialog.Ask | M F c520x420 or c520x620 | A | Check: custom roll, outcome and forced resolution |
| BonusForm | Table roll > bonus | M F c520x620 | AC | Check: modifiers and long targets |
| TriggerRaidDialog | DM Tools > Trigger Raid | M F 520x620 | AC | Seen: roster quantities; no raid launched |
| RaidEventDialog | Turn > raid | L F 640x640 | A by stage | Check: fixed log, rolls, phase actions |
| CastDefenderSpellsDialog | Raid > defender casting | L F c620xvariable / 640x360 | AC | Check: height grows by caster count; test large party |
| StrikeTrueDialog | Raid > Strike True | M F 460x360 | AC | Check: hero and target list |
| RallyDialog | Raid > Rally | S F 480x250 | AC | Check: explanation and roll |
| HoldTheLineDialog | Raid > Hold the Line | S F 500x250 | AC | Check: long preview and Skip |
| CasualtyHeroicsDialog | Raid > casualties | M F 520x400 or 520x430 | varies | Check: continue versus skip states |

## Editors and nested tools

| Form | Entry / task | Layout | Keys | Evidence / next check |
|---|---|---|---|---|
| BuildingDataEditor | Tools > Building Data Editor | W R 1000x800 | - | Check: manual coordinates and scaling panel |
| TradeDataEditor | Tools > Trade Data Editor | W R 980x720 | - | Check: fixed toolbar and grid |
| FactionEditor | Tools > Enemy Factions | W F 920x600 | AC | Check: populated roster and descriptions |
| EventDataEditor | Tools or Stronghold Events > Edit table | W R 980x760 / 860x640 | - | Check: story, branches and effects |
| EventTagIndexDialog | Event or effect text > tag index | M R c720x520 | A | Check: long tag descriptions |
| StoryConditionDialog | Story or effect text > conditions | L R c760x520 | AC | Check: nested branches and action wrapping |
| EventRowDialogs.Pick (inline) | Add condition or effect | M F 420x520 | AC | Check: long kind names |
| ConditionDialog | Edit condition | M R 560x480 or 640x700 | AC | Check: people variant and vertical scrolling |
| EffectDialog | Edit effect | L R 720x560 base, varies | AC | Check: roll, outline and journal variants up to 800 wide or 720 high |
| ProgressRuleDialog | Edit event progress | M R 520x420 | AC | Check: conditions and rule text |
| EffectGroupsDialog | Manage effect groups | L R 680x640 | AC | Check: many rows and group order |
| EffectGroupDialog | Edit group | M R 560x560 | AC | Check: member effects and conditions |

## Remediation standard

1. Keep the decision, its cost or consequence, and the available actions readable together. Use words for shortages; avoid two ambiguous Apply buttons. Keep mandatory decisions mandatory.
2. Measure wrapped instructions and footers at the effective font. Give lists and stories the remaining space. Scroll vertically inside long bodies, not across a row of choices. Keep simple prompts compact; use owner-aware sizes and meaningful minima for dense forms.
3. Reopen changed forms through their actual callers with empty, typical and long data, and DM variants where applicable. Compare default and minimum screenshots, including an owner near the work-area edge. Check selection, cancellation and relevant shortcuts with disposable data. Never save shared catalog edits during verification.

## 0C.2 remediation (done)

Fixed the confirmed blockers without changing behavior:

| Dialog | Before | After |
|---|---|---|
| RepairBuildingDialog | 400x200 fixed; both action captions clipped | 500x340 resizable (min 440x280); costs say "needed · in stock" and scroll; Repair/Cancel always reachable |
| UpgradeBuildingDialog | 400x300 fixed; costs and effects cramped | 560x540 resizable (min 460x380); level header "Level X -> Y (max N)"; costs sized to content; effects scroll |
| EditNPCDialog | 940x700 fixed; Traits had zero usable height; Condition fields clipped | 1100x870 resizable (min 940x700); Traits checklist restored with hint; Condition fields all visible at default; left column scrolls at the minimum |
| ComboBoxDialog | 300x150; dropdown and Cancel ran past the client edge | 420x190 with wrapping prompt and a proper action row |
| NumericInputDialog | absolute layout, off-center prompt | same structure as ComboBoxDialog |
| AddNPCDialog | 650x700 fixed; ~4 skill rows visible | 780x820 resizable (min 650x620); skills get 55% of the flexible space |
| AddBuildingForm | absolute layout | Verified unchanged in normal and DM modes |

Verification: `artifacts/phase0/runner` `audit2` mode captured default and minimum-size shots (`after/`), METRIC lines confirm sizes, border styles and Accept/Cancel buttons, and no clipped labels or buttons remain except the intentionally scrollable AddNPC skill rows. Build 0 errors / 497 warnings; 821 tests pass.

## 0C.3 remediation (done)

Fixed readability, space management and clarity in the decision and economy dialogs:

| Dialog | Before | After |
|---|---|---|
| EventDecisionDialog | Choices AutoSize-grew horizontally past a 120px strip; "Decide later" hidden behind scrolling; big empty story area | 680x540 resizable (min 560x420); choices are full-width wrapped buttons in a vertical scroll region; story row sized to its content (capped at 3/5 of the window); "Decide later" pinned in a permanent footer and wired as CancelButton |
| ManagePayrollDialog | Names and priorities truncated; bulk buttons clipped 7px under a 44px row | 960x700 resizable (min 800x520); proportional columns via DesktopLayout.Columns; action rows AutoSize; "Check selected" is now "Mark selected for layoff" |
| FoodRationingDialog (both modes) | Bottom confirm controls partially clipped; "Apply" vs "Apply Changes" ambiguous; no Enter/Escape | 980x720 resizable (min 880x600); AutoSize action rows; "Set Rations" (selected NPCs) vs "Confirm Changes" (commit); Accept/Cancel wired |
| AvailableBuildingsDialog | Intro ended mid-sentence | 460x560 resizable (min 420x440); wrapping intro; All/None left and OK/Cancel right in a split footer |
| ArrivalReviewDialog | Explanation cropped | 560x500 resizable (min 480x380); wrapping hint; proportional columns; Add/Remove left, They join/Cancel right; nested "Add someone" prompt gained a Cancel and a structured layout |
| TradeFairFocusDialog | Office-level requirements cut off | 460x400 resizable (min 400x340); wrapping hint; proportional columns |

Verification: `audit3` mode captured default and minimum-size shots (`after/`), including the five-long-choice event, a short event and a mandatory-decision variant. No clipped labels or buttons remain; the event choices scroll vertically when they exceed the region. Build 0 errors / 497 warnings; 821 tests pass.

## 0C.4 remediation (done)

Checked the remaining active paths — combat, magic, project rolls, DM tools, editors and the two inline pre-turn warnings. Most rendered correctly already; the confirmed fixes were small:

| Dialog | Before | After |
|---|---|---|
| RallyDialog | "Let the loss stand" caption clipped inside a 110px button | 500x250; button 140px and repositioned; full caption visible |
| DmMoraleDialog | Add/Remove effect buttons clipped 1px under a 30px row | row height 36px |
| MagicHealingDialog | healer combo showed duplicated pool info truncated at 125% | combo items show the NPC name only; pool numbers stay in the adjacent label |
| DmMarketEventsDialog | fixed columns truncated event summaries | proportional columns via DesktopLayout.Columns |
| PreTurnFoodWarning + PreTurnUpkeepWarning (inline in MainDashboard.PayrollAndRationing) | height estimated by newline count while the body wrapped | measured wrapped height via TextRenderer |

Verified unchanged and compliant: RaidEventDialog, StrikeTrueDialog, HoldTheLineDialog, CasualtyHeroicsDialog, CastDefenderSpellsDialog, MagicAssistDialog, MagicHealingDialogRaid, ProjectCompletionDialog, BioEditDialog, TriggerRaidDialog, DepartureDialog, CustomJournalEntryDialog, StrongholdEventsDialog, StandingAdjustmentsDialog, DmTradeRouteDialog, CustomTradeRouteDialog, SelectNPCDialog, FactionEditor, BuildingDataEditor, TradeDataEditor, EventDataEditor, EventTagIndexDialog.

Verification: `audit4` mode captured all 26 dialogs plus both pre-turn warnings (`after/`). No outside-client overflows; all METRIC fits lines pass. Build 0 errors / 497 warnings; 821 tests pass.

## 0C.5 closeout (done)

Commit/cancel contracts re-verified on every modified dialog: action buttons are AcceptButton and set `DialogResult.OK` only after their work; cancel buttons never mutate state; `EventDecisionDialog`'s `FormClosing` guard still blocks closing a mandatory decision; `StrongholdSetupDialog` callers consume values only on `DialogResult.OK`; rationing "Confirm Changes" is the only path that applies staged ration assignments.

Deferred items (non-blocking):

- `AddNPCDialog._skillsPanel` field is unused (pre-existing CS0169 warning).
- The data editors (Building/Trade/Event) and StrongholdEventsDialog are compliant but could gain richer resizing/maximize behavior later — low impact.
- `StoryConditionDialog` is `internal` and excluded from the capture harness; verify through the event editor during play.
- The food-shortage warning shows a stray "." wrap artifact from its pre-existing message text — cosmetic only.
- Per-dialog keyboard navigation beyond Enter/Escape was not exhaustively audited (consistent with the 0B deferral).

Final state: build 0 errors / 497 warnings; 821 tests pass; 26 before + 68 after screenshots.
