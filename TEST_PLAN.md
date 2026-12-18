# Unit Test Plan

Status: planned, not implemented. Nothing in this plan has been written or run yet.

The plan comes from reading the rule code in `DNDStronghold-WinForms/DNDStrongholdApp/`
(all of `Services/` and `Models/`). The UI was not read for rules.

## 1. What gets built

- **Project:** `DNDStronghold-WinForms/DNDStrongholdApp.Tests/`, next to the app folder, not
  inside it (the app would otherwise compile the test files).
- **Framework:** xUnit, targeting `net8.0-windows` with Windows Forms enabled so it can
  reference the app project.
- **Packages:** `xunit` 2.9.2, `xunit.runner.visualstudio` 2.8.2, `Microsoft.NET.Test.Sdk`
  17.11.1. Needs a NuGet download, not yet tried on this machine.
- **Solution file:** `DNDStronghold-WinForms/DNDStronghold.sln` holding both projects.
- **Run command:** `dotnet test` from `DNDStronghold-WinForms`.
- **Size:** roughly 320 tests in 21 files (an estimate).
- **App changes:** the test project itself needs none. The bug fixes in section 6 are
  separate, small app changes.

## 2. How the tests are set up

- **Frozen rule data.** Rule tests run against a small fixed copy of the building, event and
  trade files kept in the test project (`Fixtures/Data/`). Rebalancing a building in the
  editor does not break rule tests.
- **Live data checked separately.** Group N reads the real `Data/*.json` files (linked into
  the test output under `Catalog/`) and checks they are well-formed.
- **Fixture placement.** The app reads data from a fixed `Data/` folder next to the
  executable. A build step in the test project copies the frozen files there after the
  build, so they always win over the copies that come with the app reference.
- **No writes to real data.** Tests never call `Save` on `EventCatalogService`,
  `TradeDestinationService` or `BuildingTypeService`.
- **One at a time.** `GameStateService` and the catalogs are single shared instances, so
  test parallelism is switched off for the whole assembly.
- **Turn-level rules** (hunger, morale, bankruptcy, weekly report) are private. They are
  tested by building a small stronghold with `CreateNewStronghold(...)`, advancing a week,
  and checking the result. Setup for these: `AskTableRolls = false`, random events paused,
  the default Bandits faction set to power 0, morale kept in the Fair band (41-60) so
  production has no random morale swing.
- **Shared helpers:** one builder for strongholds, NPCs and buildings, so each test reads as
  "given this, expect that".

## 3. How randomness is handled

The dice cannot be fixed without changing the app (about 100 `Random` calls). Each random
rule gets one of three treatments:

| Treatment | Used for | Example |
| --- | --- | --- |
| Exact | The deterministic part of a random rule | A Hardy NPC's recovery threshold is 30, a Frail one's 10 |
| Forced | Rules where the chance can be set to 0 or 100 | An event with 100% weekly chance and one candidate is drawn |
| Bounds | Everything else | Construction XP is always 5-10; a raid at power 2 has 14-24 troops |

Rules that can only get bounds, not exact checks:

- raid casualty counts and injury severity
- caravan loss odds
- starvation abandonment (10% a week)
- morale production bonuses and penalties
- price drift jitter
- random trait assignment
- event casualties and random damage amounts (unless a chance is set to 0 or 100)

## 4. Test catalogue

### A. Projects (`ProjectResolutionTests`)

- Difficulty DCs: 8, 11, 14, 18, 22, 26.
- Result tier from roll + bonus - DC: 10 or more Exceptional, 0 or more Success, -4 or more
  Partial, otherwise Failure.
- Yield multipliers 1.5 / 1.0 / 0.6 / 0.25, rounded up, empty entries dropped.
- Worker bonus: first listed skill counts in full, later skills at half (rounded down).
- Team bonus: best worker, +1 per other worker with the primary skill, + building level - 1.
  No workers: building level - 1.
- A project's own bonus skills override the building's skills.
- Trade Fair gold: 5 + 4 x best Trade + 2 per other trader + 5 x level + reputation (capped
  at 30), never below 1.
