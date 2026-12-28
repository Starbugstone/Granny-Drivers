# Four-granny racing

The three neighborhood circuits now start with character selection. Pick one granny;
the other three become opponents, exactly once each. A character keeps the same model,
walker number and driving stats whether controlled by the player or AI. Selection is
remembered across races/tracks for this application session. The original Quiet Sunday
solo scene remains a legacy test scene.

| Granny | Number | Acceleration | Grip | Top speed | AI character |
| --- | ---: | ---: | ---: | ---: | --- |
| Agnes “All-Rounder” | 07 | 1.00× | 1.00× | 1.00× | Balanced, moderate risk and heat discipline |
| Mabel “Leadfoot” | 12 | 0.92× | 0.92× | 1.12× | Fast straights, frequent overtakes, higher heat tolerance |
| Dot “Quickstep” | 23 | 1.15× | 1.02× | 0.93× | Quick acceleration, frequent tactical decisions |
| Pearl “Railgrip” | 31 | 0.94× | 1.16× | 0.96× | Consistent grip, cautious obstacles, defensive items |

These multiply the existing common walker tuning, including reverse and boost where
appropriate. They are starting values for human balancing, not an assertion that all
four perform equally. Profiles live in `Assets/GrannyRacer/Settings/Roster/`.

## Controls and race flow

Use mouse buttons or Left/Right/D-pad on selection; Enter/controller A starts the countdown.
Driving controls remain WASD/arrows, Space/A boost, Shift/RB hop/drift, R/Y recovery and
Esc/Menu pause. **F / LB uses the one held item.** Q/E remain reserved for side attacks.
F2 shows AI telemetry. Restart and track travel return to selection with the last choice
highlighted; an in-place `StartRace()` restarts the same selected roster.

Nobody drives or uses an item during selection/countdown. The player receives the existing
timed-start mechanic. AI starts normally at GO. Pausing freezes race and item timers.
On the player's finish, the race stops and the results show completed racers' finish times
plus the checkpoint-based order of racers still on course. Actual finish places are locked;
an opponent which finishes first cannot be overtaken in the standings or restarted by pause.

## How the AI drives

`AiRacerInput` implements the same `IRacerInputSource` interface as player input. The
existing `ArcadeWalkerController` handles throttle, brakes, steering, traction, collisions,
boost, grass slowdown, slippers and gravity for everyone. AI does not move the transform
along a spline, ignore colliders or receive hidden speed bonuses.

1. **Read the road.** `RaceRoute` caches the actual generated road's closed polyline,
   cumulative metre distances, widths, curvature and ordered checkpoint locations.
   It projects the racer onto that line and looks ahead by 6 metres plus 0.32 seconds of speed.
2. **Steer smoothly.** A pursuit calculation converts target bearing into desired yaw.
   It compensates for lateral slip and divides by the controller's current steering authority.
   This respects high-speed steering limits and each granny's real grip.
3. **Brake before bends.** Curvature determines a corner speed; preview distance includes
   braking distance. The brain lowers its target speed before a corner rather than braking
   only after reaching it. Risk tolerance and grip affect corner pace.
4. **Choose an overtaking lane.** At each tactical decision, the brain scores left, middle
   and right positions inside the road width. Costs include predicted rival occupancy,
   obstacle clearance, traps, distance from the current lane, and personality preferences.
   A lane commitment timer and gradual lateral movement reduce indecisive weaving.
5. **Sense physical obstacles.** Three nonallocating sphere casts and the cached racer list
   detect nearby blockers. When no clear route exists, the racer slows down. Each brain
   makes decisions every 0.14–0.22 seconds in the supplied profiles, while steering runs
   with physics. This is local avoidance, not global navigation around arbitrary scenery.
6. **Manage heat.** Boost needs a sufficiently straight, clear road and a speed target
   above cruise. Mabel stops at 92% heat, Dot at 83%, Agnes at 80%, Pearl at 73%.
   Once cooling, they wait until 28% before resuming. Burnout uses the same slowdown and
   replacement system as the player. No special AI cooling advantage is applied.
