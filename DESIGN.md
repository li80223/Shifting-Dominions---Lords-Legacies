# Region-based campaign movement for Bannerlord: design notes

Game version: **v1.5.7** (`Version.xml` and the base modules agree), with NavalDLC v1.3.7 and BirthAndDeath installed.
`package_info.txt` says v1.3.4; that is a build label, not the game version. Earlier drafts of these notes used it by mistake.
All code references below are to the decompiled `TaleWorlds.CampaignSystem` unless another file is named.

---

## 1. How the game works today

### The map is already polygons
- The campaign map is about 848 × 848 world units.
- Parties walk on a **navigation mesh**: a set of small polygon "faces", loaded from `Modules/SandBox/SceneObj/Main_map/navmesh.bin`.
- Each face carries three values (`PathFaceRecord`):
  - **`FaceIndex`**: the face's number, from 0 to N−1.
  - **`FaceGroupIndex`**: equals the face's **`TerrainType`**. Values: Plain 1, Desert 2, Snow 3, Forest 4, Steppe 5, Fording 6, Mountain 7, Lake 8, Water 10, River 11, Canyon 13, RuralArea 14, Swamp 15, Dune 16, Bridge 17, CoastalSea 18, OpenSea 19, Beach 20, Cliff 21, and a few others.
  - **`FaceIslandIndex`**: which connected piece of the mesh the face belongs to.
- What C# code **can** read, through `IMapScene` and `Scene`:
  - the face count;
  - a face by its index;
  - the face at any position;
  - each face's center and terrain;
  - whether a path exists between two faces;
  - the path distance between two faces.
- What C# code **cannot** read through the API: a face's corner points (vertices) or which faces border it.
  - To get those, either parse `navmesh.bin` ourselves, or probe edges with `GetLastPositionOnNavMeshFaceForPointAndDirection` plus `GetNavMeshFaceIndex`.
  - We may not need them: see §2.1.

### Movement: continuous and multithreaded
The update runs each tick in this order:

1. `MapState.OnMapModeTick` calls `Campaign.RealTick`, which calls `CampaignTickCacheDataStore.RealTick`. That method runs **`TWParallel.For`** loops, so this work happens on worker threads.
2. `MobileParty.ComputeNextMoveDistance` (`MobileParty.cs:2848`) sets `NextMoveDistance = Speed × dt`.
3. `CommonMovingPartyTick` calls `DoAiPathMode` (:3751), then `DoAIMove` (:3867), then `ComputePath` (:3810) when the path needs recomputing.
4. `DoUpdatePosition` (:3961) sets `NextPosition = Position + bearing × NextMoveDistance`.
5. `TryToMoveThePartyWithCurrentTickMoveData` (:2980) calls `SetPositionParallel` (:3035). **Line 3040 is the one place where a party's position is actually written.**
   - The move is refused if the destination is on a different face island (:2994).

Speed comes from `DefaultPartySpeedCalculatingModel`:
- Base speed is `4.6 × (200/(200+men))^0.4`.
- Modifiers: cavalry, cargo, herd, wounded, prisoners, morale, forest −0.2, ford −0.3, desert −0.1, snow −0.125, night −0.25.
- `CalculateFinalSpeed` (:257) applies the terrain modifiers.

### Pathfinding: native A* on navmesh faces
- `MobileParty.ComputePath(CampaignVec2, NavigationType, bool)` (:3810) calls `MapSceneWrapper.GetPathBetweenAIFaces`, which runs in native engine code.
- The result goes into `MobileParty.Path`, a `NavigationPath` that holds at most **128** points. `PathBegin` tracks progress along it.
- The path is recomputed when it runs out, when the target changes, or after a land/sea switch.
- There is **no per-face cost API**. The available controls are:
  - excluding whole terrain groups;
  - a global cost multiplier;
  - land↔sea switch costs.
- So any custom cost logic has to run in our own C#.
- Distances: `DefaultMapDistanceModel` plus a cached table of settlement-to-settlement distances (`SandBoxNavigationCache`). About 111 places call into these.

### AI: two layers
- **Strategic (every 1–6 game hours):**
  - `AiPartyThinkBehavior.PartyHourlyAiTick` fires `AiHourlyTick`.
  - Behaviors add scores (`AiMilitaryBehavior`, `AiPatrollingBehavior`, `AiEngagePartyBehavior`, …), and the best score wins.
- **Tactical (about every 0.15 game hours, on a background task):**
  - `MobilePartyAi.Tick` calls `DefaultMobilePartyAIModel.GetBestInitiativeBehavior` (:105), which decides whether to attack or flee.
  - It finds nearby parties with **raw distance queries** (`StartFindingLocatablesAroundPosition`).
- **The AI has no fog of war.** It never checks `IsVisible` or `IsInspected`.

### Visibility: player only, two tiers
- The player's view is updated in `CampaignTickCacheDataStore.UpdateVisibilitiesBasedOnPoint` (:376).
- It uses `DefaultMapVisibilityModel`:
  - Seeing range is 12 by day and 6 at night, plus skills and perks, capped at 60.
  - A target in forest is 30% harder to spot.
- Information has only two tiers: `IsVisible` and `IsInspected`.
- Tracks: `MapTracksCampaignBehavior` and `DefaultMapTrackModel`.

### Encounters and battles: round-based already
- **Encounters:**
  - `EncounterManager.Tick` calls `HandleEncounterForMobileParty`.
  - That runs a distance check through `PartyBase.CanPartyInteract`. The encounter radius is about 0.5 units.
  - If the check passes, `StartPartyEncounter` (EncounterManager.cs:56) is called.
- **Starting a battle:**
  - `StartBattleAction.ApplyInternal` calls `MapEvent.Initialize`.
  - Each battle has two `MapEventSide`s.
- **Auto-resolve:**
  - It runs **one round every 30 game minutes** (`GetSimulationTickInterval`).
  - Hits per round scale with troop count^0.6. Morale is tracked per round.
  - The losing side can retreat after at least 8 rounds; the winner then gets 4 pursuit rounds.
- **Tools for multi-stage battles:**
  - `MapEvent.IsInvulnerable` pauses a battle.
  - `ResetBattleState` resets its outcome.
  - Setting `party.MapEventSide` makes a party join or leave mid-battle.
  - After a mission, `PlayerEncounter.ContinueBattle` lets the player fight the same battle again.
- **No ambush mechanic exists** for field battles. Terrain affects combat through `DefaultMilitaryPowerModel` (attacker/defender × troop class × terrain).

### The `navmesh.bin` format (worked out 2026-12-20)
Both campaign navmeshes parse completely with the layout below:
- `Modules/SandBox/SceneObj/Main_map/navmesh.bin`: the base game.
- `Modules/NavalDLC/SceneObj/Main_map/navmesh.bin`: War Sails. With the DLC enabled this is probably the one the game loads. Confirm in game by checking that the face count is 20,848.

