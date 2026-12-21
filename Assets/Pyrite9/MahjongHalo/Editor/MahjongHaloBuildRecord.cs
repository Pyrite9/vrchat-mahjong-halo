// Pyrite9 Mahjong Halo — last build per avatar (inspector section 'Last build'): the store is the Kit's KitBuildRecord<MhBuildEntry>
//   (Library/Pyrite9MahjongHalo/last_builds.json keyed by avatar name, as before). This is Mahjong Halo's entry: the Kit's common fields
//   (avatar, time, version, built, warnings) + the facts below. The field names are the ones the file has always had.
using System.Collections.Generic;
using Pyrite9.Mahjong.Kit;

namespace Pyrite9.Mahjong
{
    [System.Serializable]
    public class MhBuildEntry : KitBuildEntry
    {
        // built = at least one ring was built (humanoid with Hips)
        public int rings;            // rings built (the values below are the first one's)
        // the avatar's scene at build (10-85): the store is keyed by avatar name, so the same avatar in another scene showed this record as its own —
        // the inspector shows a record only in the scene it was built from ("" = an older record or no scene path: shown anywhere)
        public string scene;
        public float hips;           // Hips height h (m) — every size is x this
        public float radius;         // final orbit radius (m)
        public float bodyRadius;     // body mesh width at the ring's height + margin (m); 0 = auto radius off
        public float itemSize;       // item height (m)
        public float ringHeight;     // ring centre above the avatar's feet (m)
        public int items;            // items shown with the default set
        public int sets;             // face sets baked (more than 1 = the menu picks)
        public int syncedBits;
        public int fxLayers;
        // the menu (0.1.1~ — older records have neither): menus = rings that put a menu in; menuPlace = where the first one was put
        // ("" = the root, "MA Menu Item 'X'", "menu 'X'" — KitMenuBuild.Place); menuChecked = the check after Modular Avatar ran,
        // menuPaths = where it found the Mahjong Halo menus in the built Expression Menu ("" = the root; empty = not in the menu)
        public int menus;
        public string menuPlace;
        public bool menuChecked;
        public List<string> menuPaths = new List<string>();
        // back and effects (10-35 — older records have neither): back = the back layer "#RRGGBB" or "#RRGGBB + pattern name" (10-36;
        // a 10-35 record may hold an image's name), "" = the atlas back;
        // effects = the parts built ("trail, burst, …", "" = none, "android" = left out for an Android build target); counts over all rings —
        // materialSlots = the rank's Material Slots of the Mahjong Halo renderers (the tiles' submeshes + 1 per particle system / the tails' mesh — the tile aura until D40)
        public string back;
        public string effects;
        // the effect menu (fx-menu-design — older records: null): "level (+2 bits)" ("level, colour (+5 bits)" before D44), "" = none (the first ring's)
        public string effectsMenu;
        public int particleSystems;
        public int maxParticles;
        public int materialSlots;
    }
}
