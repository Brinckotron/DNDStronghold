# Phase 5 - One campaign across the four player-facing systems

Real WinForms controls, 1920 x 1080 at 125% (120 DPI), working area 1920 x 1020. The 15 images follow a single disposable campaign, not a UI redesign. Checked 1200 x 800, 1440 x 960, maximized and restored views. No gameplay, UI, save schema or catalog edits in this phase.

## Walkthrough

1. Use the populated long-name fixture with a three-week Millcreek route, 400 food, 50 morale plus Hospitality (+3 for five weeks), and reputation 10. Advance to week 1 and save a checkpoint. Gold is 526; the recorded outlook is +26/wk.
2. [Remove a merchant from the Trade Office](01-preview.png). Wages drop by 1 but net gold drops by 11/wk. Escape leaves the entire serialized hold unchanged. Repeat, verify the same preview and commit. [Resources](02-resources.png) and its [forecast](02-resources-forecast.png) show +42 production and -27 costs, net +15. [Latest report](03-latest.png) retains the completed turn's +26 and projects 541 using the [live +15](03-latest-forecast.png).
3. [Dispatch](04-dispatch.png) one remaining merchant through Trade. Use 12 gold out and 12 gold requested back to isolate the one-time charge from price changes, not as a profitable trade. Stock drops once to 514. [Trade](05-away.png) disables repeat dispatch. [Resources](06-scheduled.png) and [forecast](06-scheduled-forecast.png) show +3/wk, matching the further -12/wk preview. The 12 expected in three weeks is separate and subject to loss.
4. Advance. [Week 2](07-outcome.png) records 514 + 30 - 27 = **517**, matching the forecast. [Live outlook](07-outcome-forecast.png) now projects 520 with cargo two weeks away. [Morale](08-morale.png) shows 53, Hospitality with three weeks left, and the recorded 53 to 53. The merchant on the caravan counts as away; the released worker does not.
5. Save to another file, load the checkpoint, then reload week 2. Compared week, morale, reputation, timed effects, resource amounts/rates/sources, reports, routes, NPC assignments, building crews and projects. All matched. Resource breakdown row IDs are regenerated on refresh; compared the underlying source IDs, names, types, amounts and direction instead. Rechecked crew absence and [occupied route](09-restored.png).
6. With DM mode on, select [week 1](10-archive.png). [Archived forecast](10-archive-forecast.png) uses 526 and +26/wk, projecting 552, not the live 517 and +3. No live cargo, route link or management buttons. Each forecast returned focus to the list and left the serialized hold unchanged.

## Scope and checks

- The desktop harness used the dashboard's `AdvanceWeekWithEvents` path, not the confirmation prompt, and game save/load commands rather than file pickers. Random settlement/market events were suppressed and faction power set to zero for reproducible arithmetic. No interactive raid or decision occurred. Other DPI configurations, mixed displays and exhaustive keyboard coverage remain unverified.
- `dotnet build --no-incremental`: 476 warnings (unchanged), zero errors. `dotnet test DNDStronghold-WinForms/DNDStrongholdApp.Tests`: 883 passed, zero failed or skipped.
- Ran the built DLL with `sim` in a separate output copy with Data, preserving the existing simulation file. Reached week 30 without exceptions, including one scripted raid and successful, partial and lost caravans. These random results are not balance guarantees.
- Future changes follow the cross-system rule in `AGENTS.md`: check relevant explanations before a decision, during its effects and after resolution against the actual rules and saved facts.