```
File header (48 bytes, little-endian):
  0  char[4]  "RNM1"
  4  int32    payload size (file size − 8)
  8  int32    3                     (version)
  16 int32    decompressed size
  48 ...      LZ4 *block* stream (raw, no frame header) → decompressed payload

Decompressed payload:
  char[4] "NMG9"
  int32   vertexCount;  vertexCount × { float x, y, z }        // map coordinates
  int32   edgeCount;    edgeCount   × { int32 a, v0, v1, b, c, d }  // v0/v1 = vertex indices; a..d still unknown (mostly -1 / 0)
  int32   faceCount;    faceCount   × {
            int32 n;                 // number of corners (3..)
            int32 vertex[n];         // corner vertex indices, in order around the face
            int32 edge[n];           // edge indices
            int32 unknownA;          // always 2
            int32 unknownB;          // always 0
            int32 groupId;           // = TerrainType (1 Plain, 7 Mountain, 4 Forest, 11 River, 18 CoastalSea …)
            int32 unknownD;          // always 0
            int32 flags;             // 4 distinct values (-109, -101, -103, -69); meaning unknown
            byte  unknownF;          // always 0
          }
  ~260 bytes of footer (starts with int 32, then zeros)
```

| Map | Vertices | Edges | Faces | Average land face area |
|---|---|---|---|---|
| SandBox | 16,447 | 33,622 | 17,181 | 16.7 sq units (about 4 units across) |
| NavalDLC | 17,683 | 38,597 | 20,848 | 22.3 sq units; includes 2,112 CoastalSea and 880 OpenSea faces |

**Still to confirm in game:**
- That the face order in the file matches the engine's `FaceIndex`. Compare against `GetFaceAtIndex(i)` and `GetNavigationMeshCenterPosition(i)`.
- That `groupId` matches `PathFaceRecord.FaceGroupIndex`.

The `RegionMapCheck` mod (source in `RegionMapCheck/`) answers both. It writes `report.txt` and `faces.csv` to `Modules/RegionMapCheck/Reports`.

**Confirmed in game (2026-12-21, War Sails enabled): MATCH.**
- The game loads the War Sails navmesh: 20,848 faces, fingerprint 323290376.
- Face numbering is identical to the file's.
- Every face's center and terrain match.
- Each face's center maps back to that face. The check took 84 ms.

**Land layer vs the other layer:**
- The game's land layer holds only Plain, Desert, Forest and Steppe.
- **Mountain (4,794 faces, 23%), RuralArea, NonNavigableRiver, River, the seas and UnderBridge are only found on the other layer** (`CampaignVec2.IsOnLand = false`). So mountains, and surprisingly RuralArea, are not walkable for land parties.
- Region building must treat those faces as impassable for land movement, or as sea where they really are water.
- RuralArea is the ground under towns and castles. Their gates stand 2 to 6 units from the middle, on ordinary land in a neighbouring block (checked offline 2026-12-23).

**Checked offline on both maps:** every face is convex, every face's edges join its own corners, and no edge belongs to more than two faces. Some land and sea faces overlap, so a map position needs its land/sea flag to identify one face.

**Effect on the design:** we have real polygons and real adjacency (two faces that share an edge are neighbours). Regions can therefore be **clusters of navmesh faces**: the editor paints faces into regions. That replaces drawing free-form shapes and assigning faces by their center (§2.1). Region borders then follow real navmesh edges, so region adjacency is exact and no navmesh check is needed.

---

## 2. Proposed architecture

```
 ┌──────────────── Region layer (our C#) ────────────────┐
 │ RegionMap:  faceIndex → regionId,  region graph (edges, │
 │             crossing costs), terrain profile per region │
 │ PartyRegionState: region, transit edge, progress        │
 │ Knowledge:  faction × party → {None,Presence,Size,Full} │
 │ Engagements: regionId → staged battle state machine     │
 └───────────────▲──────────────────────▲─────────────────┘
        Harmony patches           Model subclasses
   (movement, path, encounter)  (speed, visibility, AI, combat, distance)
 ┌───────────────┴──────────────────────┴─────────────────┐
 │        Vanilla Bannerlord campaign + native navmesh     │
 └─────────────────────────────────────────────────────────┘
```