- Trade Fair focus: Food, Stone, Wood from level 1; Iron level 2; Luxury level 3. Amounts
  stay in range (Food 10-15, Stone and Wood 5-10, Iron 1-3, Luxury 0-2).
- A required roll that was never entered counts as 1. A skipped optional roll is a Success.
  A project with no roll is a Success.
- Project XP: 8-15 primary, 3-10 secondary, none while starving.
- Mishap wording for Partial and Failure; cost list formatting ("None" when empty).

### B. Project lifecycle (`ProjectLifecycleTests`)

- Time remaining drops by one a week and queues completion at zero.
- Sick, injured, dead or departed workers do not count. Too few workers stops the project
  and keeps the cost spent.
- Finishing grants the yield, writes the journal entry, adds the project to the current
  weekly report, and clears the project.
- Repeating projects re-pay the cost, drop missing workers, and stop when cost, workers or
  the building are unavailable. A stop writes its reason.
- Establish Trade Route: opens a route at the rolled quality; returns the cost when the
  destination is gone or a route is already open.
- Trade Mission: lost, partial and full outcomes set the tier and summary.

### C. Buildings (`BuildingConstructionTests`, `BuildingProductionTests`, `BuildingUpkeepTests`)

- Construction points per worker: 1 + Construction skill, Strong +1, Weak -1, never below 1.
- Crew is capped at 5. Crew and regular workers both count.
- Planning starts building when someone is assigned, and the first week's points count.
- Completes when points reach the requirement. Weeks remaining round up.
- Repair costs 50% of construction cost (rounded down) and restores condition to 100.
- Upgrade costs 50% + 10% per level, needs a worker and a level below max, and raises level
  and worker slots on completion.
- Damage: condition floors at 0. Below 50 a Complete building becomes Damaged and its
  project is cancelled, except a caravan already on the road.
- Production: per-worker value x hunger (Hungry half, Starving none) plus skill x bonus.
  Starving halves the skill part. Strong/Weak +/-25% on physical skills only. Rounded down.
- Workers on a project produce nothing. A non-functional building produces nothing.
- Upkeep: none when unstaffed. Otherwise base + production upkeep (rounded up per worker
  group) + salaries. Under construction: salaries only.
- Salary: half the worker's highest skill, rounded up, minimum 1 (see bug 1 for traits).
- Keep gating: required Keep level, the DM's allowed-buildings list, Keep always offered,
  a Keep still under construction counts as level 0.
- Adding a building deducts its cost (or not, when waived). Cancelling is allowed only in
  Planning (see bug 3 for the refund).
- Weekly XP: construction work 5-10 Construction and 3-7 Labor; functional work 5-10
  primary, 0-10 secondary, 0-5 tertiary; none for starving or project workers.
- Assigning workers replaces the previous crew but never removes the Keep's Steward.
- A new stronghold always has a Keep with a Steward.

### D. NPCs and traits (`NpcSkillTests`, `TraitTests`, `NpcHealthTests`)

- Starting skill and specialisation per NPC type (nine types).
- Level-up at (level + 1) x 100 XP, carrying over the specialisation share.
- No XP once total skill levels reach 10 (see bug 6 for the per-skill cap).
- Quick Learner x1.5, Slow Learner x0.5 (never below 1).
- Food need 2, Glutton +1, Nibbler -1 (never below 1).
- Opposed trait pairs (six pairs) and conflict detection.
- Injury roll shift: Hardy -10, Frail +10, kept within 0-99.
- Sickness chance: Hardy -10, Frail +10, kept within 0-100.
- Recovery thresholds: sickness and light injury 20 (Hardy 30, Frail 10); grave injury 10
  (Hardy 15, Frail 5); never below 3.
- Grave injury death window 5 (Hardy 3, Frail 8). Sickness death chance 2 (Hardy 1, Frail 4).
- Charismatic/Shy shift Trade and Connections by 1 but never lift a zero.
- Strong/Weak multipliers apply to the six physical skills only.
- Any health state makes an NPC Unavailable. Duplicate states are not added. Otherwise
  status follows the assignment.
- Faith and Arcana count only with the Spellcaster flag. Heal and spell points are the
  skill level minus points used, and reset each week.
