# Electronic map

Start PersistentScene. M toggles the local map; Esc opens the larger map.
At Gym Save + Map (84, -4.5), press E to save a checkpoint, restore
health and download the regional schematic. The disk changes for this
room visit. Saving does not change flare ammo.

## Room setup

- ExplorationMap.Atlas positions rooms. MapGraphic.Survey is a hand-authored
  public schematic for GymScene, Obstacle and FlukelordScene. Update it when
  public geometry, doors or stations move. Muted blue is downloaded; cyan
  is observed. Never add secret rooms, passages or markers to the schematic.
- Live exploration samples 2-unit cells within the camera, from the player.
  Static Ground colliders and children of Platforms block sight. Add MapBarrier
  on a static invisible trigger or other secret wall. Keep it active until
  interaction, then disable or destroy the collider. A trigger blocks the scan
  without drawing the wall. Cover the full opening to prevent sight around it.
- Add one MapVisibility component in a room to limit discovery distance.
  Ambient Brightness interpolates from Dark Range to Bright Range; it is
  authored separately from scene lighting. No component means no distance cap.
- Add MapPoint for a landmark. For stations also set Station, both sprites
  and a SpawnPoint with a unique ID. Keep the spawn clear of terrain.
- Death writes discoveries and one red X without changing the checkpoint.
  Exploration.v2 uses a finer grid and does not read the old v1 prototype.

## Good to Have

- Medium: early map item; consider station-only viewing unless carried.
- Low: player-placed colored markers.
- Optional art direction: anatomical layer behind the electronic display.