### 2.1 Region data: paint navmesh faces into regions
- A region is a **connected cluster of navmesh faces**, painted in the region painter. The faces come from the decoded `navmesh.bin`.
- **Region adjacency is exact:** two regions are neighbours when a face in one shares an edge with a face in the other, and both faces are walkable.
- At load time the mod matches each face in the file to the engine's face by looking up the face's center (`GetFaceIndex`). That also verifies the file against the loaded map.
- Each region stores:
  - its terrain mix (the share of faces of each terrain type) and a dominant terrain;
  - its center (a face center close to the polygon's centroid, on the main island);
  - land or sea;
  - flags: has a settlement, has a river crossing, has a bridge;
  - "cover" (forest, hills) for stealth and ambush;
  - "watchfulness" for scouting.
- Each edge between two regions stores a crossing cost, built from the terrain of both regions plus any river, ford or bridge between them.
- The region data file (JSON) is checked against the game's navmesh fingerprint (`GetSceneNavigationMeshCrc`) when it loads, so it fails safely if a game update changes the map.

**Granularity:**
- Base speed is about 4–6, encounter radius about 0.5, seeing range about 12. A region a few units across, roughly half a day's march, works well for scouting and ambush.
- That comes to a few thousand land regions. A\* over a few thousand nodes is cheap.
- Size is a setting in the editor, so we can tune it.

**Time scale (checked in code, 2026-12-21):**
- Movement is `Speed × dt` (MobileParty.cs:2840). Game time advances `4320 × dt` seconds (Campaign.cs:894), so one dt is 1.2 game hours.
- Base party speed is 4.6 (DefaultPartySpeedCalculatingModel:93), which is **about 3.8 map units per game hour**.
- **Navmesh polygon sizes, in hours to cross at base speed:**

  | Kind | Faces | 10% | Median | 90% | Over 1 hour |
  |---|---|---|---|---|---|
  | Open land | 11,687 | 0.5 | 1.0 | 1.8 | 48% |
  | Coastal sea | 2,112 | 0.5 | 1.6 | 2.7 | 71% |
  | Open sea | 880 | 1.6 | 3.2 | 4.8 | 98% |

  So 1-hour regions would be mostly single polygons, and their crossing times would vary as much as the polygons do.
- Region counts from the painter's time-based suggestion:

  | Region size | Regions |
  |---|---|
  | 1 hour | ~12,400 |
  | 2 hours | ~6,000 |
  | 3 hours | ~3,700 |
- **Zone of control:** regions inside a town's or castle's territory cost extra time to leave. This is a movement rule in the mod, set per territory, not a matter of region size.

**2-hour blocks (decided 2026-12-21).** These numbers come from a local test split: towns reach 2.5 hours, castles 7.5 hours, regions sized at 2 hours.
- **Land blocks:** 4,517 that can be walked. Time to cross: 1.4 h (10%), 2.2 h (median), 2.9 h (90%).
- **Other land:**
  - 57 town blocks and 76 castle blocks;
  - 1,067 more blocks inside territories;
  - 3,317 blocks of wilds;
  - 709 impassable blocks.
- **Water blocks:** 361 coastal sea, 254 open sea, 147 river, plus 54 stream and under-bridge scraps.

**Where land meets water: the proposal, not decided yet.**
- 770 land blocks touch water: 284 touch coastal sea and 495 touch a river.
- 74 of the 307 villages sit in a block on the shore.
- 29 towns are ports, meaning their block touches the coast or a river (23 coast, 6 river only). No castle block touches water.
- **Three kinds of link between land and water:**
  - **Port:** a town block next to water. Embarking and landing are quick and safe.
  - **Landing shore:** any other open land next to coastal sea or a river. Landing costs time and leaves the party disordered for a while. This is the hook for coastal raids and for ambushes at the beach.
  - **No landing:** mountains and other impassable ground next to water. This follows automatically from the walkable-terrain rule.
- **Rivers:** river blocks are for ships only. Land parties cross rivers where land meets land, at bridges and fords.

**How War Sails handles land and water (read from NavalDLC.dll, 2026-12-21).** The user approved decompiling it; the output is in `_reference/decompiled`.
- **Water ships can use** (`NavalPartyNavigationModel.IsTerrainTypeValidForNaval`): River 11, CoastalSea 18, OpenSea 19, UnderBridge 25, plus Lake, Water and the two Restriction types. NonNavigableRiver 22 (small streams) is not navigable.
- **Land parties can use** (`DefaultPartyNavigationModel`): Plain, Desert, Snow, Forest, Steppe, Swamp, Dune, Bridge, Fording, Beach.
- **Switching between land and sea:**
  - A switch can happen at any shared navmesh edge between a walkable face and a navigable face (`NavigationHelper.CalculateTransitionStartAndEndPosition`, `MobileParty.CheckTransitionParallel`). There are no special landing spots.
  - The edge threshold is 0.5 units.
- **Landing** (`NavalDLCPartyTransitionModel.GetTransitionTimeDisembarking`):
  - Takes 2 hours, which the Shipmaster perk "Unflinching" reduces. It is instant in naval auto-travel.
  - The fleet stays at anchor where the party landed (`Anchor.Position = Position`).
- **Embarking:**
  - **AI parties** can embark at any shore edge. The wait is how long their anchored fleet takes to arrive: instant within 10 units; otherwise distance^0.95 / 35 hours, at least 3 and at most 48.
  - **The player** on land cannot target water (`CanPlayerNavigateToPosition`). The player boards only at a port ("Set sail", with the fleet docked there; "Call fleet" brings it there in 3 to 48 hours) or at their own anchored fleet on the map (`AnchorPoint.OnPartyInteraction`).
  - A fleet anchored in an enemy port can't be used unless the port has been raided.
- **Ports:** a settlement is a port when it has `port_posX`/`port_posY` in `Modules\NavalDLC\ModuleData\settlements.xml` (`Settlement.HasPort`).
  - There are 117: 29 towns, 15 castles, 41 villages and 32 castle villages.
  - The gate is about 5 units from the dock (median; 13 at most).
  - The 29 towns match exactly the 29 the painter found by adjacency. The castles and villages were missed because the port sits a short way off the settlement's block.
- **Ship speed** (`NavalDLCPartySpeedCalculationModel`):
  - River +50%, open sea +44.8%.
  - Shallow-draft hulls are faster on coast, river and under bridges, and slower on open sea.
  - Wind gives up to +150% within 120° of the wind direction.
  - Disorganized −40%; speed is capped at 10.
- **Raiding from the sea:** raid damage and loot get bonuses (Mariner perks) when the raider `IsCurrentlyAtSea`, and the village and castle menus have a "Leave" that returns to sea. Raiding from ships is already a game concept.

**What this means for regions.**
- **Where the painter now stands:** the painter uses the game's 117 ports. Each port links its settlement's land block to the water block where its fleet docks (106 dock blocks: 71 coastal, 35 river).
  - 28 port settlements sit one block back from the water.
  - The mod should treat port → dock as a direct link between the two blocks, not rely on the blocks touching.
- **Shores:** 774 land blocks border navigable water: 495 river, 284 coast and 12 under-bridge. Open sea never touches land directly; coastal sea is always between the two.
- **Proposed rules:**
  - Landing at a shore costs 2 hours, as the game does.
  - **Decided 2026-12-21: landing on a beach outside a port leaves the party disorganized.** Landing at a port does not.
    - **The game's own state:** `MobileParty.SetDisorganized(true)` runs for `PartyImpairmentModel.GetDisorganizedStateDuration`, 6 hours base, longer or shorter with perks (Tactics Swift Regroup, Scouting Foragers, Shipmaster Windborne) and the Calculating trait.
    - **Who it applies to:** only parties of 10 or more men, which is `CanGetDisorganized`.
    - **Effect in the game:** −40% speed, on land and at sea. That is the only effect the decompiled code shows. Raids and siege assaults already disorganize parties the same way.
    - **Hook:** apply it in a Harmony postfix on `MobileParty.FinishNavigationTransitionInternal` when the party has just come ashore (`!IsCurrentlyAtSea`) and `CurrentSettlement` is null. A port landing finishes with `CurrentSettlement` set.
    - **For the region mod, on top of the speed loss:** the party is easier to ambush and fights the first stage of a multi-stage battle at a disadvantage while disorganized. This gives defenders a 6-hour window, about three 2-hour blocks, to catch raiders on the beach.
  - Boarding: at a port, or at the block where the party's own fleet is anchored. AI parties use the same rules, so we drop the game's AI "board anywhere" shortcut.

**Territories (decided 2026-12-21): a second level above regions.**
- Updated the same day: towns and castles have separate reach, set in hours. Defaults are 2.5 hours for towns and 7.5 hours for castles, so towns stay very small and castles hold the chokepoints (Pendraic Castle is the user's good example).
- **Updated again the same day: villages hold territory, and contested land goes by push.**
  - **Villages:** all 307 villages are seats too, with a reach of 1 hour. Territory ids: towns and castles keep 1..133 (file order in map.json `st`); villages are 134..440 in file order.
  - **Conflicts (the user's order: castle, then major settlement, then minor settlement):** weighted push. Each seat still spreads only while its raw travel cost is within its own reach. Where two claims meet, the face goes to the smaller cost ÷ push. Defaults: castle 1.5, town 1.25, village 1.0, all adjustable in the painter.
    - A stronger seat pushes the border deeper into a weaker one's zone.
    - Every settlement keeps its own face, so none is wiped out.
  - **Applied to the painter's saved data on 2026-12-21:** territories at the defaults, then regions suggested at 2 hours over the whole map.
    - Territories: 440 of 440 hold land, 29% of the open land in all (castles 20.4%, villages 5.6%, towns 2.7%). The other 71% is wilds.
    - Regions: 6,235, every face assigned.
    - Land blocks: median 2.2 hours to cross (1.3 h at 10%, 2.9 h at 90%).
    - Block counts: 57 town, 76 castle and 307 village blocks; 1,008 more held blocks; 3,262 blocks of wilds; 709 impassable; 816 water.
- Every town and castle (133) claims a territory: the open land it can reach within a travel-cost radius.
  - Open land is Plain, Desert, Forest, Steppe and RuralArea.
  - Cost per unit is 1 on plain and rural land, higher in forest and desert, lower on steppe.
  - Mountains, rivers and sea block the reach. Small streams (NonNavigableRiver) block too by default; that is a switch.
- Overlapping claims go to whichever seat is cheaper to reach. Castles reach a set share of a town's radius.
- Land nobody reaches is ownerless wilds.
- Small regions never cross a territory border.
- Water is split into its own looser blocks. Coastal sea, open sea and navigable rivers stay apart; open-sea blocks are the biggest.
- The painter computes this as a multi-source Dijkstra over the face adjacency, previews it live, and saves it.
  - Saved in the `terr` collection: one id per face.
  - Territory id is the 1-based index of the towns and castles, in `map.json` order.
- **Measured coverage of open land, with streams blocking:**

  | Reach | Covered |
  |---|---|
  | 28 | 28% |
  | 40 | 46% |
  | 50 | 59% |
  | 80 | 81% |

  Streams barely change the total: 3,971 vs 4,068 faces at reach 28.
- **Odd spots:**
  - Hvalvik and Hakarshus Castle are on an island of their own.
  - Argoron sits in an 8-face pocket of open land.

### 2.2 Movement: quantized by region
- Each party tracks: `CurrentRegion`, `TransitEdge` (from → to, or none), and `Progress`.
- **Patch 1:** a postfix on `ComputeNextMoveDistance` / `ComputeNextMoveDistanceForArmyLeader`. It adds `Speed × dt` to `Progress`, adjusted by region modifiers. A crossing finishes when `Progress ≥ edge.Cost`.
- **Decided 2026-12-21:** the visual style is **B, committed transit**, and Harmony comes from the Steam Workshop mod **Bannerlord.Harmony**. The user subscribes; we reference its `0Harmony.dll` without copying it, and list it as a dependency in `SubModule.xml`.
- **Patch 2:** a prefix on `TryToMoveThePartyWithCurrentTickMoveData`. It controls the position that actually gets written. The two visual styles that were considered:
  - **A. Discrete hops:** the party sits at its region's center and jumps or slides quickly to the next center once the crossing is paid. The board-game look.
  - **B. Committed transit:** the party moves smoothly along the vanilla path at `edge length / (edge.Cost / speed)`. It is still logically "in transit": it cannot stop or turn back halfway, and it changes region at the border.
- **Exceptions:** when the destination (settlement gate, target party) is inside the current or next region, the final approach is left to vanilla so settlement entry and encounter checks still work.
- **Army members** are skipped, because they copy their leader's position.
- **Thread safety:** these patches run on worker threads, so they can touch only per-party state and the read-only RegionMap.

### 2.3 Pathfinding: A* over regions, native paths for the last stretch
- **Prefix on private `MobileParty.ComputePath`:**
  1. Run A\* from the current region to the target region. Edge cost = crossing cost ÷ terrain speed factor for this party (cavalry or foot).
  2. Fill `Path` with native face paths across the next 1–3 regions (at most 128 points) and return early.
  3. When that partial path runs out, vanilla asks for a recompute on its own, which gives a rolling region-by-region path.
- **Don't patch `SandBox.MapScene.GetPathBetweenAIFaces`:** the distance cache calls it too.
- **Distances:** replace `MapDistanceModel` via `AddModel` with one that uses region-graph distances. Check whether NavalDLC registers its own model.

### 2.4 Scouting and information tiers
- Knowledge levels: `None < Presence ("something is in region X") < Size ("about 80 men") < Full (troop list)`.
- **Player:**
  - Postfix `DefaultMapVisibilityModel.GetMobilePartyVisibilityAndInspectedState`.
  - Widen the query in `UpdateVisibilitiesBasedOnPoint` so neighbouring regions get evaluated.
  - The Presence and Size tiers need a custom nameplate or tooltip. That means patching SandBox.ViewModel, which hasn't been decompiled yet.
- **AI:**
  - Subclass `DefaultMobilePartyAIModel` so that `GetBestInitiativeBehavior` only considers parties its faction knows about.
  - Postfix `AiEngagePartyBehavior.AiHourlyTick` to remove unknown targets.
  - Quick first step: `MobileParty.ShouldBeIgnored` and `IgnoreForHours` are already respected by the AI scans.
- **Scouting actions:** scout detachments or the party's Scouting skill raise knowledge of adjacent regions. Knowledge fades over time. Tracks feed the Presence tier.

### 2.5 Sneaking and ambush
- **Detection roll:** when a party enters a region holding hostiles, both sides roll. The inputs are scouting skill, party size, region cover, night and weather.
- **Sneak:** if the mover isn't detected, it stays unknown to the hostiles. It can pass through with no encounter, using the `ShouldBeIgnored` path or the AI model filter.
- **Ambush:** a party that knows of an enemy which doesn't know of it, both in a high-cover region, may start an encounter flagged *ambush*.
  - **Auto-resolve:** advantage through a `DefaultCombatSimulationModel` subclass (`GetBattleAdvantage`, `SimulateHit`).
  - **Player mission:** morale hit and engagement direction (`PatchEncounterDir`) set before `CampaignMission.OpenBattleMission`. Effects on individual soldiers would need the MountAndBlade code.
- **Encounters by region:**
  - Patch `PartyBase.CanPartyInteract` and `EncounterManager.HandleEncounterForMobileParty` so engagement means "same region and detected", not "within 0.5 units".
  - Hook `StartPartyEncounter` to label the encounter: ambush, meeting engagement, or pursuit.

### 2.6 Multi-stage combat
A `CampaignBehaviorBase` runs one engagement state machine per region:

| Stage | What it does | How |
|---|---|---|
| Contact / skirmish | Scouts and ranged troops only, low lethality. Either side may disengage. | Battle paused (`IsInvulnerable`) between rounds; `GetParticipatingTroopCount` limits who fights; `SimulateHit` scaled down |
| Main engagement | Full battle over several rounds. Reinforcements from adjacent regions can join. | Normal rounds; joining sets `party.MapEventSide` |
| Pursuit / withdrawal | The loser retreats to an adjacent region; the winner chooses whether to pursue. | `GetPursuitRoundCount`, `GetMapEventSideRunAwayChance`, then move the loser one region |

- Each stage may span game hours. Between stages, parties can withdraw or reinforce.
- For the player, each stage can open its own mission (`ContinueBattle` already supports fighting again). Or the skirmish stage can be auto-resolved by choice.
- **Implementation options:**
  - a custom `MapEventComponent` subclass (`Update(ref bool finish)`; needs a `SaveableTypeDefiner`), or
  - a lighter dictionary keyed by `MapEvent`, saved with `SyncData`.

### 2.7 Terrain buffs and debuffs per region
These hooks read the region's terrain profile:
- Speed: `CalculateFinalSpeed`.
- Spotting: `GetPartySpottingRange`.
- Combat: `GetBattleAdvantage`, `SimulateHit`, and `DefaultMilitaryPowerModel.GetContextForPosition`.
- Tracks: `DefaultMapTrackModel.GetTrackLife`.
- Food: `DefaultMobilePartyFoodConsumptionModel`.

Most of these are **model overrides through `AddModel`**, which is safer than Harmony patches.

---

## 3. Risks and unknowns
1. **Threading:** movement, pathing and the tactical AI run inside `TWParallel.For`. All region lookups must be lock-free and read-only, and A\* scratch buffers must be per thread.
2. **NavalDLC** probably replaces `PartySpeedModel` and maybe other models (not decompiled yet). Our overrides must wrap whatever model is registered, not assume the default one.
3. **UI for the new information tiers** lives in SandBox.ViewModel and SandBox.View (not decompiled yet).
4. **Settlement approach and encounter distance checks** must keep working at the boundary between region movement and vanilla movement.
5. **Saves:** per-party region state goes through `SyncData`. Removing the mod mid-campaign must leave a playable save.
6. **Possible vanilla bug:** `MobileParty.cs:3829` passes the land/sea switch costs in swapped order. Worth knowing when sea pathing looks odd.

### Findings from public sources
- **No existing mod does region, hex or province movement.** The "province" mods (Calradia Expanded, Europe Campaign Map, Realm Divided) only edit the map and navmesh. This approach appears to be new ground.
- **Best reference for hooking movement:** the open-source **Bannerlord Coop** project. The code we looked at is for 1.3.x, so check every name against the decompiled 1.5.7 code before using it. It patches every `MobileParty.SetMove*` method, the `CampaignTickCacheDataStore.Parallel*` tick methods, and the private path fields (`_pathMode`, `_aiPathNotFound`, `_lastComputedPathNavigationType`). Source: https://github.com/Bannerlord-Coop-Team/BannerlordCoop/tree/development/source/GameInterface/Services/MobileParties/Patches
- **No public tool parses `navmesh.bin`.** We decoded the format ourselves (see §1).
- **The `TerrainType` numbers changed in 1.3.** In 1.2, Water was 0 and Mountain was 1. Code or data from 1.2-era mods needs remapping.
- **API reference:** https://apidoc.bannerlord.com lists public members only, for versions 1.0 to 1.5.7.

---

## 4. Build order
1. **Tooling:**
   - .NET SDK 10.0.405: installed 2026-12-20. Harmony is not installed yet.
   - Mod skeleton: `SubModule.xml`, a Harmony dependency (`Bannerlord.Harmony`), a publicizer for internal types such as `CachedPartyVariables`, and logging.
2. **Map check mod (read-only, no Harmony):** on campaign load, compare every engine face (index, center, terrain, island) with the decoded `navmesh.bin` and write a report. This proves the toolchain and the file format before anything is built on them.
3. **Region editor:** a browser tool that:
   - draws the face-center map;
   - auto-generates starting regions (a Voronoi split seeded from settlements, then split by terrain and rivers);
   - lets you hand-edit polygons;
   - exports the regions as JSON.
4. **In-game region overlay and lookup:** a debug drawing of region borders, and "which region am I in" on hover.
   - **Milestone 1 (started 2026-12-21):** the `RegionMovement` mod, with no Harmony and nothing written to saves.
     - It loads the painter's regions from `ModuleData/regions.json` and the faces from `navmesh.bin`.
     - It builds the region graph: neighbours, crossing hours, kind, and shore and port links.
     - It shows a message whenever the player's party enters a new region, and writes a graph report.
5. **Region movement:** §2.2.
   - **Milestone 2 (built 2026-12-22, v0.2.0, needs Bannerlord.Harmony 2.4.3):** committed region crossings for every land party, the player's and the AI's.
     - **A crossing:** two legs, first to the middle of the longest walkable edge shared with the next region, then to that region's anchor.
       - The anchor is the village, or else the walkable face nearest the region's middle (corrected in v0.4.2).
       - When the destination point lies in the next region, the second leg ends at the destination instead.
       - Once started, a crossing ignores new orders until it finishes.
     - **Timing:**
       - Each leg costs half the region's `BaseHours = sqrt(area) / 3.83`, scaled by how far the party actually is from the border.
       - Progress per tick is the game's own move distance ÷ 3.83, so the game's speed model sets the pace: terrain (forest −20%, desert −10%, snow), perks, cargo, wounded and so on.
       - The painter's terrain costs are therefore used only for choosing routes, to avoid counting terrain twice.
     - **Route:** A* over regions on foot, cost (Hours_a + Hours_b) / 2 per step. Water and impassable blocks can only be the start or the end. The route is cached until the destination's region changes.
     - **Hooks (Harmony):**
       - A transpiler on `MobileParty.ComputeNextMoveDistance` and `ComputeNextMoveDistanceForArmyLeader` calls `AdjustMoveDistance(this, ref variables.NextMoveDistance)` before every return.
       - A postfix on `GetTargetCampaignPosition` swaps the movement target for the crossing's point.
       - The game's own path finder still does the walking, so parties stay on the navmesh.
     - **Left to the game (vanilla movement):**
       - Parties at sea or landing, in battle, in or besieging a settlement, or attached to an army (they follow their leader).
       - Movement inside a single region.
       - Destinations with no route on foot. In the offline test, 6% of random land pairs (islands) had none.
     - **Safety:**
       - A leg more than 3 base hours overdue is dropped, and that party moves normally for 4 hours.
       - Worker-thread errors are reported once on screen and written to `Reports\movement-error.txt`.
       - State is kept in memory only, so saves are unchanged.
     - **Offline test result:** Pendraic Castle → Rhotae at base speed takes 25 crossings and 49.9 h. A straight line at the same speed would take 39.3 h.
   - **Milestone 3 (built 2026-12-22, v0.3.0): block encounters.** User decisions: spread parties out; pause only for hostiles; the single choice is "Meet"; AI engages within its own or a neighbouring block.
     - **Spreading:**
       - Each party has a seed: an FNV hash of its `StringId`, stable across sessions.
       - The seed picks its own stopping point in each block: an open-land face weighted by area, then a point inside it pulled 25% towards the middle.
       - It also picks its own crossing point: a walkable shared edge at least 25% as long as the longest one, at up to ±60% along it.
       - Offline: 40 parties entering one block stopped at 40 different points and crossed at 36.
     - **Player (`BlockPrompt`):**
       - When a visible hostile shares your block, the game pauses and lists every visible party there, hostiles first, with men, fit and wounded.
       - **Meet** opens the normal encounter menu, through the game's own contact call `target.OnPartyInteraction(MainParty)`. **Carry on** closes the list.
       - Each hostile is announced once per visit to a block.
       - **Ctrl+B** lists everyone in your block at any time.
       - No prompt while in a battle, settlement, menu, encounter, or someone else's army.
     - **API (`BlockEncounters`, for scouting, sneaking, ambush and other mods):**
       - `BlockOf(party)`: army members count as being where their leader is.
       - `AreNeighbours(a, b)`: same block, or any shared border (walk, sail, shore or port).
       - `InReach`, `MayEngage(actor, target)`, `AddEngageRule` / `RemoveEngageRule`: the newest rule with an opinion wins; the default is `InReach`.
       - `PartiesIn(block)`, `Meet(actor, target)`.
       - Events, main thread: `BlockChanged(party, from, to)` and `PartiesMet(arriving, present)`. A pair arriving together meets once.
       - Occupancy is recounted every 0.1 s of real time and skips parties in settlements or attached to armies. The first count after loading raises no events.
     - **AI:**
       - A postfix on `DefaultMobilePartyAIModel.GetBestInitiativeBehavior` drops any engage, chase or flee target that `MayEngage` forbids. War Sails' model calls the default one first.
       - The game's own search radius (3 × encounter-joining radius 3 = 9 units) is about one block plus its neighbours, so it was left unchanged.
       - Long-range hunting decided hourly (`AiEngagePartyBehavior`) is unchanged: hunters walk block by block, and contact is the game's usual one.
   - **v0.3.1 (2026-12-22): skeleton for actions, stances and scouting.** No change to play yet beyond the button name.
     - **Actions (`BlockActions`, `IBlockAction`):**
       - Each action has an Id, a Label, `IsAvailable(actor, target, out reason)` and `Execute`.
       - Only **Interact** is registered: same block, opens the normal encounter menu. It replaces "Meet"; `BlockEncounters.Act(id, actor, target)` runs any action.
       - The prompt adapts: with one action the button is that action. With several, picking a party opens a second list, where unavailable actions appear greyed out with the reason.
       - Planned actions: ambush, attack, harass.
     - **Stance and state (`PartyStates`, `PartyConduct`):**
       - Stance is one of Marching (the default), Screening, Hiding or Camped; state is the number of scouts, capped at the party's fit men.
       - Kept in memory only and read by nothing yet. It needs saving (`SyncData`) once it affects play.
     - **Scout screens (`ScoutingRules`, placeholder numbers):**
       - The main body sees its own block. Scouts push the screen one block out, except when Hiding or Camped.
       - Detection uses √size for the main body plus √scouts × a stance factor. Only scouts count one block out, at ×0.7.
       - Concealment goes up with Hiding (×2) and cover, and down with √size.
       - Two screens touch when the blocks apart ≤ reach A + reach B. So two screening parties two blocks apart have scouts meeting in the block between them, and a screen one block out reaches the other party's main body: the "attack from one block away" case.
       - Clash chance over h hours is 1 − e^(−0.05·√(scouts A × scouts B)·h). Against 10 enemy scouts, one hour gives 27% with 4 scouts and 55% with 25.
       - `BlocksApart` is a breadth-first search over any border, up to 2.
     - **Next to wire up:**
       - Feed `Detection` and `Concealment` into visibility (§2.4) and into the `MayEngage` rules.
       - Roll scout clashes hourly for touching screens, as a small skirmish or loss of scouts.
       - A stance and scouts control for the player.
       - Ambush, attack and harass actions gated on who has spotted whom.
   - **v0.4.0 (2026-12-23): the AI thinks in blocks; camouflage, lookout and unwieldiness.** Replaces the v0.3.1 detection and concealment formulas. All numbers are first guesses in `ScoutingRules`.
     - **Distances (`BlockDistances`, `AiAwareness`):**
       - Postfixes on `GetDistance` (settlement to settlement, party to settlement) in the default and War Sails distance models replace land distances with block-route hours × a scale. Other land overloads build on these two.
       - The scale is measured at load: the middle ratio between the game's distances and ours, over each fortification and its four nearest. This keeps the AI's distance limits meaningful. It is written to `Reports\report.txt`.
       - One table per settlement block, made on first use (161 ms for all 440 offline).
       - Sea and mixed trips, and places with no block route on foot, keep the game's distance.
     - **Dangers on the road:** at each crossing, every AI party heading for a place looks up to two blocks out for stronger, aggressive enemies it has *seen*. Those blocks cost 6 extra hours and are remembered for 8 hours of travel. The player's own route is not changed.
     - **Lookout (`Detection`):** (6.5 for the body + 3·√scouts × stance) × the game's scouting skill and perks.
       - ×1.4 for villagers and patrols (local knowledge), ×0.5 at night.
       - Up to ×2 for time in the block (4 h time constant on foot, 2.5 h when the scouts have horses, spare riding horses included).
       - One block out: body ×0.3, scouts ×0.7. Two out: ×0.15 and ×0.3. Beyond that, nothing.
     - **Camouflage (`Stealth`):** 100/√(bulk + 30), where bulk = men + 2 per beast + 0.5 per horse, divided by up to 2 for the share of scouts.
       - × cover (0.69 open to 1.41 forest), × up to 1.25 on the culture's home terrain, × 1.5 when Hiding.
       - Equipment beyond horses and beasts is not counted yet.
     - **Seen** means lookout ≥ camouflage. No dice, so nothing flickers. Friends, fights, sieges, parties in settlements, quest parties and anything at sea always count as seen.
     - **Unwieldiness (`CanCatch`):** the chaser needs the quarry's speed × (1 + 0.1 per doubling of size over max(40, quarry's men)). Party speed already carries size, baggage and horses.
       - Only a weaker party that has seen the chaser slips away, so surprise still works.
       - The game scores a nearby attack ×100 whatever the speeds; a postfix on `CalculateInitiativeScoresForEnemy` zeroes that when the quarry would slip away.
     - **Unseen enemies:** skipped *inside* the loop of `GetBestInitiativeBehavior` (a transpiler on its one `ShouldBeIgnored` check). The old filter ran after the loop, so an unreachable best target could hide a real threat.
     - **Player:** same rules. Unseen parties are not drawn or listed, and Interact with a hostile that would slip away is refused with the reason. The block list shows your lookout and camouflage.
     - **Default scouts:** half of a patrol (up to 30, Screening); otherwise a tenth, at least 5 where there are the men, at most 25.
     - **Known gaps:**
       - Lords choosing to hunt other lords (`AiEngagePartyBehavior`, hourly) still know where they are.
       - Time in a block restarts when a save is loaded.
       - Scouts are not a separate detachment yet, so an army can't send its own scouts to deal with bandits.
       - Bandit numbers may grow now that lords rarely catch them; watch this in game.
   - **v0.4.1 (2026-12-23): scouts protect friends (`ScoutGuard`).**
     - A party's scouts watch over friendly parties in its own block and every block around it. Camped: own block only. Hiding: no one.
     - They hold off 2 bandits per scout × the stance factor (Screening 1, Marching 0.6). By default that is 30 for a 30-man patrol, 12 for a 100-man lord and 30 for a 600-man army. Several guards add up.
     - Guards are lords, patrols and the player, of the same faction or an allied kingdom, on land and not in a fight, siege or settlement. Villagers, caravans, garrisons and militia don't guard. A party's own scouts don't count for itself.
     - Bandits in the prey's block and in the attackers' own block count as one group, so bands can gang up and beat the guard.
     - **Deterrence (the main effect):** the bandits' attack score is zeroed. It applies whether or not the guards have found the bandits, so hidden bands are put off too.
     - **Protection:** a prefix on `MobileParty.OnPartyInteraction` stops the fight at contact when guards arrived during the chase. Quest bandits and quest prey are exempt.
     - Fights already under way are left to the game's own AI, which sends nearby friends to join.
     - Not modelled yet: scouts lost while protecting, and bandits moving away from well-guarded blocks.
   - **v0.4.2 (2026-12-23): faults found by checking the code against the game's, before the first in-game test.** No new features.
     - **Town and castle blocks can't be walked on.** 133 blocks (125 of the 133 town and castle blocks, and 8 others) are all RuralArea. The old route search went through them: 47% of routes between settlements did, and those parties would have been stuck for hours.
       - Crossings, stopping places and anchors now use `RegionMap.Walkable` (Plain, Desert, Forest, Steppe) only. `OpenLand` still includes RuralArea, so block kinds and sizes match the painter.
       - Parties enter towns and castles as before: the gate is the destination, and it stands in a neighbouring block.
       - **For the painter, not decided:** merge each footprint into its gate's block, so that a town's block is the one you enter it from. The painter's seats are the settlements' middles, not their gates.
     - **Parties froze at the end of a leg.** A move of exactly the distance left can round up; the game then subtracts the whole path from it and nothing remains. In the offline test, 13% of crossings at 30 fps on fast-forward lost 3 hours this way. Moves now stop 0.01 short of the point.
     - **Interact did nothing on a party already chasing the player** (`MobileParty.OnPartyInteraction` ignores that case). It now opens the encounter directly.
     - **Trips to a point at sea** (ports) are always left to the game. A crossing's points are marked as land, so one ending at sea would have been invalid.
     - An error in the main-thread updates no longer closes the game: it is written to `Reports\update-error.txt`, and scouting and block lists switch off until the next load.
     - "Scouts drive off" is shown once per band per hour, not every frame.
     - **Known gap:** a party with ships whose destination can also be reached on foot always walks.
6. **Region pathing:** §2.3.
7. **Information tiers and AI knowledge:** §2.4.
8. **Region encounters, sneaking and ambush:** §2.5.
9. **Multi-stage combat:** §2.6.

---

## 5. Planned rules, written and tested offline (2026-12-24)

The logic for what comes after region movement. **Nothing in the running mod uses it, so 0.4.2 plays as before,** and none of it has run in the game. It is in `RegionMovement/src/Rules`, uses no game types, and takes its random numbers from outside. Every number and switch is in `PlanSettings.cs`; all are first guesses. Points marked UNDECIDED use our suggested answer until the user decides.

**Stances** (`Stances.cs`)

| | Speed | Rest | Counts after | Being surprised |
|---|---|---|---|---|
| Marching | 100% | 100% | at once | normal |
| Screening | 90% | 90% | 0.5 h | 20 points less likely |
| Hiding | 60% | 80% | 1 h | 10 points less likely |
| Camped | none | 150% | 1 h, and 1 h more to strike camp | 15 points more likely |

- Until a new stance counts, the party gets the benefit of neither. Camp can't be pitched during a crossing.
- The AI hides from a stronger enemy it can't outrun, camps at night or with many wounded unless it is in a hurry, and screens in enemy land. Bandits hide in woods, patrols screen.

**Actions** (`FieldActions.cs`)
- **Ambush:** same block, you have found them, they haven't found you, cover of at least 0.45. A disorganised target, such as one just landed on a beach, needs no cover (§2.1).
  - Full surprise: 3 rounds, 23 morale lost (UNDECIDED, see the stages below), 40% of the men ready. Half: 1 round, 8 morale, 70% ready. Otherwise an ordinary attack.
  - The chance rises with how well hidden the ambusher is, lying in wait, and a disorganised or camped target.
- **Attack:** in the same block, or from the next one when screening. Contact then comes after the crossing, and a target that sees it coming is warned. Weaker, faster parties still slip away.
- **Harass:** scouts or horsemen pick off a few men, slow the target by up to 40% and wear its morale, without a battle unless they are pinned. In the test, 30 raiders cost 300 poorly guarded men about 12 in 8 hours for 2 of their own; against a good screen they lost 11 for 3. The target may halt and drive them off.
- Fights are labelled meeting, attack, ambush or pursuit.

**Scouting and sneaking** (`Knowledge.cs`, `Detachments.cs`)
- Knowledge has the four levels of §2.4. Size begins exactly where today's "seen" does; presence lies just below it. It fades from full to size after 6 h, to presence after 12 more, and is gone after another 12.
- Guessed sizes are up to 30% off and don't flicker. Tracks give presence only. Rain and storms shorten sight and wash out tracks.
- A sneaking route goes round blocks where the party would be found, for up to 8 extra hours each.
- **Detachments:** at least 4 scouts go to a block and watch it, or shadow a party. They stay out for up to 24 h, see and hold off bandits like a small screening party, and turn back after losing over a third.
- **Scout clashes** use the chance of v0.3.1. The losers lose about 25% of their scouts, the winners 8%.

**Big armies** (`BigArmyRules.cs`), besides `CanCatch`, which is in play. Party speed already carries size, so none of this slows an ordinary march.
- **Column:** an army on the move needs time to form up. 600 men with their beasts have a tail of 0.8 h.
- **Orders** take longer: a change of stance takes 600 men 1.65 times as long as 100.
- **Narrow crossings** cost very big armies up to 2 h.
- Helpers for marching in several columns, and for how long a block can feed an army.

**Battles in stages** (`StagedBattle.cs`)
- **Skirmish:** shooters and horse, few losses. Either side may leave unharmed. It ends when one side presses, or after 3 hours if both only hold.
- **Main fight:** withdrawal only after 8 rounds. A side runs at 20 morale. An ambush starts here, at full or half surprise, without a skirmish; one that fails to surprise is an ordinary attack and opens with a skirmish.
- **Pursuit:** 4 rounds if the winner wants it. The loser ends up disorganised in a neighbouring block, or is trapped if there is none free.
- Friends in neighbouring blocks can join after their crossing. All stages are one battle with one id.
- Who falls is for the game or Auto-resolve to say; `PlainRound` only stands in for tests.
  - `PlainRound` weakens the surprised twice: fewer men are ready, and those strike at 40%. The odds in option 3 include both. That the surprised are easier to hit is not a Map rule. UNDECIDED: Auto-resolve uses the ready share and "easier to hit" instead of the 40%. The target, UNDECIDED, is that 60 men who fully surprise 100 equals win about 6 times in 10.
  - **Morale lost to full surprise: 23,** a first guess, UNDECIDED. It rests on Auto-resolve's model, the one meant for play: 38% wins at 20, 52% at 22, 65% at 24. That is steep, and comes from one matchup only (pikemen, open ground). `PlainRound` is harsher on the surprised, about 59% at 20 and 95% at 23, but it is for tests only, so its figure is no guide to play.
- **When unready men join:** the first round is fought with those ready at the start. The rest come up evenly over the column's tail, at least one round (`AllReadyRounds`): a landing party is complete by its second round, 1,500 men on the march after about 3.5 rounds. For the surprised it starts with the last round of surprise.
- `BattleBook` holds what other modules may know, and `bridge/` offers it as `IBattleSettings` in the contracts. Both are switched off (`PublishBattles`), and nothing in the game fills the book yet. Checked offline with the real contracts library (`bridge-check/`).

## 6. Options

For the user to narrow down. **Everything here is UNDECIDED.** The code uses the recommended choice.
**Tested** = the logic exists and passes offline tests. **Planned** = only described. Nothing here has run in the game.

| # | Choice | What each option changes in play | Recommended | What depends on it | State |
|---|---|---|---|---|---|
| 1 | Who may ambush | **a.** Any unseen party in cover: chances come up on the march. **b.** Only one that has hidden for an hour: ambushes are planned traps | a, as in §2.5; hiding first already improves the odds | How common ambushes are; the AI's use of Hiding | Both tested (`AmbushNeedsHiding`) |
| 2 | Dice for surprise | **a.** A chance of full, half or no surprise: tense, sometimes unfair. **b.** No dice: the better hidden always succeeds, as with seeing today | a | What the player can be shown beforehand | Both tested (`AmbushWithoutDice`) |
| 3 | How strong surprise is | **a.** As now: a full ambush is meant to let 60 beat 100 about 6 times in 10 (expected in Auto-resolve's model, not yet run at 23), and equal sides win nearly unhurt. **b.** Weaker: a bonus, not a decision | a for the first trial, then likely weaker | Auto-resolve and Battle AI through `BattleSetting`; how dangerous bandits are | a tested; b is a change of numbers |
| 4 | Attack from the next block | **a.** Only when screening: gives scouts a purpose. **b.** Never: simpler, all fights start in one block | a | Stance control for the player | Both tested (`ScreeningAttackReach`) |
| 5 | How harassing works | **a.** An hourly toll while the party stays near. **b.** The raiders leave as a detachment of their own and can be caught away from home | a first; b once detachments work | Detachments (8); Units, for who the dead are | a tested; b planned |
| 6 | Who shares what they know | **a.** Nobody. **b.** The faction, at a rider's pace. **c.** The whole faction at once: hiding is nearly pointless in enemy land | b | How far lords can hunt lords they haven't seen; saving | All three tested (`Sharing`) |
| 7 | The "something is there" level | **a.** Show a block as suspicious before you know who it is. **b.** Only seen or unseen, as today | a, after the first game test | New map display for the player | a's rule tested; its display planned |
| 8 | Scout detachments | **a.** Counted by the mod, drawn as a marker: cheap. **b.** Real parties on the map: visible and attackable, but more parties, more AI and saves that need care. **c.** None, only the party's screen | a | Player's control; harassing (5); armies dealing with bandits | a's rules tested, its marker planned; b planned; c is today |
| 9 | Losses among scouts | **a.** Clashes kill scouts. **b.** They only push the losers' screen back for a few hours | a, with low numbers | Units: whose men are lost | Both tested (`ClashLoser` and `ClashWinner` at 0) |
| 10 | What makes big armies clumsy | **a.** Slow to form up and to change orders, and queues at narrow crossings. **b.** Also hunger: a block feeds an army for a few days only. **c.** Only today's trouble catching small parties | a; b later | b touches food, so Technology and the game's supply; a feeds "men ready" (3) | a tested; for b only a sum of days is tested; c is in play |
| 11 | Marching divided | **a.** An army may split into columns: readier and harder to see, but beaten one by one. **b.** Always one body | b for now; a is a large step for the AI | Army handling, joining battles (14) | One column's figures tested; splitting and joining planned |
| 12 | Stages of a battle | **a.** Skirmish, main fight, pursuit. **b.** Main fight and pursuit only, close to the game | a | Auto-resolve, Battle AI; Units counts one battle once | Both tested (`SkirmishStage`) |
| 13 | Fighting at night | **a.** Battles go on. **b.** They pause until morning, so help can come and either side can slip off | a; b suits sieges and very big battles better | Battle length on the map | Both tested (`PauseAtNight`) |
| 14 | Who can join | **a.** Friends in the same or a neighbouring block, after their crossing. **b.** Same block only | a: it makes holding on worthwhile | Battle length, big armies (10) | Both tested (`JoinFromNextBlock`) |
| 15 | What the player plays | **a.** Skirmish and pursuit are worked out, the main fight is played. **b.** Every stage is its own battle. **c.** One played battle, stages only for the AI | a, with b as a choice per stage | Combat, Battle AI; how men and wounds carry over between stages | Planned |
| 16 | After a defeat | **a.** The loser falls back one block, disorganised. **b.** It scatters, as in the game | a | Movement, the 6-hour disorganised state | The choice of block tested; moving the party planned |

**Suggested order, after the first game test of 0.4.2:** the player's stance and scouts (saved from then on), ambush and attack, detachments and shared news, big armies, then stages. Harassing fits in after detachments.