- Trait assignment never gives an opposed pair and never touches an NPC who has traits.

### E. Hunger (`HungerTests`)

- Ration consumption: full, half (rounded up), none.
- Full rations restore Well Fed and reset progress.
- Half rations: Hungry, progress +1 a week, and **never Starving** (intended: they stay
  weak, shown by halved base output, but do not starve).
- No rations: Hungry, progress +2 a week, Starving at 4 (after two weeks).
- Starving: no base production, no XP, baseline morale -2 and weekly morale -1 per person.
- An NPC who abandons is removed from every building and project, and morale drops 4.

### F. Economy and bankruptcy (`UpkeepTests`, `BankruptcyTests`, `ResourceTests`)

- Weekly change applies production minus consumption and never goes below zero. Treasury
  mirrors gold.
- Materials (wood, stone, iron, luxury) are reserved in priority order: food buildings,
  basic materials, valuables, other. A building's own output can fund later ones.
- A building short of materials is shuttered: no production, no upkeep, journal line.
- Payroll: available = gold + production; needed; shortfall.
- Layoff order: lowest priority first, then highest salary, then name. Steward and away
  workers are protected.
- Automatic cuts take shuttered buildings first and stop as soon as the bill is covered.
- Laying off a worker removes them from buildings, crews and projects.
- Bankruptcy starts when nobody is left to cut and gold cannot cover the Keep; ends when it
  can, including straight after a DM gold top-up.
- While bankrupt one NPC leaves each week: never a hero, the Steward, or someone away;
  unassigned first, then cheapest, then by name.
- Standing income and upkeep: applied weekly, count down, expire with a journal line, or
  last until removed.

### G. Morale and time (`MoraleTests`, `CalendarTests`)

- Status bands at 81, 61, 41, 21.
- Baseline: 50 - 2 per starving NPC + building bonuses + temporary effects, within 0-100.
- Drift toward baseline by at most 3 a week, -1 per starving NPC.
- A morale hold stops drift, counts down, and announces its end.
- Fixed changes: death -5, abandonment -4, raid -5, mission +10 / -5, feast +10. Always
  within 0-100.
- Temporary effects apply at once and reverse exactly what they applied when they end.
- Event morale lands after the weekly drift, and the journal shows the final value.
- Season changes every 13 weeks. The year advances on return to Spring.

### H. Trade (`TradeRateTests`, `TradeMissionTests`, `TradeRouteTests`, `TradeMarketTests`)

- Base values: Food 1, Wood 2, Stone 1, Iron 2, Luxury 4.
- Settlement modifiers (buy/sell): Village 0.85/0.80, Town 1/1, City 1.15/1.05,
  Castle 1.10/1.20. Specialty: buy x0.8, sell x0.7.
- Founding quality (buy/sell): Exceptional 1.20/0.85, Success 1/1, Partial 0.85/1.20,
  Failure 0.65/1.40. Minimum rate 0.15.
- Buy rate: demand x1.4, demand spike x1.5, reputation +1% a point up to 20%, +3% per best
  Trade level, +1% per extra trader.
- Sell rate: surplus x0.6, never below 0.15, zero for goods the town does not sell.
- Expected return splits outbound value evenly and rounds up. A positive total never
  rounds to 0. Balanced-transaction check.
- Return packing: short stock is paid in gold, then unpaid cargo comes back, with a note.
- Loss fractions applied correctly (rounded up). The odds themselves are bounds-only.
- Route creation from a destination. One caravan per route. Quarantine blocks caravans.
- Reputation gate and DM waiver.
- Settlement stock: production and consumption by settlement size, cap at twice typical,
  drought cuts food production to 15% and stock to 20%.
- Caravans add what they sold to the town's stock and remove what they bought.
- Market events: countdown, until-removed, collapse sets Failure rates, guild favour sets
  Exceptional rates.
- A held market does not drift. Gold is always rate 1.
- A route cannot be closed while a caravan is using it. A lost route frees itself when its
  project is gone.

### I. Combat (`DefenseTests`, `RaidPartyTests`, `RaidRoundTests`, `RaidOutcomeTests`)