7. **Make bounded mistakes.** Seeded personality-based hesitation briefly reduces desired
   speed by 15%. It never deliberately crashes, changes checkpoint progress or forces a loss.
8. **Recover fairly.** Low speed for two seconds triggers a brief reverse attempt.
   Continued blockage, sustained wrong-way/off-road travel, or a missed required gate uses
   the existing recovery to the last validated checkpoint. Recovery grants no checkpoint,
   adds two seconds of item-hit protection, and is reported in telemetry.

The current AI deliberately uses the main road. It does not yet plan driveway shortcuts,
charge drift boosts, shove rivals, remember grudges or change difficulty during a race.
Those are possible follow-up tasks, not hidden features in this implementation.

## One item slot, shared rules

There are three rows of three gold pickup boxes per track. An empty slot can collect one
random item. **A full slot leaves the pickup untouched and never replaces the held item.**
Boxes respawn after five seconds. Item draws are seeded and equally weighted; position,
player/AI control, and losing a race do not improve the odds.

Using an item empties the slot. A 0.75-second shared cooldown prevents immediate chaining.
An active shield is an effect, not a second stored item; after the cooldown the now-empty
slot can collect another item. This rule applies identically to all four grannies.

| Item | Effect | AI use decision |
| --- | --- | --- |
| Tea boost | Adds up to 7 m/s, under the normal boost cap, for 1.7 seconds. Cannot bypass burnout. | Save for a grounded, clear straight with heat below the personality limit. |
| Umbrella | Four-second protection against one wool hit; the first blocked hit consumes it. | Raise it for a nearby trap; defensive Pearl may also cover against a close pursuer. |
| Wool trap | Drop a visible patch behind the walker. Arms after 0.6 seconds, lasts up to 14 seconds; contact reduces speed for 1.3 seconds. | Drop when a rival is 2–16 metres behind and near the same lane; aggression sets hesitation. |

A defensive item held for at least eight seconds may also be used before an available
pickup 28–42 metres ahead. This trades an idle item for a chance to collect a useful new
one; it still obeys the single-slot and cooldown rules.

Dropping wool checks for ground. An airborne granny cannot use an item. A failed tea boost
or full trap pool preserves the held item. Twelve traps are pooled. Owners receive only
1.5 seconds of immunity to their own newly dropped trap, then obey the same contact rules.
Hops can clear traps. A hit gives additional repeat-hit protection; recovery is also protected.
Traps cannot award race progress, hit finished racers, cause uncontrolled spins or stun-lock.

The HUD shows the held item and use feedback. Gold boxes, coral wool patches and teal
umbrella canopies are functional placeholder visuals. Original short synthesized cues
announce the player's pickup, use and hit/block. Dedicated item models, animations and a
final audio pass are explicitly deferred; the granny models themselves are Blender assets.

## Identity and art

Agnes retains the integrated v3 model. Three art agents worked in separate staging folders:
Mabel has swept silver hair, an orange cardigan and racing scarf; Dot has short curls,
a headband, wider teal cardigan and pouch; Pearl has a lavender hat, pearls and violet coat.
The owner reviewed these drafts and requested distinct walker numbers; the physical number
glyph meshes now read 12, 23 and 31. Agnes retains 07.

`GrannyAppearance` maps the chosen character and walker meshes to the existing named bones,
so eyes, expressions, slippers, animation states and VFX sockets retain the common rig.
Additional accessories use the same bones. Portraits are actual Blender renders and use
aspect-preserving display. Original source files and existing Unity metadata are preserved.

