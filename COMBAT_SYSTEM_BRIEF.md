# Combat System — Design Brief

Handoff notes for whoever builds the combat / defense mechanics. Written after a
content review of every building project, and after the trade system landed. This
document is the starting point — treat the DM's quoted notes as the requirement.

Companion file: `StrongholdContentReview.xlsx` in the repo root. The **Projects**
sheet holds the Watchtower and Barracks rows (with the DM's notes). The **Events**
sheet has suggested Threat and Crime events; none of those have been approved yet.
The **Table Resolution** sheet holds the shared rules every project obeys.

> **Warning about the other design docs.** `DESIGN_DOCUMENT.md`, `DATA_MODELS.md`,
> `BUILDING_NPC_DETAILS.md` and the rest describe an earlier React/TypeScript plan
> that was abandoned. The real application is the .NET 8 WinForms app under
> `DNDStronghold-WinForms/DNDStrongholdApp/`. Don't follow the old docs for costs,
> production, or "military strength" numbers.

---

## 1. The point of the app

This is a DM's tool for running a stronghold in a live D&D campaign. It is not a
self-contained management game, and it is **not a battle simulator**. Party combat
at the table stays at the table. What this system has to do is:

- give the stronghold a **Defense** value that raids and other external threats
  can read
- let Watchtower **Patrol** generate that Defense while it runs
- let the Barracks **train** militia (Combat XP) and keep **internal order**
  (a different project — see §3)
- when a threat fires, resolve losses against Defense, then hand the DM a
  scene if the party is home

A raid that always subtracts exactly 15% of stored gold is a ledger line. A raid
whose severity is rolled against current Defense, that can injure named NPCs,
and that the party can ride out to answer is a session.

---

## 2. What already exists (do not rebuild this)

Trade shipped the **project lifecycle**. Combat is the next consumer of that
engine, not a second copy of it.

- `GameStateService.ProcessProjects()` decrements `TimeRemaining` each week.
- `DrainPendingProjectCompletions()` / `FinishProject()` resolve a finished
  project. Trade Fair, Trade Mission, and Establish Trade Route have named
  branches; everything else goes through `ResolveGenericProject` (roll +
  graduated yield + journal + skill XP).
- `ProjectCompletionDialog` asks for the d20 total at completion.
- `AvailableProjectsDialog` is the launch dialog (workers, difficulty,
  commission, and extra prompts).
- Project data is now **data-driven**. `Commands/Commands.cs`
  `CreateProjectFromInfo` reads `durationWeeks`, `initialCost`, `outcomeType`,
  `roll`, `minWorkers` / `maxWorkers`, `setupPrompts`, `bonusSkills`,
  `successYield` from `Data/BuildingData.json`. The old hard-coded switch
  statements for cost/duration are gone.
- Shared resolution lives in `Services/ProjectResolutionService.cs`: bonus
  formula, difficulty DCs, result tiers, yield scaling, project skill XP.
- Types live in `Models/ProjectResolution.cs`: `ProjectOutcomeType`,
  `ProjectRollMode`, `DifficultyTier`, `ProjectResultTier`.

Pattern to follow: add a named branch in `FinishProject` (or a
`CombatService`) for projects whose effect is not "scale `successYield`".
Do not invent a second weekly tick.

---

## 3. The design so far, in the DM's words

These are verbatim from the review. Treat them as the requirement.

### Patrol (Watchtower, approved)

> This will be an in-app only benefits. No resource or reputation gains,
> instead it will raise the defense level of the stronghold for the duration
> of the project. We have not yet worked on threat events, but there will be
> raids and other kinds of conflict, and patrols will help defend against
> that, maybe even prevent a possible surprise effect from them. But we will
> design this later. No roll needed. Also patrols should last only 1 week.

A later note:

> the amount of Defense points granted while the project is active will be
> dependant on Perception (main) and survival (secondary) so add this back
> in bonus.

### Military Training (Barracks, approved)

> It's only in-app. No table benefits. There should be a small chance of
> accident where one of the trainees is injured. Also, I feel like instead
> of gaining a flat amount of Combat XP, it should scale based on the level
> of the barracks and the level of the trainees. Meaning the higher level
> the barracks is, the more xp it grants, but the higher level the trainee,
> the less xp it gains. This way, you won't train super high level militias
> too fast. Lastly, price should be in gold and iron, not food, and the
> amounts based on the number of trainees and their current combat skill
> level.

### Extra Guard Duty (Barracks, approved — *not combat*)

Renamed from "Guard Duty". Quoted here so you do **not** fold it into
Defense or raids:

> should be renamed to Extra Guard Duty. Should prompt for how many weeks
> (1 - 4) on setup. Should allow from 1 to 3 assigned workers, and cost gold
> based on how long and how many workers. Should lower chances of criminal
> events (based on perception skill, not combat) and raise morale by a small
> amount for the duration. not related to external threats, instead serves
> as a mean to keep order in the stronghold. in-App only.

### Rejected — do not implement

- Barracks **Advanced Combat Training** — delete from `BuildingData.json`
  when you touch that file.
- Chapel **Craft Lithugical Accessories**, Library **Advanced Research** —
  also rejected; not your job unless you are already editing that JSON.

---

## 4. The split you must keep

Two Watchtower / Barracks decisions produced a clean line. Do not blur it.

| | **Patrol** | **Extra Guard Duty** |
| --- | --- | --- |
| Building | Watchtower | Barracks |
| Against | External threats (raids, warbands) | Crime inside the walls |
| Stat it feeds | **Defense** (new) | Crime suppression (new) |
| Skill | Perception + Survival | Perception, **not** Combat |
| Duration | 1 week | DM picks 1–4 weeks at launch |
| Workers | Normal assignment | Locked to 1–3 |
| Roll | None | None |

If you build a raid that gets weaker because Extra Guard Duty is active, you
have the split wrong. If you build a theft that gets weaker because Patrol is
active, you also have it wrong.

**Combat work is Patrol + Defense + Threat resolution + Military Training.**
Extra Guard Duty and Crime events are a sibling system. Implement them only
if the DM asks you to in the same pass; otherwise leave hooks (a
`CrimeSuppression` value, or "is Extra Guard Duty active?") and stop.

---

## 5. What "Defense" has to be

`Stronghold` has no Defense field today (`Models/Stronghold.cs`). It needs
one. The review never fixed a formula; the constraints are:

- It exists only while a Patrol is active, then drops when the project ends
  (or at the end of that week — confirm with the DM).
- Magnitude comes from assigned workers' **Perception** (full) and
  **Survival** (half, matching the usual primary/secondary rule), not from a
  d20.
- Threat events read it: higher Defense should reduce losses, strip surprise
  from a raid, or prevent the event from firing at all.
- It is not Reputation, not building Condition, and not Barracks level
  (though Barracks level *does* feed Military Training XP).

Suggested shape, not approved: an `int Defense` on `Stronghold`, recomputed
from the active Patrol each week (or set at Patrol launch and cleared on
completion). Do not invent a second standing army stat unless the DM asks.

---

## 6. Approved projects to implement

### Patrol — Watchtower, level 1

| Field | Approved value |
| --- | --- |
| Outcome | In-app |
| Roll | None |
| Duration | **1 week** (JSON still says 2 — fix it) |
| Cost | 5 Food (still the current data) |
| Effect | Raise Defense for the duration; no gold, no reputation |
| Bonus from | Perception (main) + Survival (secondary), **scaling Defense**, not a roll |

JSON already has outcome/roll/bonus fields (`BuildingData.json` ~line 215)
but duration is still 2 and the effect is not wired. `FinishProject` will
currently treat it as a generic no-roll project with an empty yield.

### Military Training — Barracks, level 1

| Field | Approved value |
| --- | --- |
| Outcome | In-app |
| Roll | None (the app itself rolls a small accident chance) |
| Duration | 3 weeks (proposed; not contradicted) |
| Cost | **Gold + Iron**, computed from trainee count and their Combat levels |
| Effect | Combat XP per trainee: up with Barracks level, down with the trainee's current Combat |
| Accident | Small chance to inflict `LightlyInjured` (or similar) on one trainee |

JSON still has only `{ "projectName": "Military Training", "minLevel": 1 }`.
No duration, cost, or outcome fields. Cost must be computed at launch as
workers are added, same pattern as Trade Mission cargo.

`NPCStatus.Training` already exists in the enum and is unused. You may use
it; you don't have to.

### Extra Guard Duty — Barracks, level 2 (if in scope)

Rename `Guard Duty` → `Extra Guard Duty` in JSON. Duration 1–4 weeks at
launch, 1–3 workers, Gold cost from both, Perception-scaled crime
suppression, small morale lift via `AddTemporaryMoraleEffect`. No Combat
skill. No Defense.

---

## 7. Rules the combat system must obey

From the Table Resolution sheet. Same rules trade already follows.

1. **No permanent effects on projects.** Defense that lasts only while Patrol
   runs is fine. A permanent "Barracks grants +5 Defense forever" is a
   building upgrade, not a project.
2. **Everything is decided at launch.** Workers, duration (where variable),
   computed cost. At completion the app asks for nothing but a d20 — and
   these two combat projects don't even need that.
3. **Skills can feed a calculation instead of a roll.** Patrol and Military
   Training are this pattern. `Bonus from` names the skills; `Roll` is None.
4. **Rewards can scale off levels in both directions.** Military Training:
   more XP from a better Barracks, less to an already-skilled trainee.
5. **Mishaps / accidents.** A failed *roll* spends resources and can injure
   workers. Military Training has no DM roll, but the app still rolls an
   accident chance on completion. Use existing `NPCStateType.LightlyInjured`
   / `GravelyInjured`.
6. **Worker slots can be fixed or ranged.** Extra Guard Duty is 1–3.
7. **Cost and duration can be computed** from launch inputs.

Difficulty tiers, if a threat *does* call for a roll: Trivial 8, Easy 11,
Medium 14, Hard 18, Very Hard 22, Legendary 26.

Bonus formula, if you add a Required roll later: highest relevant skill
among assigned workers + 1 per extra worker with that skill at 1+ +
(building level − 1).

---

## 8. Codebase facts you'll need

Paths are relative to `DNDStronghold-WinForms/DNDStrongholdApp/`.

**Stronghold** — `Models/Stronghold.cs`. Has `Reputation`, morale
(`CurrentMorale`, `MoraleBaseline`, `TemporaryMoraleEffects`),
`TradeRoutes`, `ActiveMissions`. **No Defense.** Add it here.

**Barracks** — `Data/BuildingData.json` ~line 693. Max level 4, worker slots
3/4/5/6, **no production**, Gold upkeep 3–6. Skills: primary `Combat`,
secondary `Perception`. Projects are still stubs: Military Training,
Guard Duty, Advanced Combat Training.

**Watchtower** — same file ~line 138. Max level 3, slots 2/2/3, produces a
little Food from level 2, Gold upkeep 5–7. Skills: Perception, Survival,
Combat. Patrol and Reconnaissance already have the new project fields;
Patrol duration is still wrong (2 instead of 1).

**NPC combat skill** — `Models/NPC.cs`. `BasicSkill.Combat`. Militia start
with Combat 1 (`InitializeSkills` / `AddNPCDialog.GetMandatorySkills`).
Skill levels are 0–5. `AddSkillExperience` already exists. Total skill
levels across an NPC are capped at 10 — don't ignore that when granting
training XP.

**Injuries already work.** `NPCStateType`: Sick, LightlyInjured,
GravelyInjured. `UpdateHealthState()` rolls weekly recovery (20% for
light/sick; grave is 10% recover / 5% death). `NPCStatus.Unavailable` when
states are present. Infirmary Care (approved Chapel project, not yet
implemented) will treat one patient at a time — combat that injures people
is what makes that project matter.

**Building damage already works.** `Building.Condition` (0–100).
`Building.Damage(int)` drops Condition and, below 50, marks the building
`Damaged` and cancels the current project unless
`ContinuesWhileBuildingDamaged` (Trade Missions use that). Raids should
call this, not invent a second condition system.

**Morale already works.** `GameStateService.AddTemporaryMoraleEffect(name,
bonus, durationWeeks, description)`. Extra Guard Duty's small lift should
use this. Patrol does **not** grant morale.

**Journal** — `JournalEntryType.Event` already exists and is unused by any
real event system. Threat resolution should write one.

**Missions are a different system.** `Models/Mission.cs` has
`SuccessProbability`, `AssignedNPCs`, rewards, and a weekly
`ProcessMissions()` that auto-resolves with a hidden percentile roll. A
raid is **not** a `Mission`. A Barracks training project is **not** a
`Mission`. Do not reuse `Mission` for threats unless the DM explicitly
wants "send the militia out" to share that object. The naming collision
already hurt trade ("Trade Mission" is a building project).

**Traits that should matter in a fight, if you read them:** `Frail` /
`Hardy` (injury chance), `Strong` / `Weak` (physical tasks). They are
descriptive today; nothing combat-related consults them.

---

## 9. Suggested Threat events (unapproved)

The Events sheet was never reviewed. These are design suggestions from the
same review, **not** a spec. Confirm before coding a random event table.

| Event | Trigger idea | Roll | Notes |
| --- | --- | --- | --- |
| Bandit Raid | Low Defense | Required | Losses scale with the roll. Fight if the party is home; otherwise aftermath + track the camp. |
| Wolf Attack | Winter, outdoor workers assigned | Optional | One outdoor worker Lightly Injured. Name them. |
| Goblin Warband | High Reputation or treasury | Required | Set-piece. Defense and Barracks strength should change the odds. |

Crime events (Theft, Drunken Brawl, Sabotage) belong to Extra Guard Duty,
not to this system.

There is **no event engine**. `ExecuteAdvanceWeek` has construction,
projects, missions, trade drift, resources, hunger, morale, weekly report.
Nothing rolls a random event. If threats are going to fire on their own,
that weekly hook has to be built. Alternatively, start with a DM-triggered
"Resolve a raid" dialog that reads current Defense — that matches how the
app is used at the table, and it unblocks Patrol without inventing a full
event scheduler.

---

## 10. Open questions worth settling with the DM before building

- **What is the Defense formula?** Perception of the best patroller + half
  Survival + Watchtower level is a reasonable default; it is not approved.
- **Does Defense persist only while Patrol is the current project, or for
  some number of weeks after?** The note says "for the duration of the
  project" and duration is 1 week, so a standing patrol is something you
  re-run every week. Confirm that is the intent (it makes Patrol the
  Watchtower's weekly job, which is good).
- **Can Patrol and Reconnaissance run at the same time?** A building has
  only one `CurrentProject`. If they want a standing patrol *and* a scout
  trip, that is a data-model change.
- **How is a raid started?** Auto on week advance, or DM button? Given this
  is a table tool, a DM-triggered threat that uses Defense is the smaller
  and more useful first slice.
- **If the party is home**, does the app still resolve resource loss, or
  does it stop and wait for the table fight?
- **Military Training XP numbers.** No formula was given — only the
  direction (Barracks level up, trainee Combat down). Propose numbers
  before coding them into a magic constant.
- **Accident severity.** LightlyInjured only, or a small chance of Grave?
- **Stables Cavalry Training** is still unreviewed. It was drafted as
  "roll when the riders are fielded." Do not implement it as part of
  combat unless the DM says so.
- **Does a staffed Barracks with no project** contribute any Defense? The
  approved notes never said yes. Default to no.