- Building defence by level (highest entry at or below the level); none while Planning or
  Under Construction; halved below 50% condition, zero below 25%.
- Fighter value: 0.5 + Combat + spellcasting. Starving or lightly injured halves the skill
  part. An unskilled impaired NPC does not fight.
- Sick, gravely injured and away NPCs (caravan, reconnaissance, mission) do not fight.
- Perception: 1 + Perception per lookout, tripled on Patrol, plus event modifiers. Each
  lookout counts once.
- Troop catalogue and cost (strength + hit points).
- Raid frequency 2 / 3 / 5 / 7%, doubled by an outpost, zero at power 0.
- Party building: budget by power and goal, 6 + 4 x power to 12 + 6 x power units, magic
  cap 1 / 2 / 3, power 1 excludes Tank, Cavalry, Arcane and Heavy Infantry.
- Stealth: -1 per 3 troops over 5, rounded up. Outpost intel adds stealth.
- Surprise when stealth beats perception. Building defence is ignored in round 1 of a
  surprise.
- Round totals, margin, tie. Rolls kept within 1-100.
- Raider losses are at least the fixed part of the table for the margin (with no casters
  on either side).
- Goal progress when attackers win: Pillage per 5 margin, Raze per 10, Capture per 15,
  Scout per 20 (max 3), at least 1. None under Hold the Line.
- Raid end: raiders wiped; Pillage flees at 50 x power gold of loot or half dead; Capture at
  the captive limit or two-thirds dead; Scout after round 2; Raze runs up to 10 rounds;
  others up to 5.
- Spoils are kept only if raiders escape alive. Otherwise captives return.
- Loot values: Gold 1, Food 0.5, Iron 2, Luxury 3.
- Raid intel creates an outpost, then strengthens it.
- Heroic acts: once per hero per raid. Strike True removes 1 HP. Rally only before
  casualties are counted. Interpose moves a wound to the hero.
- Defender spell costs and Arcana requirements (1/1, 2/2, 3/3, 3/3).
- A faction named "Bandits" never fields Divine troops. Power is kept within 0-5.

### J. Magic (`MagicHealingTests`, `MagicAssistTests`)

- Heal costs: light 1 point; grave or sick 3 points and 10 gold.
- Sickness cannot be cured mid-raid. Healing a grave wound clears a light one too. No gold
  means no heal. A healer who is away cannot cast.
- Assist: 5 points per increment; capacity is the casters' levels minus pledges; a pledge
  is lost (not refunded) if the caster leaves the building.
- Assist is offered only during Planning, construction, repair or upgrade.
- Estimated weeks remaining with and without a pledge.

### K. Table rolls (`TableRollTests`)

- Each bonus kind: flat, best skill, crew, workers, project, building level, morale band,
  reputation band.
- Morale bands at 20 / 40 / 60 / 80 give -2 to +2. Reputation bands at 10 / 20 / 40 give
  -1 to +2.
- Half option. Unmet conditions give 0 and are labelled "(not met)".
- Empty bonuses are dropped. DC kept within 0-200.
- Face kept within the die. Success when the total meets the DC. Unattended rolls use 10
  (d20) or 50 (d100).
- Result sentence wording.

### L. Event rules engine (`EventConditionTests`, `EventBranchTests`, `EventTextTests`, `EventDrawTests`)

- Every condition kind (22), each comparison (equal, not equal, greater, less, at least, at
  most, odd, even, range) and "not".
- Joining with and / or / nand / nor / xor, with parentheses.
- A chance is rolled once and remembered. A skipped side is never rolled. 0% fails, 100%
  passes.
- Progress tests are skipped when no progress is supplied.
- People counting by type, place, health, skill, level and trait. The dead count only when
  asked for.
- "Standing" buildings (complete, damaged, repairing, upgrading) versus "ready" buildings
  (complete, damaged).
- Eligibility: disabled, zero weight, already running, already pending, no matching
  settlement, conditions not met. The "why not" message for each.
- Weekly draw: nothing at 0%, no duplicates, at most three, raids included by weight.
- Effect branches: first matching if / else if / else; nested branches; shared groups;
  comment rows skipped; branches that test a roll or a named building wait until it exists.
