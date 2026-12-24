# Phase 4 - Morale and reputation

## Adding effects

New positive building morale bonuses, timed bonuses, recurring event morale and catalog destination requirements already use live collections. Changes to the existing odds, bands and trade calculations feed the view through shared rules.

For a new mechanic (for example, Keep defense based on morale):

1. Put the calculation in a pure gameplay rule. Use it both where play resolves the bonus and where it is described. Never roll, spend, advance, fill missing save fields or call a state-writing getter from the explanation.
2. Extend an existing provider or add a concrete, stateless `IStandingEffect` with a public parameterless constructor in the app assembly. `Describe(Stronghold)` yields `StandingSection` values: tab, sort order, heading and player-facing text. Explain units, conditions, caps and uncertainty. Do not expose private notes or hidden event triggers.
3. `StandingDetails` discovers providers once and reads them afresh on each open. The form renders every returned section, including those below the fold. No form edit or registration list is needed. Arbitrary new gameplay code cannot be inferred without a description.
4. Test the gameplay and displayed values together at boundaries. See `StandingDetailsTests.FutureKeepEffect` for a test-only provider discovered in a separate assembly, not a shipped bonus. Check both tabs at minimum size and assert the serialized hold stays unchanged.

## Verification

- Non-incremental build: 476 warnings (same count as Phase 3), no errors. Full suite: 883 passed, none failed or skipped. Isolated output copy with Data and `sim`: reached week 30, no exceptions.
- 26 new cases cover status vs roll thresholds, production odds, separate trade caps, actual fair yield, held starvation and drift, event order, clamped expiry, saved report values, open/pending/waived/tied/no remaining locks, purity and extension discovery.
- Real WinForms controls in a disposable populated hold, 1920x1080 at 120 DPI, 1920x1020 working area. [Before](before) and [after](after): 1200x800, 1440x960 and maximized Dashboard; normal and minimum picker and details. Resized, maximized and restored dialogs.
- [Fair morale at 60](after/fair-morale.png): no production change, +1 configured band. [Held morale](after/held-morale.png): starvation, feast expiry and weekly rain. [Tied requirements](after/held-reputation.png) and [waived picker](after/picker-waiver-small.png) use in-memory fixture thresholds only. [Scrolled](after/scrolled.png): 20 long effects followed by the recorded turn, Close remains reachable.
- Tab, Space, Enter, Escape, focus return, DM visibility, edit refresh, save/load, week advance, Trade and rations navigation, picker and nested custom cancellation checked. Compared serialized state around both details visits, including a deliberately stale baseline. No private descriptions rendered.
- Other displays and mixed DPI not exercised. Decision refresh uses the existing game-state notification path; no separate live decision walkthrough in this batch. Phase 5 integration remains pending.
