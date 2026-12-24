# D&D Stronghold: a player and DM system map

Review of the Windows app, 18 December 2026. This is a map of what you can do today, not a proposed design.

**The most important decision is where to put your people.** A new farm needs builders, then farmers. A caravan can buy food while you wait, but ties up a Trade Office and takes people away from the defense. Everyone still needs feeding. The weekly report tells you whether you solved the shortage or just bought another week.

| If you want to... | Start here | Then look here |
|---|---|---|
| Get through your first week | [The weekly loop](#the-weekly-loop) | [Why Next Turn stopped](#why-next-turn-stopped) |
| Understand a surprising result | [Interaction map](#interaction-map) | [Four situations at the table](#four-situations-at-the-table) |
| Judge depth and readiness | [System ratings](#system-ratings) | [What I would improve first](#what-i-would-improve-first) |
| Prepare a campaign | [DM controls](#dm-controls) | [What was verified](#what-was-verified) |

## Interaction map

Read each arrow as a consequence, not a menu link. The feedback loop through **people, buildings and stores** runs every week. The outer systems change who is available, what you can afford and which choices you get.

```mermaid
flowchart LR
    N[NPCs] -->|skills and labor| B[Buildings]
    B -->|production| S[Resource stores]
    S -->|construction and upkeep| B
    S -->|food and wages| N
    B -->|opens projects| P[Projects]
    N -->|commit workers| P
    P -->|goods| S
    P -->|skill XP| N
    P -->|Trade Office| T[Routes and caravans]
    S -->|outbound cargo| T
    T -->|returns or losses| S
    N -->|fighters and casters at home| D[Defense and raids]
    B -->|fortifications and detection| D
    D -->|injuries and deaths| N
    D -->|damage| B
    D -->|plunder| S
    N -->|starvation and losses| M[Morale]
    M -->|conditions and bonuses| E[Events and decisions]
    E -->|arrivals and sickness| N
    E -->|costs and ongoing effects| S
    E -->|reputation and access| T
    E -->|immediate and timed changes| M
```

Three things cut across the diagram:

- **Next Turn** decides the order. A raid can remove a worker before construction progresses. Goods from a caravan you still have to resolve cannot cover the pre-turn food check.
- **Weekly Report and Journal** answer different questions: "What changed and what is due?" versus "Why did it happen, and is a choice still open?"
- **DM Mode** changes what you can edit, not which campaign you are playing. Changing one hold's stock is different from editing the shared rules used to create content.

## The weekly loop

1. **Start or resume.** Use File > New Stronghold to choose name, location, buildings, damage, NPCs and starting stock, or use the Griffin's Hunt preset. The Keep and its Steward are supplied. File > Load State resumes a `.stronghold` file. Save State is your checkpoint; there is no turn undo.
2. **Triage on Dashboard.** Compare amounts with weekly changes, then check morale, defense, perception, workers and recent events. Double-click a resource, building, NPC or recent entry to open its detail screen.
3. **Plan in Buildings, not just NPCs.** Check skills and health in NPCs. Select a site in Buildings and open Workforce or Projects. Try a worker, crew or project selection and open **Impact details** before committing. Compare base rates, wages, defense and affected sites against the opening assignment. Random morale effects are excluded. In a short project window, switch between **Choose project** and **Workers and setup**.
4. **Cover the shortfall.** Select an item in Resources or the latest Weekly Report and open **Forecast**. Compare full weeks covered with the current food, payroll or material check. Follow a source to its building or open rations, payroll or Trade. Scheduled cargo can arrive short and does not count toward the current food check.
5. **Press Next Turn.** Handle due decisions, confirm the irreversible advance, finish outstanding zero-week projects, then address food and upkeep warnings. A prompt can return you to planning without advancing.
6. **Defend, then advance.** Raids use the ending week's defenders and remaining magic. The calendar advances, weekly magic refreshes, workers earn XP, construction and projects progress, markets and stronghold events update, then production and consumption settle. Hunger, health, bankruptcy and morale follow. Seasons change every 13 weeks.
7. **Resolve and review.** Respond to pending stories and finish ready projects. The app opens Weekly Report. The latest report uses live stock, outlook and upcoming work; archived reports use saved figures. Open a journal entry for context or double-click a resource to investigate. Save before the next risky turn.

### Why Next Turn stopped

| Symptom | What it means | What to do |
|---|---|---|
| A story appears before confirmation | A deferred choice is due. Showing it consumes this button press, not a week. | Resolve it, reconsider the plan, then press Next Turn again. |
| Food warning despite a caravan due | The check compares stores plus weekly production with consumption. | Reassign producers or change rations. Continue Anyway is only offered if there is no projected shortage, even if someone is already starving. |
| Gold or material warning | Gold pays workers; material stocks determine whether a staffed building can run. | Check payroll and the red rows. Unassign workers or replenish stores. The warning allows continuing when no more workers can be cut. |
| No more cuts, still insolvent | Even unavoidable costs cannot be covered. | Continuing can cost one eligible resident each bankrupt week, in addition to hunger losses. Restore gold coverage. |
| A project says zero weeks but has not paid out | The countdown and the outcome are separate. | Complete it in Buildings or answer the completion prompt. Some outcomes are for the DM to narrate rather than goods to collect. |

## System ratings

These are judgments about **user workflows**, not code size, play statistics or a percentage of an unknown roadmap. A high complexity score is not a quality score.

- **C - complexity:** 1 read or click; 2 a few choices; 3 several rules; 4 trade-offs across screens; 5 multiple stages, dependencies and exceptions.
- **U - usefulness:** 1 little practical value today; 2 niche; 3 situational; 4 often valuable; 5 essential to the role's recurring decisions or campaign continuity. DM tools are rated for a DM, not for a player who never sees them.
- **Ready** means the main path from action to visible result is connected. **Limited** means a useful path exists but a material part of understanding or acting on it is missing. **Stub** means no playable path from that screen. These labels do not certify balance, polish or absence of bugs.

### Campaign and feedback

| System / entry point | C | U | Completion | What you get and where it leads |
|---|---:|---:|---|---|
| File > New Stronghold | 2 | 5 | Ready | Set the initial population, assets and damage. These determine the first week's bills and options. |
| File > Save / Load State | 1 | 5 | Ready | Manual campaign checkpoints, older-save migration and a newer-version warning. Not a backup of shared catalogs. |
| Dashboard | 2 | 5 | Ready | See trouble and jump to its source. Use Resources for the breakdown, not just the net number. |
| Calendar and Next Turn | 4 | 5 | Ready | Coordinates warnings, combat, weekly changes and outcomes. Season can affect event eligibility. |
| Weekly Report | 2 | 5 | Ready | Compare last turn, current stock, projections and schedule. A live projection is not a promise of next week's result. |
| Journal | 2 | 4 | Ready | Filter by kind and week, search text, inspect history and double-click a pending entry to resume a decision. DM can add custom entries. |
| Missions tab | 1 | 1 | Stub | Displays a placeholder. There is background mission processing but no general mission creation or dispatch here. Trade Missions work elsewhere. |

### Settlement and people

| System / entry point | C | U | Completion | What you get and where it leads |
|---|---:|---:|---|---|
| Keep and building access | 2 | 4 | Ready | Keep level gates construction alongside DM availability. Check the required Keep level before saving up for a site. |
| Buildings > Add, Crew, Upgrade, Repair | 4 | 5 | Ready | Plan, fund and staff work. Crew output determines progress. Repair restores condition and can recover defense. Planning can be cancelled. |
| Buildings > Workforce | 4 | 5 | Ready | Match skills to slots. Moving someone can change production, upkeep, project eligibility and the defenders at home. |
| Buildings > Projects > Available | 5 | 4 | Ready | The heading shows availability, a blocker or current progress. Expand for level options or active work. Some projects repeat and charge again; others require a roll or a table ruling. Losing the last eligible worker can stop work. |
| NPCs > skills, traits and XP | 3 | 4 | Ready | Work improves skills. Traits can change learning, output, social skill and recovery. Inspect here; assign through Buildings. |
| NPCs > biography | 1 | 3 | Ready | Generated identities give the DM roleplaying material. DM can edit the bio; look to skills and traits for mechanical differences. |
| Population changes | 3 | 4 | Ready | Events can bring residents; departures, hunger, bankruptcy and death remove labor. DM can edit the roster directly. There is no ordinary Add NPC button outside DM Mode during play. |
| Health and recovery | 4 | 4 | Ready | Illness and wounds affect availability. Grave injuries can kill. Check the roster after a raid before assuming a crew still works. |
| Magic Healing and Magic Assist | 3 | 3 | Ready | Select an eligible healer in NPCs or pledge paid construction help at a site. Some treatments cost gold. An invalidated assist can lose its payment. |
| Dashboard > Morale | 4 | 4 | Ready | Follow the combined link for resting point, drift, holds, timed effects, weekly events and recorded morale change. Production odds and configured roll modifiers are separate. Open rations for starving residents; morale does not prevent starvation departures. |
| Dashboard > Reputation | 4 | 4 | Ready | Switch to Reputation for non-gold outbound value, Trade Fair gold, roll modifier and nearest settlement requirements. Open Trade to plan a route. The picker compares current and required points and explains waivers. |

### Economy and trade

| System / entry point | C | U | Completion | What you get and where it leads |
|---|---:|---:|---|---|
| Resources and building output | 3 | 5 | Ready | Trace Gold, Food, Wood, Stone, Iron and Luxury to sources and consumers. A staffed building short of materials can sit idle. |
| Dashboard > Manage Payroll | 4 | 5 | Ready | Preview manual or automatic cuts. A payroll layoff unassigns a worker; it does not remove the person or their food needs. |
| Rations and hunger | 4 | 5 | Ready | Set full, half or no rations individually or redistribute. Half builds hunger progress; no rations can push someone into starvation and possible departure. |
| Bankruptcy | 3 | 4 | Ready | Distinct from an ordinary shortfall. Unavoidable Keep and Steward costs drive the crisis; the Journal records entry and recovery. |
| Trade > Establish route | 4 | 4 | Ready | Follow the office guidance, then choose workers and a catalog settlement or custom destination. The selected eligible office is preferred; otherwise choose when several qualify. Reputation, distance and project outcome affect access, delay or terms. |
| Trade > Send caravan | 5 | 4 | Ready | Balance outgoing value against requested stock. Needs a free, complete office and available route. Cargo may be lost; workers away cannot defend. |
| Trade > markets and stock | 4 | 4 | Ready | Demand, specialty, local supplies and changing rates alter offers. Quarantine can block dispatch; bandits raise risk. |
| Trade Fair project | 3 | 3 | Ready | Choose a focus when offered. Repeating pays the cost again and competes for project capacity. |

### Events and defense

| System / entry point | C | U | Completion | What you get and where it leads |
|---|---:|---:|---|---|
| Stronghold events | 3 | 4 | Ready | Eligible weighted stories can damage buildings, change stores, affect people or start ongoing effects. The reviewed table contains 18 definitions, not 18 guaranteed random draws. |
| Choices, delays and follow-ups | 4 | 4 | Ready | Decide now or defer when allowed. Waiting can change progress, options or deadlines. Reopen from Journal; later stories can depend on earlier choices. |
| Table rolls | 3 | 4 | Ready | Enter tabletop results when prompted; configured bonuses can reflect skills, crews, buildings, morale or reputation. Project checks and raid rounds have their own prompts. |
| Defense, perception and Patrol | 3 | 4 | Ready | Watchtower crews and Patrol improve detection. Perception wins ties against stealth without a roll. Surprise removes building defense in round one. |
| Raid rounds and aftermath | 5 | 4 | Ready | Resolve opposed d100 rounds, casualties and raid goals. Losses can cost goods, damage sites, hurt morale and disrupt projects before weekly production. |
| Combat magic and heroic acts | 4 | 3 | Ready | Spend remaining spell points or intervene at specific stages, for example to rally or interpose. Eligibility depends on who is present and able to act. |

## DM controls

Enable **Tools > DM Mode** to reveal these controls. The first group changes the campaign; the last three editors change shared content. When adjusting a single session, use a campaign control rather than rewriting a template.

| Entry point | C | U | Completion | DM decision and downstream effect |
|---|---:|---:|---|---|
| Extra controls on Buildings, NPCs, Resources and Journal | 2 | 5 | Ready | Place a building with selected starting state, edit residents or bios, adjust a stock once, or record a ruling. A note alone does not change resources. |
| Tools > Available Buildings | 1 | 4 | Ready | Restrict future construction without deleting existing sites. The Keep stays available. |
| Tools > Standing Income and Upkeep | 2 | 4 | Ready | Model a tithe, subsidy or recurring expense for a duration or until removed. Shows up in resource flows. |
| Tools > Morale | 2 | 3 | Ready | Set current morale, hold drift or add a timed effect. Pick a timed effect if the cause should expire. |
| Trade > Edit route | 3 | 3 | Ready | Change this route's rates, stock, demand and status. Freeze drift or establish a new normal. |
| Tools > Market Events | 3 | 3 | Ready | Post, edit or end disruptions and control random market events separately from story events. |
| Tools > Enemy Factions | 4 | 4 | Ready | Set raid frequency, power, troop options and priorities. Shapes future attackers, not a diplomacy campaign. |
| Tools > Trigger Raid | 3 | 4 | Ready | Stage an encounter now using the raid workflow. This affects the hold; it is not a consequence-free preview. |
| Tools > Stronghold Events | 3 | 5 | Ready | Trigger or end stories, review arrivals, send residents away or pause random draws. Pausing does not cancel running effects. |
| Tools > Building Data Editor | 5 | 3 | Ready | Define costs, levels, skills, slots, defense, output, upkeep and projects. One edit can change both affordability and defense. |
| Tools > Trade Data Editor | 4 | 3 | Ready | Define destinations, reputation requirements and goods. Use Edit route instead for an established route in this hold. |
| Tools > Event Data Editor | 5 | 4 | Ready | Author conditional text, eligibility, rolls, effects, choices, waiting rules and linked stories. The 23 effect types include journal-only and mechanical outcomes. |

## Four situations at the table

**1. "We finished a farm. Why are we still buying food?"** Open Buildings and check its workforce, not just its construction status. Inspect Food in Resources and compare weekly production with consumption. In the scripted run, completing the second farm left the balance at -28/week. Staffing it with three people improved that to -13/week. Buying food covered the gap temporarily; it did not remove it.

**2. "Why can't we send help and defend the walls?"** Trade > Send caravan starts a Trade Office project. The route and office are occupied, and workers on Trade Mission or Reconnaissance are away. Check Dashboard defense and caster availability before dispatch. A Watchtower Patrol improves detection but cannot bring absent defenders back.

**3. "A raid is over. What do we fix first?"** Check NPC injuries and missing workers, then Buildings for interrupted projects and damaged defenses. Compare healing and repair costs with payroll. A replacement worker can restore output sooner than an upgrade. Check the next week's forecast, not just the raid entry.

**4. "The party negotiated a winter subsidy."** Add the agreed weekly amount and duration in Standing Income and Upkeep. Record the bargain as a custom Journal entry. Verify the source in Resources. Use Adjust Amount instead for a one-time payment; using both for the same installment double-counts it.

## What I would improve first

1. **Trade guidance implemented in Phase 3 (21 December 2026).** Trade now leads to the first route and explains blocked dispatches. In compact windows switch between Show rates and Show details. The separate Missions placeholder remains unchanged.
2. **Implemented in Phase 2 (20 December 2026): separate recurring balance from one-off relief.** With four food and a deficit of 13/week, Forecast shows zero full weeks covered and nine food missing next week. Expiring adjustments are labeled; the estimate assumes unchanged rates. Archived forecasts use only saved figures and omit live deliveries and actions.
3. **Implemented in Phase 1B (20 December 2026): show the cost of moving a worker before confirming.** Worker, crew, project and cargo dialogs now share a comparison. Cargo shows the one-time cost and workers away separately from weekly changes. It does not count an expected delivery as income.
4. **Explain morale and reputation where they matter.** Implemented in Phase 4 through the Dashboard link and Trade destination picker. Keep new effects visible using the [standing effect contract](PLAYER_EXPERIENCE_BASELINE/4/README.md).

## What was verified

- [Integrated walkthrough](PLAYER_EXPERIENCE_BASELINE/5/README.md): the Trade Office worker preview matched Resources and the latest report. Dispatch changed stock once and left expected cargo separate. After advancing and reloading, the earlier report still used its own saved outlook. The final suite passed all 883 tests. The following checks describe the original baseline.
- Opened the running WinForms app with the populated `p1` scenario and selected all eight tabs using Windows UI Automation. Traced the menu, dialogs, turn order and system interactions in the implementation. Did not click every dialog branch or save changes through the shared editors.
- `dotnet test DNDStronghold-WinForms/DNDStrongholdApp.Tests`: 818 passed, none failed or skipped. The suite exercises rules and persistence; it is not a usability study or an end-to-end test of every form.
- One isolated `sim` run reached week 30 without exceptions: two routes, one raid, 27 living residents, no departures, minimum food zero. The simulation uses scripted choices and bypasses interactive prompts. Random results vary; this is an example, not a balance estimate.
- To recheck the map, start in `DNDStronghold-WinForms/DNDStrongholdApp/`. Navigation and role visibility are in `MainDashboard.cs` and `MainDashboard.DmTools.cs`; compare `MainDashboard.Turn.cs` with `Services/GameStateService.Turn.cs` for prompts versus automatic changes. `MainDashboard.MissionsTab.cs` shows the gap between mission data and the user interface.