- Story text: every tag and its fallback wording ("a building", "someone", "no one", "a
  village"); lists joined with "and"; numbered tags; unknown or out-of-range tags left
  alone.
- Progress blocks `[0]...[/0]`; `[if]...[else if]...[else]...[/if]` including nesting; an
  unreadable condition leaves the text as written; blank lines tidied.
- The condition phrases used in the real `EventData.json` all parse.

### M. Event effects and lifecycle (`EventEffectTests`, `EventLifecycleTests`, `EventEditorLogicTests`, `EventMigrationTests`)

Effects, one or more tests per kind (23 kinds):

- **Morale, Reputation:** applied with the journal line; reputation never below 0.
- **Resource:** gains and losses; a loss can empty a store ("was already gone"); Treasury
  follows gold.
- **Affordability:** if a cost cannot be paid and the batch is not losses-only, the whole
  batch is skipped with "The hold cannot pay."
- **Damage:** picks a standing building (optionally by type), never the same one twice,
  reports "out of service" below 50, abandons its project, frees its trade route; reports
  when no building qualifies.
- **Casualties:** pool by group (everyone, guards and militia, assigned workers), heroes
  excluded, "only from damaged buildings" option; with a 100% chance each outcome (killed,
  gravely injured, lightly injured, sick) applies.
- **Heal:** named target, target gone, target not hurt, random target, nobody to heal;
  clears grave and light wounds; restores a hero's hit points.
- **Offer:** bought when affordable, refused when not, never for gold itself.
- **Open route / open named place:** fee paid; refused when already open, reputation too
  low, fee unaffordable, or no settlement; "*" picks the first available settlement.
- **Waive place:** the named settlement becomes tradable; reports when none was named.
- **Arrivals:** fixed count and type, leader, title, level, skill floor (kept within 0-5),
  spellcaster options; the "leaves and starts another event" path at 100%.
- **Add tag / remove tag:** no duplicates; matching ignores capitals and spacing; "Marked"
  lines hidden from players.
- **Perception, weekly morale, weekly resource:** stored on the running event; a choice
  can change them on an event already running.
- **Sickness:** heroes and the already sick are skipped; reports when nobody new is found.
- **Discovery:** at 100% the crime line, morale and reputation changes, culprit and link
  text appear; at 0% nothing.
- **Same kind twice:** two morale, reputation, damage, casualties, heal, offer or
  open-route effects in one batch do not add up; the last one applies (intended).
  Resources and tags do add up.
- **Follow-up, Progress, Table roll, Comment, Journal:** follow-ups are queued; the last
  progress row wins; effects stop at a table roll, then continue with its success or
  failure effects; comments do nothing; journal rows add their text.

Lifecycle:

- Trigger; refuse when already running; an event with choices becomes a pending decision.
- Pending decisions age each week and add a dated line to the same journal entry.
- A decision is forced the turn its waiting limit is reached. Pending title wording.
- Resolve a choice; a choice that leaves the decision open; choices hidden when their
  condition or building requirement fails.
- Automatic resolution prefers a decline / refuse / turn away choice.
- Ongoing effects run each later week; duration counts down; until-removed; DM ends an
  event; follow-up events; pausing the random table.

Editor logic (pure code behind the event editor):

- Outline lines for effects, if / else if / else, braces, and multi-test conditions.
- Insert if, insert else if / else (an else stays last), place an effect, remove a line
  (children move up to the parent).
- Indent, outdent and move for effects, tests and whole chains.
- Wrap in parentheses, extend the wrap, unwrap.
- Old-style ordering and explicit ordering give the same outline.

Migration:

- An old-format event (flat fields) is converted to condition and effect rows once.
- An old single follow-up becomes a follow-up list.
- Values are kept in range (weight, duration, perception -20 to 20, percentages 0-100).

### N. Data, saves, journal and report (`CatalogIntegrityTests`, `SaveLoadTests`, `WeeklyReportTests`, `JournalTests`, `BioGeneratorTests`)

- Buildings: slots for every level, valid skill and resource names, valid project settings,
  exactly one central building.
- Events: unique ids, follow-ups and leave-events point at real events, all condition text
  parses, building, NPC type and destination names exist, choices have ids.
- Trade destinations: unique ids, rates not negative, distance at least 1.
- Names and bio data non-empty. The test stronghold file loads.
- Save then load gives the same stronghold.
- An old save with missing fields loads with defaults (factions, skills, lists, the old
  single pending event).
- Weekly report: one per turn; week, year, season; morale and population before and after;
  hungry and starving counts; departed names; completed work.
- Weekly report resources: previous and current amounts, produced, consumed, breakdown;
  gold income and expenses match the gold line; outlook never below zero.
- Weekly report upcoming completions: construction, upgrades, projects (and "ready to
  resolve"), missions (see bug 8 for repairs).
- Weekly report journal list: entries written during the turn, including pre-turn raids,
  and older entries updated during it.
- Journal: "Marked:" and "Mark removed:" lines hidden outside DM mode; kind labels; kind
  groups, including the title-based "People" grouping.
- Generated bios have no unfilled placeholders and reproduce from saved indices.

## 5. Not covered

- The main window and the dialogs. They cannot be driven from tests.
- The scripted player in `PlayerSimulation`.
- Missions. The model exists but nothing uses it yet; test it when the feature is designed.

## 6. Bugs found while planning

Found by reading the code, not by running it. Each fix is test-first: write the test for
the intended behaviour, see it fail, fix, see it pass.

| # | Problem | Ruling | Intended behaviour to test |
| --- | --- | --- | --- |
| 1 | Expensive and Charitable traits do not affect payroll. Their +/-1 gold goes into `NPC.UpkeepCost`, which is never charged; payroll uses `UpkeepService.WorkerSalary`. | Bug | Salary is half the highest skill rounded up, then Expensive +1, Charitable -1, never below 1. Payroll, layoff order and bankruptcy all use it. |
| 2 | `Building.StartRepair` and `StartUpgrade` multiply the stored work requirement and never restore it, so each repair or upgrade makes later ones need less work. | Bug | Repair work is the building's base requirement x damage share. Upgrade work is the base x (50% + 10% per level). Repeating either does not shrink the base. |
| 3 | `CancelBuildingConstruction` always refunds the full cost, even when the DM added the building with costs waived. | Bug | Cancelling refunds exactly what was paid: the full cost normally, nothing when it was waived. |
| 4 | A faction set to "Very Rare" is rewritten as "Custom 2%" by `EnemyFaction.Normalize`: the old-save conversion treats the current value 2 as an old number. The raid chance stays 2%; the label is wrong. | Bug | A Very Rare faction stays Very Rare however often it is tidied. A genuine old save (3 / 5 / 7 / 10) still converts to the right tier. |
| 5 | Half rations never lead to starvation. | Intended | Tested as is (group E). |
| 6 | No per-skill cap; only the total of 10 is enforced. | Bug | A skill stops gaining at level 5. The total cap of 10 stays. |
| 7 | Two effects of the same kind applied together do not add up. Morale, reputation, damage, casualties, heal, offer and open-route effects are stored one per batch, so only the last one counts. Resources and tags do add up. | Intended | Tested as is (group M): with two such effects in one batch, only the last applies. |
| 8 | The weekly report shows repairs as 0 weeks remaining. It reads `RepairTimeRemaining`, which is never updated; repair progress is tracked in `ConstructionTimeRemaining`. | Bug | A building under repair appears in upcoming completions with its real weeks remaining. |

## 7. Order of work

1. Project, solution, packages, fixture copy step, one passing test.
2. Shared builders.
3. Groups A, D, G, K, and the rate tests in H (pure calculations).
4. Groups C, F, J, and the rest of H.
5. Groups B, E, I (turn-level and raid).
6. Groups L and M (events).
7. Group N.
8. Bug fixes 1, 2, 3, 4, 6, 8, test-first, one at a time.
9. `AGENTS.md` note on how to run the tests.

Each step ends with the full suite passing, so work can stop after any step and still leave
something useful. While a bug from section 6 is unfixed, its intended-behaviour test is
marked skipped with a note, and un-skipped by the fix.
