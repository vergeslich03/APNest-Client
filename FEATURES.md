# Features

A list of the features this mod provides.

- [APWorld Options](#apworld-options)
- [Goals](#goals)
- [Locations](#locations)
- [Items](#items)
  - [Progression](#progression)
  - [Utility](#utility)
  - [Filler](#filler)
  - [Traps](#traps)
- [Mission Prerequisites](#mission-prerequisites)
- [Death-Link](#death-link)
  - [Receiving](#receiving)
  - [Sending](#sending)

## APWorld Options

| Option            | Display Name          | Function                                                      | Default    |
|-------------------|-----------------------|---------------------------------------------------------------|------------|
| `goal`            | Goal                  | Sets the goal as described in [Goals](#goals)                 | Mission 15 |
| `include_medals`  | Include Medals        | Toggles whether medals count as checks                        | yes        |
| `medal_tier`      | Medal Tier             | Sets the tier of medals required for the All Medals goal      | Bronze     |
| `include_utility` | Include Utility Items | Toggles whether [utility items](#utility) are included        | yes        |
| `traps`           | Traps                 | Toggles whether [traps](#traps) are included in the item pool | no         |
| `death_link`      | Death-Link            | Toggles whether [Death-Link](#death-link) is enabled          | no         |

## Goals

| Goal            | Requirement                                                                         |
|-----------------|-------------------------------------------------------------------------------------|
| **Mission 15**  | Complete Mission 15 ("White Shells"). Medal checks are opt-out.                      |
| **All Medals**  | Get Bronze/Silver/Gold on all medals in all missions (excluding the ending medals). |
| **All Endings** | Get all endings.                                                                    |

> [!NOTE]
> Due to the ~15 check deficit in the Mission 15 goal without medal checks enabled, only the bare minimum of items is guaranteed:
>
> - **Shells:** SMK, HE, AP, TEAR and ATMC
> - **Utility cards:** Emergency Move, Scout Plane, Location Report and Powder Charges
>
> Everything else is randomized from [Utility Items](#utility) and not guaranteed to be in the multiworld. If you enable traps
> with this goal, only one will be added, and it replaces another item in the pool.

> [!IMPORTANT]
> Some Gold Medals used to be impossible to achieve. These issues should be resolved as of
> [Patch #10](https://store.steampowered.com/news/app/2950790/view/667257305800117239?l=english).
>
> If you want to double-check, the known issues are listed in
> [this Steam guide](https://steamcommunity.com/sharedfiles/filedetails/?id=3779182733).

## Locations

| Location     | Checks                        |
|--------------|-------------------------------|
| **Missions** | 1 for every completed mission |
| **Medals**   | 1 for every medal and tier    |

Gold fires 3 checks (Bronze, Silver and Gold), so a mission with 4 medals has 13 checks (12 medal + 1 mission).

## Items

### Progression

- **Shell Punchcards:** AP, HE, SMK, TEAR and ATMC
- **Utility Punchcards:** Powder Charges, Scout Plane, Location Report, Spotter and Emergency Move

### Utility

- **Shell Punchcards:** all shells not listed under [Progression](#progression)

### Filler

| Item                         | Effect                              |
|------------------------------|-------------------------------------|
| **Powder Charge spawn**      | Adds 5–25 charges to your inventory |
| **Requisition Points spawn** | Adds 10–150 points to your wallet   |
| **Spotter spawn** | Gives you a Spotter report   |
| **Location Report spawn** | Gives you a Location report   |

### Traps

| Trap                | Effect                                                       |
|---------------------|--------------------------------------------------------------|
| **Emergency Move**  | Triggers an emergency move                                   |
| **Magazine Filler** | Fills your magazines with STAR shells                        |
| **Counter-Battery** | Spawns an artillery enemy and starts a Counter-Battery timer |
| **Sabotage**        | Stops the engine and opens 2–5 valves                        |

## Mission Prerequisites

This mod does not use "Progressive Mission" or individual "Mission X" items. Instead, a mission unlocks once you have
beaten the previous one and received all the punchcards it requires. In Archipelago, these items are named
`Punchcard - {Item}`.

Missions not listed here do not require any punchcards.

| Mission                            | Required punchcards                          |
|-----------------------------------------|-------------------------------------------------------|
| **Mission 03: Liberation**         | AP, Powder Charges                           |
| **Mission 06: Siege of Cartagena** | SMK                                          |
| **Mission 09: Dead Reckoning**     | TEAR                                         |
| **Mission 10: Fire on Call**       | HE                                           |
| **Mission 13: Phantom Battery**    | Emergency Move, Scout Plane, Location Report, Spotter |
| **Mission 15: White Shells**       | ATMC                                         |

## Death-Link

How exactly does Death-Link work in this mod?

### Receiving

If you receive a Death-Link from one of your colleagues, a Counter-Battery timer with 5 seconds on the clock will start.
During those 5 seconds, you will have time to check which one of your traitorous friends has doomed you.

When the timer runs out, the mod triggers the death cutscene you get when hit by Counter-Battery. However, the multiple
salvos will be skipped to prevent you from escaping your fate.

### Sending

Should you die or fail your mission, you will send a Death-Link with a message hand-picked by a clerk at HQ.