| Asset | Character triangles | Walker triangles | Character body bounds X/Y/Z, m | Character materials |
| --- | ---: | ---: | --- | ---: |
| Agnes | 44,736 | 7,728 | 0.6833 × 0.5339 × 1.5670 | 1 |
| Mabel | 44,952 | 7,784 | 0.6833 × 0.6966 × 1.5634 | 1 |
| Dot | 44,898 | 7,840 | 0.6833 × 0.5061 × 1.4939 | 1 |
| Pearl | 44,616 | 7,784 | 0.7260 × 0.6389 × 1.6782 | 1 |

Bounds are the body mesh (hair/clothes included), not a sum of all accessory bounds. The
shared walker is 0.8720 × 0.8269 × 0.9720 m and has one additional palette material.
Counts exclude separately equipped slippers/VFX. Four animated racers need human frame-rate
and camera review; these counts alone are not a performance claim.

## Setup and reproduction

No manual scene wiring is required for the installed circuits. Open
`Assets/GrannyRacer/Scenes/Tracks/Circuit_SuburbSquare.unity` and enter Play mode.
The same selection and roster are configured in Maple Gardens and School Run.

If rebuilding from source, use **Granny Racer > Roster > Install Four Granny Race**. It
updates the existing three scenes through Unity APIs, preserving circuit geometry. The
circuit builder also installs the roster when generating a new circuit. The original
solo POC builder remains available. Do not hand-edit scene YAML.

**Granny Racer > Roster > Import Reviewed Roster Models** consumes
`Blender/Exports/Roster/{Mabel,Dot,Pearl}/`. It explicitly configures Generic rig,
43-bone skinning, four weights per vertex, facial blendshapes, unit scale, imported normals,
calculated tangents, no mesh compression, no root motion or imported base-model animation,
and material remaps. The original v3 animation clips drive all models.

Portable generator/render/validation scripts are in `Blender/Scripts/`:
`create_granny_mabel.py`, `generate_dot_quickstep.py`, `generate_granny_pearl.py`, and the
corresponding render/validate scripts. Each accepts repository/output-root arguments;
they refuse to overwrite a source without an explicit force option. Editable sources are
`Blender/Source/Characters/CHR_Granny_Mabel.blend`, `CHR_Dot_Quickstep.blend`, and
`CHR_Granny_Pearl.blend`. Blender sources/tooling remain ignored by existing repository policy.

## Debugging, testing and limits

F2 displays state, target speed, heat, lateral lane, stuck timer, recovery count and item target.
Select an AI racer and enable Draw Debug to see its road polyline and pursuit target in
the Scene view. Profile Inspector fields expose aggression, risk, heat ceiling, caution,
defensiveness, overtake preference, error rate, decision interval and pace.

The existing runtime assembly owns these tightly coupled racing components; no packages
or additional assembly boundaries are introduced. Route calculations, roster assignment,
item inventory/cooldowns and tactical decisions have EditMode coverage. PlayMode tests
exercise real colliders, ordered gates, all three tracks, controller selection, animation,
pause/reset, and item usage. Validation results and any corrected failures are recorded
below after the final run. Human playtesting and artistic/audio acceptance are still separate.

Known limits: AI uses local three-lane avoidance and can need checkpoint recovery if boxed
in; AI does not yet drift or take shortcuts. Selection is session-local, not saved to disk.
Trailing finish positions are frozen at the player's finish rather than simulated to their
own finishing times. Item visuals are placeholders. No rubber-banding, difficulty levels,
online mode, progression or expanded item roster was added.

## Validation results

Final automated validation completed on 2026-10-03:

- **EditMode:** 127/127 passed after the final standings change
  (`Logs/test-results-editmode-20261003-122703.xml`).
- **PlayMode:** the broad run passed 55/57; its two initialization failures were corrected.
  The focused rerun passed 11/11, covering both failed cases and all nine four-granny tests
  (`Logs/test-results-playmode-20261003-121830.xml`). A final 1/1 regression then passed
  for permanent finish order, pause, and frozen trailing results
  (`Logs/test-results-playmode-20261003-122754.xml`). These are separate runs, not a claim
  that the original broad run passed 57/57.
