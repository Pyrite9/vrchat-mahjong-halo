# Pyrite9 Mahjong Halo

Version 0.1.1 (2026-12-21)

A VRChat gimmick where mahjong tiles orbit your avatar (for PC avatars). Put the prefab into a humanoid avatar and the build fits it to that avatar.
It starts as a halo over your head; grab it and pull it down and it becomes a waist ring. Gather the waist ring's tiles into a mahjong hand in front of you and it ends in a win (completing a winning hand).

한국어: `README_ko.md` / 日本語: `README_jp.md` / License: `LICENSE.txt`

## Features

- **Orbit**: 14 mahjong tiles (18 in some sets) circle on a tilted ring. The tilt turns slowly too, and each tile spins and bobs a little differently.
- **Halo ↔ waist**: grab it to move between over your head and your waist (or use **Waist** in the menu).
- **Sets**: choose one of the 7 yakuman below or **My hand**. In the menu they are under `Yakuman`.
  1. Thirteen Orphans (13-wait) 2. Nine Gates (9-wait) 3. Big Four Winds · Four Quads · Four Concealed (single wait, 18 tiles) 4. Big Three Dragons 5. All Honors 6. All Green 7. All Terminals
- **Gather & win**: a gesture or **Arrange** in the menu gathers the waist ring's tiles onto an arc in front of you. The last tile (the winning tile) pops up and lands, and a ripple spreads.
- **Sounds & AudioLink**: a click as each tile lands, a small bell on the winning tile. In an AudioLink world the tiles' back layer (the coloured part on the back and the side edges) glows with the bass.
- **Effects & back layer**: pick the colour of the gold dust, bursts and tails, and the colour and pattern of the tiles' back layer.

## Requirements

| Package | Minimum | Tested |
|---|---|---|
| Unity | 2022.3 | 2022.3.22f1 |
| VRChat SDK – Avatars | 3.10.5 | 3.10.5 |
| Modular Avatar | 1.17.1 | 1.17.1 · 1.18.7 |
| NDMF (Non-Destructive Modular Framework) | 1.13.1 | 1.13.1 · 1.14.8 |
| lilToon | 2.4.1 | 2.4.1 |

The minimum is the oldest version actually tested. lilToon is used for the tiles' material.

**For PC avatars only.** Quest (Android) and cross-platform avatars are not supported. The tile material is lilToon, so on a Quest build the SDK blocks the upload or swaps the shader.

## Quick start

1. In VCC / ALCOM, open your avatar project with "Manage Project" and add **Modular Avatar** and **lilToon**. NDMF comes with Modular Avatar. Use stable versions, not previews.
2. Double-click the `.unitypackage` (or `Assets > Import Package > Custom Package…`), leave everything ticked and press **Import**. The files go to `Assets/Pyrite9/MahjongHalo/`.
3. Drag `Assets/Pyrite9/MahjongHalo/Pyrite9 Mahjong Halo.prefab` onto your avatar (the object with the VRC Avatar Descriptor) in the Hierarchy. Anywhere under the root works. **Outside the avatar it is not built.** Don't unpack the prefab (updates wouldn't reach it).
4. When the inspector's status line reads `In 'MyAvatar' · Hips …`, you're set. A problem shows in an orange box with what to do.
5. (Optional) Pick the **Menu language** and **Set at first** in **01 BASICS**, the tile size, ring height and radius in **02 SIZE**, and the start position in **03 HALO**. The Scene view shows where the ring goes and the tile size as gold outlines; pick **At start**, **Halo** or **Waist** in **Scene preview** at the top and it draws the tiles standing still there.
6. Test it (below). Then upload as usual.

The menu language is used for the in-game menu (set names included) and the inspector. At first it follows Unity's or your PC's language (Japanese or Korean, English otherwise).

### Testing

