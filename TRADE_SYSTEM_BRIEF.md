# Trade System — Design Brief

Handoff notes for whoever builds the trade mechanics. Written after a review pass over
every building project in the app, during which the Trade Office's projects were
deliberately parked because they need a system that doesn't exist yet. This document is
that system's starting point.

Companion file: `StrongholdContentReview.xlsx` in the repo root. Its **Projects** sheet
holds the three Trade Office rows (with the DM's own notes in the Notes column), and its
**Table Resolution** sheet holds the shared rules every project obeys. Read those two
sheets alongside this brief.

> **Warning about the other design docs.** `DESIGN_DOCUMENT.md`, `DATA_MODELS.md` and the
> rest describe an earlier React/TypeScript plan that was abandoned. The real application
> is the .NET 8 WinForms app under `DNDStronghold-WinForms/DNDStrongholdApp/`. Don't
> follow the old docs.

---

## 1. The point of the app

This is a DM's tool for running a stronghold in a live D&D campaign. It is not a
self-contained management game. A lot of what happens is meant to translate to the table:
the app tracks time, resources and workers, then prompts the DM for judgement calls and
dice results that get resolved with the players present.

That distinction matters for trade because trade sits mostly on the *in-app* side of the
line — it moves the ledger — but the players can still reach into it (attaching a shopping
list to a caravan, for instance).

## 2. Where trade stands today

The Trade Office has three projects. Their review status:

| Project | Status | Why |
| --- | --- | --- |
| Trade Fair | Approved, buildable now | Deliberately simple, needs nothing new |
| Trade Mission | **Parked** | Needs the route system |
| Establish Trade Route | **Parked** | Needs the route system |

**Trade Fair** was approved as a replacement for a rejected "Merchant Guild" project. One
week, available from Trade Office level 1, granting a small one-off resource return
computed from the assigned workers' Trade skill, the building's level, and the stronghold's
Reputation. No dice. Nothing permanent. It exists so the Trade Office has something to do
while the real system is unbuilt — don't let it grow into the trade system itself.

## 3. The design so far, in the DM's words

These are verbatim from the review. Treat them as the requirement, not as suggestions.

On **Establish Trade Route**:

> So Establishing a trade route would not grant a permanent return, but instead add this
> new route to the possible destination lists of trade missions. Trade Routes would also
> have stats that can change, and rates for each different possible resources traded. They
> could even have a specific demand, like this town really needs stone right now, so it
> will buy it at a good price. And they could have a specialty, like this town is a
> forest-border town and has a sawmill, making wood their main production, and therefore
> lowering its cost and making it available. Some of those trade route stats would be
> permanent, others would be fluctuating. More to come later on this system.

On **Trade Mission**:

> I would like in the future to have a list of established trade routes (ties into the
> "Establish Trade Route" project). Trade missions specs (cost, duration, returns, roll)
> would be based on the chosen established trade route destination, assigned worker stats,
> stronghold reputation, and so forth. Trade Missions could (or should?) also send
> resources away. maybe that would be determined in the "cost". Like you are sending Iron
> and Luxury on this trade mission and expect this or that in return.

### What that implies structurally

- A **trade route** becomes a first-class persistent entity on the stronghold, not a
  number attached to a project. It needs: a destination identity, per-resource buy/sell
  rates, a current *demand* (what that town urgently wants, priced favourably), and a
  *specialty* (what it produces cheaply and reliably). Some fields are fixed when the route
  is founded; others drift week to week.
- **Establish Trade Route** creates one and rolls for the quality of its opening terms. It
  pays no income itself.
- **Trade Mission** consumes a route: pick a destination from the established list, choose
  workers, ship resources *out*, and name what you hope to get back. The route's rates and
  demand, the workers' Trade skill, and the stronghold's Reputation together set the cost,
  duration, return and the roll's difficulty.
- The fluctuating fields need a weekly update hooked into whatever advances the game week.

## 4. Rules the trade system must obey

From the **Table Resolution** sheet. These were agreed across all projects, so trade
doesn't get to break them.

1. **No permanent effects on projects.** The DM's words: *"I don't like projects with
   permanent effects. That to me seems more like just a building upgrade rather than a
   project."* This is exactly why Establish Trade Route stopped granting weekly income.
   Creating a reusable route is fine; paying out forever is not.
2. **Everything is decided at launch.** All DM input happens in one dialog when a project
   starts — workers, difficulty, and any extra values. At completion the app asks for
   nothing but the d20 total. For a trade mission that means destination, cargo, and
   difficulty are all chosen up front.
3. **The DC is fixed once set.** Reassigning workers changes the bonus, never the DC.
4. **Roll bonus formula.** Highest relevant skill among assigned workers, plus 1 per
   additional assigned worker with that skill at level 1+, plus (building level − 1).
   Display the modifier before the roll.
5. **Graduated yield.** The listed amount is the *success* figure. Exceptional (beat DC by
   10+) pays 150%, success 100%, a partial miss (1–4) 60% plus a setback, a failure (5+)
   25% plus a mishap. Rounding favours the players.
6. **Mishaps.** A failure always spends the resources. Beyond that it should produce a
   complication rather than just a smaller number — for trade, goods seized at a toll, a
   caravan robbed, a contact offended. These double as campaign hooks.
7. **Cost and duration can be computed** from launch inputs rather than being fixed in
   data. Trade missions are a prime case: distance sets duration, cargo sets cost.
8. **Reputation and building level are legitimate inputs** alongside worker skills.

Difficulty tiers, for reference: Trivial 8, Easy 11, Medium 14, Hard 18, Very Hard 22,
Legendary 26.

## 5. Codebase facts you'll need

Paths are relative to `DNDStronghold-WinForms/DNDStrongholdApp/`.

**Resources** — `Models/Resource.cs`. `ResourceType` is a closed enum: `Gold`, `Food`,
`Wood`, `Stone`, `Iron`, `Luxury`. Trade rates only ever need to cover these six.

**Stronghold** — `Models/Stronghold.cs`. Has `Reputation` (int, starts 0), `Treasury`,
`Resources`, `CurrentWeek`, `CurrentSeason`, `Journal`, and morale fields. A route list
would live here.

**Project model** — `Models/Building.cs` around line 1091. Fields: `Id`, `Name`,
`Description`, `InitialCost`, `Duration`, `TimeRemaining`, `AssignedWorkers`,
`OngoingEffects`, `CompletionEffects`, `IsActive`. Note that `OngoingEffects` and
`CompletionEffects` are declared and **referenced nowhere in the entire app** — they're
empty scaffolding you may be able to adopt.

**Trade Office definition** — `Data/BuildingData.json` from line 851. Max level 3, worker
slots 2/3/4 by level, produces 8/12/18 Gold per worker by level plus 1 Luxury at level 3,
upkeep 2/3 Gold. Skills: primary `Trade`, secondary `Connections`, tertiary
`Administration`. Its `availableProjects` entries carry only `projectName` and `minLevel` —
no cost, duration or effect data at all.

**Project cost and duration are hard-coded in C#**, not in data. See
`Commands/Commands.cs`, `GetProjectDescription` / `GetProjectDuration` / `GetProjectCosts`
(~lines 534–569). They're `switch` statements keyed on the project *name string*, and only
four projects in the whole app have real entries; everything else falls through to a
default of 3 weeks and no cost. **Both Trade Mission and Establish Trade Route currently
hit that default.** Moving this data into `BuildingData.json` is a prerequisite for trade
specs being computed rather than constant, and it also makes renaming projects safe.

**Missions are a separate system** — `Models/Mission.cs`. It already has
`MissionRequirements`, `MissionRewards`, `SuccessProbability`, `AssignedNPCs` and a
status enum. A "trade mission" is a *building project*, not a `Mission`. Decide early
whether to reuse any of that shape or keep them fully separate, and don't let the naming
collision cause confusion.

## 6. The blocker to deal with first

**No project can currently finish.** `Project.TimeRemaining` is set once when the project
is created (`Commands.cs:517`) and read only for display (`MainDashboard.cs:3674` and
`:3818`). Nothing decrements it. There is no project step in the weekly advance at all —
`GameStateService` touches `CurrentProject` in exactly one place, to unassign a departed
worker. Building *construction* has its own separate and working `ConstructionTimeRemaining`
machinery; projects have nothing equivalent.

What does work: `Building.StartProject` (`Models/Building.cs:645`) validates and deducts
`InitialCost` correctly, `AvailableProjectsDialog` lets the DM pick and staff a project,
and the dashboard displays the active project. So the front half of the lifecycle is real
and the back half is absent.

**Therefore:** the project lifecycle — weekly tick, completion detection, the completion
dialog that takes the d20, effect application, journal entry — has to exist before any
trade mission can pay out. Build that first, or build trade against it as the first
consumer, but don't assume it's there.

## 7. Open questions worth settling with the DM before building

- How many routes should exist at once, and can a route be lost or closed?
- Do the fluctuating stats drift on their own, or only when the DM advances a week and the
  app rolls for them? How visible is the drift — does the DM see a route's demand change?
- Is a trade mission's cargo committed at launch (and therefore lost on a failure), or
  reserved and returned?
- Can two missions use the same route simultaneously?
- Does Reputation affect the *rates* offered, the *roll*, or both?
- Should routes have a distance that also affects risk, not just duration?
