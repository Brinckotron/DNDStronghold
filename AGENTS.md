# Working notes for agents

## Layout

- The app is a .NET 8 WinForms project at `DNDStronghold-WinForms/DNDStrongholdApp/` with no NuGet dependencies.
- `MainDashboard` and `GameStateService` are partial classes split per area (`MainDashboard.BuildingsTab.cs`, `GameStateService.Events.cs`, ...). Keep new members in the matching partial file.
- Saves are `.stronghold` JSON files.

## Build and verify

- `dotnet build` from `DNDStronghold-WinForms/DNDStrongholdApp/` — expect 0 errors and ~545 warnings (mostly nullability; pre-existing).
- `dotnet run -- sim` plays a 30-week scripted game headlessly and writes `sim-week30.txt` next to the exe. Use it to smoke-test rule changes. `p`, `p1`, `d` flags are documented in the README; `sim` is not.
- `dotnet test DNDStronghold-WinForms/DNDStrongholdApp.Tests` from the repo root runs the xUnit suite (~818 tests, no parallelization). Shared fixtures live in `Builders.cs`; `NewHold` always adds a Keep, an auto-created traitless Steward, and zeroed enemy factions — unsuppress/re-power before testing random draws or raids.
- The test project copies the app's `Data/*.json` to `Catalog/` on build, so catalog tests run against the real fixture; app code resolves fixture data from the output `Data/` folder.
- `rg` is not installed on this machine; use `grep -rn`/`find`.

## Conventions to know

- For every new or changed gameplay mechanic, trace what players need to know before a decision, while it is active and after resolution. Update each relevant surface: assignment previews, resource forecasts, project availability and trade guidance, morale and reputation details, and Weekly Reports. Explain costs, blockers, timing and uncertainty using shared rules, without rerolling or mutating state. Keep history tied to recorded facts. Test the explanation against actual outcomes and document applicable surfaces and verification in the handoff.

- `BuildingData.json` is owned by `BuildingTypeService`: it loads once, shares the parsed catalog via `GetBuildingData()`, and persists via `SaveBuildingData()`. Do not read the file anywhere else. The service probes the project's source `Data/` folder first, so the app and the building data editor use the same file.
- Saves are versioned: `Stronghold.SaveVersion` is stamped on save; all old-format fix-ups live in `GameStateService.MigrateSave` (`GameStateService.SaveLoad.cs`). Bump `GameStateService.CurrentSaveVersion` when saved data changes meaning.
- `Random.Shared` is used in ~100 places with no seedable RNG; tests must check ranges or force 0%/100% chances.
- Dice rolls the DM enters come through table-roll prompts; raid detection is deliberately not a roll (stealth vs perception, watchtowers win ties).
- When adding or changing a morale or reputation mechanic, include its player-facing effect in Dashboard > Morale and reputation. Reuse the gameplay calculation in a stateless `IStandingEffect` provider; the app discovers providers automatically. Test the displayed result against the rule. See `PLAYER_EXPERIENCE_BASELINE/4/README.md` for the extension contract.

## Documentation warnings

- `DESIGN_DOCUMENT.md`, `DATA_MODELS.md`, `TECHNICAL_ARCHITECTURE.md`, `UI_MOCKUPS.md`, `IMPLEMENTATION_PLAN.md` describe an abandoned React plan — not this app. Do not trust them.
- `TRADE_SYSTEM_BRIEF.md` and `COMBAT_SYSTEM_BRIEF.md` reflect the real systems but lag the code.
- The event system (conditions parser, 23 effect kinds, story-text templating, editor) is undocumented; it arrived in one large commit ("Event System added") with no design notes.