- Unity **Play**: add **Gesture Manager** (in VCC / ALCOM's official (Curated) list) or Av3 Emulator. Without one the ring appears but doesn't turn, and you can't try the menu or gestures.
- **Build & Test** (`VRChat SDK > Show Control Panel > Builder`): switch to the test avatar in VRChat and check in a mirror (the halo hides in first person). Others can't see a Build & Test avatar, so check how others see it after a Private upload.
- After Play or Build & Test, **11 LAST BUILD** shows the avatar's name, the build time, the Hips height and the radius. If there are **Warnings**, see "Troubleshooting".

## In game

Labels in the tables below: **global** = others see the same, **local** = only the wearer, **saved** = kept when you put the avatar on again.
If gestures and grabbing are hard in desktop mode, use **Waist** (move) and **Arrange** (gather) in the menu.

### Halo ↔ waist (grab to switch)

1. At first it turns over your head as a halo, tilting with your head. The halo hides in your own first-person view; mirrors, cameras and other players see it.
2. Raise your hand right above the top of your head (the middle of the halo), grab, pull it down in front of you to below eye level and let go. The tiles settle round your waist one by one (with **One by one** off, the whole ring moves at once). The waist ring follows the horizontal facing of your Hips, so it stays square to your body when you turn and doesn't tilt when you bend or lean.
3. Grab the waist ring anywhere, raise your hand right above the top of your head and let go: it goes back to the halo. It won't go up while the tiles are gathered.

When your hand is where letting go would switch it, the tiles float up a little and sway, and the waist ring rises a little the moment you grab it (local). Only the wearer can grab; the result is global. When you put the avatar on again or change worlds it starts as the halo. **03 HALO > Start at** can change that to **Waist** or **Last** (saves where you left it).

### Gather (gesture)

Gathering works **only while the ring is at your waist**.

1. Hold one fist in front of your chest.
2. Keep the fist, reach forward, and within 1.5 s of leaving the chest open your hand (anything but a fist).
3. The tiles fly one by one to an arc in front of you and line up in the set's order; the winning tile at the end of the arc pops up, spins once and lands. After the **Hold time** (10 s by default, counted from the start of the gather) they go back to the orbit. Even with a short hold time they stay gathered until the winning tile has landed.

- **Arrange** in the menu: the hold time counts from when you let go of the button.
- **Hold** in the menu: while on, the tiles stay gathered past the hold time. Any of these sends them back:
  - a fist to the chest again (with the gesture on — then take both hands off the chest before the next gather)
  - pressing **Arrange** again
  - turning Hold off
  - turning **Waist** off in the menu (moves to the halo)
- The tiles don't gather while you are holding the waist ring. Gesture detection is local; the gathered tiles are global.

## Expression Menu

| Menu | What it does |
|---|---|
| `Mahjong Halo ▸ On` | Turns the ring on and off. Global · saved · on by default |
| `Mahjong Halo ▸ Waist` | On: the waist ring; off: the halo over your head. The same switch as grabbing. Global · the default and saving follow **Start at** (saved with **Last**) |
| `Mahjong Halo ▸ Arrange` | A button. Press it at the waist and the tiles gather in front of you; press it while they are gathered (even on Hold) and they go back. The press is local, the gathered tiles global |
| `Mahjong Halo ▸ Hold` | While on, gathered tiles stay past the hold time. Only the wearer has the toggle (local · not saved · off by default); others see the tiles stay gathered |
| `Mahjong Halo ▸ Yakuman ▸ …` | Picks one of the 7 sets — 8 with **My hand** on. Global · saved |
| `Mahjong Halo ▸ Effects ▸ Off / No dust / Normal / Lavish` | **Normal** = the **05 EFFECTS** settings as they are, **Lavish** = particle amount 2 (if below 2) + waist tails (if on), **No dust** = only the gold dust stops, **Off** = every effect hidden. The halo's tails show on every level but Off. Global · saved · Normal by default |
| `Mahjong Halo ▸ Sound` | Turns the sounds on and off. Global · saved · on by default |

The menu names `Mahjong Halo` and `Yakuman` can be changed in **10 MENU**. Menu items can be left out in the inspector; with every sub-item left out the menu becomes a single toggle.

| Turn off in the inspector | What goes away |
|---|---|
| **03 HALO > Halo** | `Waist` (the ring always at the waist; the halo's PhysBones, contacts and layers go too) |
| **04 GATHER > Hold toggle** · **Arrange button** | `Hold` · `Arrange` |
| **10 MENU > Set picker** | `Yakuman` (only the set at first is built, 3 bits fewer) |
| **05 EFFECTS > In the menu > Level** | `Effects` (the waist tails go too, 2 bits fewer) |
| **05 EFFECTS > Sounds > In the menu** | `Sound` (the sounds always on, 1 bit fewer) |
| **04 GATHER > Gesture** | The menu stays; the chest contacts go and only **Arrange** gathers (turn it off if another gimmick uses the fist gesture) |
| **10 MENU > Menu** | The whole menu. Only the set at first, sounds always on, effects always Normal (no waist tails), halo ↔ waist by grabbing only, gathering by the gesture only (with the gesture off too, gathering goes) |

With **04 GATHER > Gather** off, the gather's contacts, parameters and layers are left out of the build; with every effect in **05 EFFECTS** off, the particles and tails and their material slots, bones and constraints are.

The effects' colour is not in the menu: pick one in **05 EFFECTS > Colour** (global).

## Settings (Mahjong Halo component)

Hover over a row for its description; double-click a gauge to reset it. Less used rows are in the folded **DETAILS**, and the number of rows that differ from the default shows next to **DETAILS**. Units: ×h = times the Hips height, × = a multiplier, s = seconds, ° = degrees.

- **01 BASICS**: menu language · set at first
- **02 SIZE**: tile size · ring height (1 = the Hips) · radius · clear the body (margin) · radius scale. The radius is the minimum distance (before the scale); clear the body (on by default) measures the body mesh and widens it only when needed (margin = between the body and the tiles' edge); the radius scale is multiplied last. The cm / m on this avatar show below.
- **03 HALO**: halo · start at · anchor bone (fit) · halo radius (×h, 0.15 by default — about crown size; on a chibi avatar a note suggests about 0.22) · above the head (up / down with an anchor bone) · details (halo tiles · forward / back · left / right · rotate X · Y · Z · switch time · one by one · pull-down angle · lift distance · grab cue)
- **04 GATHER**: gather · gesture · hold toggle · arrange button · win · details (hold time · arc height · arc distance · lean back · flight · next after · gap · chest zone · group gap · last tile gap)
- **05 EFFECTS**: gold dust · bursts · comet tails (with the halo) · waist tails (on **Lavish** only) · colour (7 swatches) · level in the menu · details (tail length and opacity · waist tail length and opacity · particle amount). At the bottom, **Sounds**: volume (0.8 by default) · heard within (8 m by default; full volume within 2 m, or within half the distance when it is under 4 m) · in the menu.
- **06 TILES & SETS**: cycle (on by default — like Thirteen Orphans 13-wait, the winning tile steps through the tiles it waits on) · each (time per tile) · **My hand** (14 tiles from the 34 kinds, the 14th is the winning tile, up to 4 of a kind — built only with all 14) · mesh, atlas and sets (read only, folded)
- **07 BACK LAYER**: colour (#C4A252 by default, pyrite gold) · AudioLink (on by default, glow strength, only when the tile material is lilToon) · details (pattern — an image over the flat back, width:height about 0.69:1, e.g. 512 × 738 · samples — none · engraved · classic; classic also sets the colour to #141620)
- **08 ORBIT**: orbit · tilt · details (direction · low side · tilt turn · period)
- **09 TILE MOTION**: spin (upright · face out · tumble · flip) · bob · details
- **10 MENU**: menu · menu name · set picker · install to · avatar menu · details (the set menu's name per language). The synced bits this ring uses show below.
- **11 LAST BUILD**: the build result and warnings (up to 6; press **OK** on a warning to fold it). When the version changes, a line asks you to rebuild. The **Build log** button opens `Logs/Pyrite9_MahjongHalo_build.txt`, the **README** button the README in the menu language.
- **12 CHANGELOG**

### Advanced: anchor bone

To put the halo on another bone instead of the head (a crown or hat bone, an ornament, an arm or leg), drop that bone into **03 HALO > Anchor bone** and press **Fit**. It measures the mesh on that bone to set the centre, axis and radius, and the halo then moves with that bone (PhysBones and animations included). Set the height with **Up / down** (− is below the bone). On an arm or leg bone it wraps the limb like a bracelet or anklet (at the wrist or ankle for a hand or foot), leaving loose sleeves, skirts and clothes that are switched off out of the measure. On a bone under Head it hides in first person; otherwise it shows. Grabbing to switch happens at that bone too, not over your head: grab the halo there and pull it away, and bring the waist ring back to the halo's spot on that bone before letting go. On a bone that is hard to reach, like an ankle, switch with **Waist** in the menu.

### Advanced: where the menu goes

By default `Mahjong Halo` goes into the root of the Expression Menu. To put it elsewhere, use **10 MENU**.

1. **Avatar menu** shows this avatar's Expression Menu as a tree (with what Modular Avatar adds). Click a menu to put it there. The gold row with a check is the current pick.
   - Both menu assets (submenus) and MA Menu Item submenus (marked `MA`, Submenu Source: Children) can be picked.
   - `n/8` is how many items the menu has before the build. Put it into a full menu (`8/8 → More`) and Modular Avatar moves the overflow into a `More` submenu.
2. **Install to** shows the pick. You can drag one in too; clear it or click the **Root** row at the top of the tree to go back to the root.
3. After Play (or Build & Test), **11 LAST BUILD > Menu** shows where it really went.

If the pick can't be used (deleted, under EditorOnly, not a submenu), a warning shows under the row and the build uses the root. If the picked menu isn't reached from this avatar's Expression Menu, the menu is not added (`… is not in the built Expression Menu`).

## Performance

| Item | Value |
|---|---|
| Skinned Mesh | 2 — the tiles (about 2,600 triangles, 2 materials, 7 blend shapes · 8 with **My hand** on) + the tails (792 triangles — 432 for the halo band + 360 for the waist band, 1 material, 432 with the waist tails off). 1 with the tails off |
| Particle systems | 3 (gold dust, bursts, win ripple — the win ripple only with both bursts and win on; no Trails or Collision). At most 202 particles (within Good's 300; 110 with **Level** off) |
| Material slots | 6 (2 tiles + 3 particles + 1 tails) |
| Bones | 49 on the skinned meshes (31 tiles + 18 tails; 31 with the tails off). Transforms the build adds: 165, 125 with **One by one** off |
| Constraints | 25 VRC Constraints (23 with **One by one** off). With the **Face out** or **Tumble** spin each tail bone gets an Aim Constraint, 18 more |
| PhysBones | 2 (grabbing the halo and the waist ring, 15 affected transforms, no colliders) |
| Contacts | 4 receivers (local — 2 gather, 2 waist → halo; 2 with the gesture off) |
| FX layers | 11 (9 with **Level** off) |
| Audio sources | 1 (within Good's 4; 0 with the sounds off) |
| Synced parameters | 9 bits (on / off 1 + set 3 + gather 1 + halo / waist 1 + effects menu 2 + sound 1), 7 with **Level** off |
| Menu icons | 20 (128 × 128, compressed, mipmaps, about 0.4 MB). Not counted in the texture memory rank |
| VRC Head Chop | 1 (hides the halo in first person; 0 with the halo off or an anchor bone outside Head) |

- The Skinned Mesh rank counts the whole avatar. Even an avatar with only a body mesh reaches 3, past Good's 2 (Medium allows 8).
- Any particle system keeps the PC rank at Good or below, and each effect adds a material slot. To raise the rank, leave out the effects you don't need in **05 EFFECTS** (**Effects ▸ Off** in the menu only hides them; the rank stays).
- An avatar can have several rings; each adds its own menu, synced bits (up to 9) and 2 over-head contact receivers (the 2 chest contacts are shared by all rings).

## At build

At build every length is fitted to the Hips height. With **Clear the body** on, it measures the body mesh at the ring's height and widens the radius when needed. Arms and the clothes on them (a sleeve on an outfit's own armature too) are left out of the measure. Something narrow sticking out at that height — the avatar's tail or a bag — is left out too, so the ring passes through it.

## Troubleshooting

Warnings show in English as yellow lines starting with `[Pyrite9 Mahjong Halo]` in the Console and in **11 LAST BUILD**, and stay in the build log. Only errors that kept a ring from being built show in the NDMF build window, in NDMF's language.

| Message or symptom | What to do |
|---|---|
| The ring doesn't show at all | Check that the prefab is inside the avatar, the object is on, and **On** in the menu wasn't left off (it is saved). If a warning says `not built`, see that line. |
| Gesture or **Arrange** doesn't gather on the halo | Gathering works only at the waist. Pull the halo down or turn **Waist** on in the menu. |
| I can't see the halo myself | The halo hides in first person. Check in a mirror. |
| `No humanoid Hips bone — Mahjong Halo not built` | Set the avatar's Rig to Humanoid. |
| `The Hips bone is … m above the avatar root … — Mahjong Halo not built` | The Hips sit at (or below) the avatar's feet, so every size becomes 0. Check the Hips and root positions. |
| `The tile material … can't find its shader — import lilToon` | Without lilToon the tiles turn pink. Import lilToon. |
| `Android (Quest) build target — Mahjong Halo is PC only …` | Switch the build target back to Windows. Quest and cross-platform are not supported. |
| `… failed to build — left out (… objects it made removed)` | Only that ring was left out of the build (the upload isn't blocked). Send the build log through "Contact". |
| `no body mesh at the ring's height — the ratio radius is used` | No body mesh at the ring's height, so the **Radius** value is used as is. If tiles sink into the body, raise **Radius**. |
| `no Chest or Spine bone — the gather gesture can't be detected` | Without a chest bone the gesture can't gather. Use **Arrange** in the menu. |
| `no Head bone — the halo is left out, the ring stays at the waist` | Without a Head bone there is no halo; the ring always turns at the waist. |
| `no head mesh found — the halo sits 0.25 × Hips height above the Head bone` | No head mesh was found, so the halo sits 0.25 × Hips height above the Head bone. If it's off, set **Above the head**. |
| `the halo anchor … — the halo sits over the head instead` | The **Anchor bone** can't be used (outside the avatar, the root, the ring itself, deleted, EditorOnly), so the halo went over the head. Pick a bone inside this avatar again. |
| `no Neck, Chest or Spine bone for the over-head contact — …` | No bone to put the over-head check on, so waist → halo works only by turning **Waist** off in the menu. |
| `my hand is on but left out — it needs 14 tiles …` | Fill all 14 tiles of **My hand**. |
| `the tile sound clicks 14 times 0.06 s apart — … will not line up` | The clicks and the tiles drift apart. It shows when you changed **Next after** or **Switch time** (with **One by one**), or picked an 18-tile set as the set at first. Go back to the defaults (next after 0.06 s, switch time 1.2 s) and a 14-tile set, or keep it as is. There are 14 clicks, so on a gather an 18-tile set's last 4 tiles land without a sound (picking it from the menu too). Halo ↔ waist spaces the tiles by the set at first, so with an 18-tile set at first the clicks and tiles drift apart for every set. |
| `AudioLink is on but the tile material is not lilToon — no glow` | Without a lilToon tile material AudioLink doesn't make it glow. |
| `Install to (…) … — the root used` (or `— the menu '…' used`) | The menu in **Install to** can't be used, so it went into the root (or the menu asset in Install to). Pick again in **Avatar menu**. |
| `both Install to menus are set (…) — the MA Menu Item is used` | **Install to** holds both a menu asset and an MA Menu Item, so the MA Menu Item was used. Pick again in **Avatar menu** and only one stays. |
| `the '…' submenu is not in the built Expression Menu` (`toggle` for a single toggle) · `… of … Mahjong Halo menus are not in the built Expression Menu` | The picked menu isn't in this avatar's Expression Menu, so the menu wasn't added (the second is for several rings). Pick again in **Avatar menu**. |
| `… is in the built Expression Menu … times` · `the Mahjong Halo on / off toggle is in the built Expression Menu … times for … rings` | The on toggle is in more than one place in the Expression Menu. If a menu you made has a `MahjongHalo_On` toggle (that toggle doesn't move the ring), or the picked submenu is also linked from another menu, keep only one. |
| `shader 'VRChat/Mobile/Particles/Additive' not found — effects left out` | The VRChat SDK's particle shader wasn't found, so the effects were left out. Add VRChat SDK – Avatars to the project. |
| `the tile mesh has no back-layer band on its sides — …` | The tile mesh has no back-layer band on its sides (an old or custom mesh), so only the flat back takes the back-layer colour. If it's an old mesh, reimport the package. |
| `no tile data preset` · `no spark texture` · `no tile mesh` · `no sound clips were found` · `no back faces found in atlas cell …` | Package files are missing. Reimport the package (everything ticked). |
| `The avatar syncs … bits — over 256. …` | The synced parameters are over 256 bits and the avatar can't be uploaded. Cut bits with the table of menus to leave out under "Expression Menu". |
| Grabbing and letting go of the halo doesn't switch it | Pull it down below eye level before letting go. A lower **03 HALO > DETAILS > Pull-down angle** makes it easier. |
| Letting go of the waist ring over my head doesn't bring back the halo | Bring your hand right above the top of your head before letting go. If the tiles are gathered, wait until they are back in orbit. A larger **03 HALO > DETAILS > Lift distance** makes it easier. With an **Anchor bone**, let go at the halo's spot on that bone instead of over your head. |
| A menu I made or OSC doesn't move the ring | Building adds `$` and some letters and digits after the parameter names (for example `MahjongHalo_On$…`) so that several rings never share a name. Plain `MahjongHalo_On` doesn't move the ring, so use the menu that comes with it. To send OSC, look up the real names in the avatar's OSC config file that VRChat writes (`LocalLow/VRChat/VRChat/OSC/…/Avatars/avtr_….json`). |
| Gathering is hard even at the waist | Bring the fist closer to the chest before reaching out. A larger **04 GATHER > DETAILS > Chest zone** makes it easier. If it still fails, use **Arrange** in the menu. |
| Tiles sink into the body or outfit | Turn on **02 SIZE > Clear the body** and raise **Margin**, or raise **Radius scale**. |
| Tiles pass through the avatar's tail or bag | If the build log has `ignored a narrow protrusion …`, that protrusion was left out of the measure. To go round it, raise **Radius scale**. |
| The ring is too low or too high | Set **Ring height** (1 = the Hips). The gold ring in the Scene view shows where it goes. |
| The Performance rank dropped | See the notes under "Performance". |
| Others don't see the sparkles | With Lights & Particles off in the viewer's Safety settings, particles don't show (by default it can be off for anyone who isn't a friend or Trusted User). They show once the viewer turns it on or uses Show Avatar. The tails are a mesh and show either way. |

## Update / remove

- **Update:** when the inspector shows a new version, get it from Booth and import it over the old one (everything ticked, Import). Your settings stay on the `Pyrite9 Mahjong Halo` object in your scene. Files in `Assets/Pyrite9/MahjongHalo/` are overwritten by updates, so don't edit them. Don't move or delete the READMEs either (the inspector's changelog is read from the README in the menu language).
- Files a new version no longer has stay after importing over it, but aren't used.
- **Remove from an avatar:** delete the avatar's `Pyrite9 Mahjong Halo` object. Just switching the object off also leaves it out of the build.
- **Remove from the project:** remove it from your avatars first, then delete the `Assets/Pyrite9/MahjongHalo/` folder.

## Changelog

- **0.1.1** (2026-12-21): First release.

## Notes

- Humanoid avatars only.
- The FX layers follow the avatar's Write Defaults (Modular Avatar "Match Avatar Write Defaults"). No Action, Base or Gesture layers are used.
- When the inspector is open it asks GitHub (`api.github.com`) for this package's latest version once a day. Nothing personal is sent; click the version text to check again right away.
- Mahjong tile faces: FluffyStuff "riichi-mahjong-tiles" (CC0 1.0, public domain) — https://github.com/FluffyStuff/riichi-mahjong-tiles
- The sample tile back patterns and the effect texture (sparkle) are Pyrite9's own
- Sounds: gather (a click per tile) and win are cut and trimmed from a domino recording on Freesound (CC0 1.0, public domain) — Macif "Domino pieces 1" (https://freesound.org/s/329099/). The bell on the win is Pyrite9's own (synthesized)
- The menu icons are Pyrite9's own — the tiles drawn on them are the FluffyStuff art above, and 役 is set in Noto Serif JP (SIL Open Font License 1.1)

## Contact

- Bugs and questions: Booth message (https://pyrite9.booth.pm/) or X **@Pyrite9_VRC**.
- Please include: the version (shown in the inspector), the warnings in **11 LAST BUILD** or the Console lines starting with `[Pyrite9 Mahjong Halo]`, the build log (`Logs/Pyrite9_MahjongHalo_build.txt`), and your Unity, VRChat SDK, Modular Avatar and NDMF versions.

## License (summary — full text in `LICENSE.txt`)

- Free. You may use and modify it on your own VRChat avatars and upload avatars that use it, public or private.
- You may use those avatars in videos, streams and screenshots (monetized too).
- Setting it up on someone else's avatar (commissions etc.) is allowed only if that person got this package themselves. Don't hand over the files of your own copy.
- Redistributing, sharing or selling the files, modified or not, is not allowed (including inside avatar data or assets you distribute or sell). This applies to the atlas and sound files in this package too. The originals — the tile art (FluffyStuff) and the sound recording (Freesound) — are CC0 and not bound by this.
- Credit is not required but appreciated ("Pyrite9 Mahjong Halo © Pyrite9").
- Provided as is, without warranty. Each version comes under the terms included with it.
- Also on GitHub: https://github.com/Pyrite9/vrchat-mahjong-halo — viewing it on GitHub, downloading it for your own use and forking under GitHub's Terms of Service are fine. Posting it anywhere else falls under the ban on redistribution above.

© Pyrite9