- **Windows development build:** succeeded and produced
  `Builds/Windows-Development/GrannyRacer.exe`. Unity reported one recovered build-worker
  error and one symbol-upload warning, detailed below. The build wrapper exited zero.
- **Built-player smoke check:** exited zero after capturing selection, all four imported
  characters and the race start. No managed exception was found in
  `Logs/roster-player-review.log`. This automated check is not a human playtest.

Actual built-player captures: [selection](Art/Previews/Roster/Unity/Selection.png),
[Agnes](Art/Previews/Roster/Unity/agnes_Unity.png),
[Mabel](Art/Previews/Roster/Unity/mabel_Unity.png),
[Dot](Art/Previews/Roster/Unity/dot_Unity.png),
[Pearl](Art/Previews/Roster/Unity/pearl_Unity.png),
[race start](Art/Previews/Roster/Unity/RaceStart.png).
The front-view portraits use a separate review viewpoint; floating name labels still
face the gameplay camera in those captures.

Source validation has passed for all three revised models without errors or validation
warnings. Blender prints the existing
`DeprecationWarning: 'Material.use_nodes' is expected to be removed in Blender 6.0`.
Unity mesh counts and rig audit: [ROSTER_UNITY_IMPORT.txt](Art/ROSTER_UNITY_IMPORT.txt).
Detailed source/export/number-plate evidence is in [RosterValidation](Art/RosterValidation).
Updated source previews: [Mabel 12](Art/Previews/Roster/Mabel.png),
[Dot 23](Art/Previews/Roster/Dot.png), [Pearl 31](Art/Previews/Roster/Pearl.png).

Initial compile failure, corrected by qualifying `UnityEngine.Camera.main`:
`GrannyRaceSession.cs(30,26): error CS0234: The type or namespace name 'main' does not exist in the namespace 'GrannyRacer.Camera' (are you missing an assembly reference?)`

The first focused PlayMode run completed all three AI laps but failed the Sunday item-use
assertion: `Expected: greater than 0` / `But was: 0`. The pickup-aware eight-second item
cycling policy corrected the idle defensive-item case. The next full run recorded 6, 5
and 2 item uses on Sunday, Maple and School respectively; all AI lap recoveries were zero.

The first broad regression run passed 52/55 tests and exposed two old road-probe traffic
assumptions plus a frame-sensitive skid precondition. Exact failures:

- `Driving probe left the intended road corridor. Expected: less than 5 But was: 7.93337393f`
- `Driving probe left the intended road corridor. Expected: less than 5 But was: 5.76094627f`
- `Braking and steering above the skid speed must enter the skid presentation state. Expected: True But was: False`

The low-speed road/shortcut probes now disable opponents while measuring geometry; the
full-race AI and high-speed arcade-lap tests retain them. The skid probe now sets its
speed after sampled input arrives, immediately before its physics step.

A subsequent broad run passed 55/57, including shield contact and blocked recovery.
Two scene-switching geometry tests reported `System.NullReferenceException : Object
reference not set to an instance of an object` from `GrannyRaceSession.ApplySelection`
because they invoked it before the new scene's `Start`. The tests now yield the
initialization frame before selecting, matching the normal UI lifecycle.

The successful build's log (`Logs/unity-build-development-20261003-122228.log`) includes
this recovered worker failure:

```text
Out of memory.
Connectivity with IL Post Processor runner cannot be established yet. Retrying.IL Post Processor runner process failed to start
```

Unity retried and finished with `result=Succeeded errors=1 warnings=1`. The warning was:

```text
Access token is empty. Native symbols will not be uploaded for this build. Please make sure you are signed in to the Unity Cloud.
```

No Unity Cloud settings or credentials were changed. Human editor playtesting, balance,
frame-rate, visual and audio acceptance remain pending. No additional manual scene wiring
is required to perform that review.
