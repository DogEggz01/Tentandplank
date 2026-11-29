using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization.Json;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

[assembly: InternalsVisibleTo("TentandPlank.Tests")]
[assembly: InternalsVisibleTo("TentandPlank.QA")]

namespace TentandPlank
{
    // Tent and Plank: EconomyOverhaul's canvas pack and tarps, wood pole, wood planks, water damage and fragile cargo as their own
    // mod (TENTANDPLANK_DRAFT.md). EconomyOverhaul has the same features and items (slots 640-644): with it installed, BepInEx
    // skips this mod (the user, 2026-10-15: players use one or the other).
    [BepInPlugin(Guid, "Tent and Plank", Version)]
    [BepInIncompatibility("DogEggz.EconomyOverhaul")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "DogEggz.TentandPlank";
        public const string Version = "1.1.8";
        internal const string Namespace = "TentandPlank";
        internal static ManualLogSource Log;
        internal static Plugin Instance;
        private Harmony harmony;
        private void Awake()
        {
            Instance = this; Log = Logger;
            try
            {
                Settings.Bind(Config);
                CargoStainMaterial.Load();
                harmony = new Harmony(Guid);
                harmony.PatchAll(typeof(Plugin).Assembly);
                Logger.LogInfo("Tent and Plank " + Version + " loaded.");
            }
            catch (Exception e)
            {
                harmony?.UnpatchSelf();
                Logger.LogError("Tent and Plank could not initialize. No partial patch set retained. " + e);
                enabled = false;
            }
        }
        private void Update() => WoodPlanks.Tick();
        private System.Collections.IEnumerator Start()
        {
            yield return null; yield return null;
            foreach (var water in UnityEngine.Object.FindObjectsOfType<BoatDamageWater>()) BoatWater.Register(water);
            WetOutline.Hook();
        }
        private void OnDestroy() { harmony?.UnpatchSelf(); WetOutline.Unhook(); }
    }

    internal static class Fields
    {
        // Keyed by the type and the name, not a string joined from them: no string made per call (per-frame callers; EconomyOverhaul's
        // deep review of 2026-11-02).
        private static readonly Dictionary<(Type, string), FieldInfo> cache = new Dictionary<(Type, string), FieldInfo>();
        public static FieldInfo Find(Type type, string name)
        {
            var key = (type, name);
            if (!cache.TryGetValue(key, out FieldInfo f)) cache[key] = f = AccessTools.Field(type, name) ?? throw new MissingFieldException(type.FullName + "." + name);
            return f;
        }
        public static T Get<T>(object obj, string name) => (T)Find(obj.GetType(), name).GetValue(obj);
        public static void Set(object obj, string name, object value) => Find(obj.GetType(), name).SetValue(obj, value);
        // The method looked up once per type and name, as Find caches fields (the same AccessTools result each call; EconomyOverhaul's).
        private static readonly Dictionary<(Type, string), MethodInfo> methods = new Dictionary<(Type, string), MethodInfo>();
        public static object Call(object obj, string name, params object[] args)
        {
            var key = (obj.GetType(), name);
            if (!methods.TryGetValue(key, out MethodInfo m)) methods[key] = m = AccessTools.Method(obj.GetType(), name);
            return m.Invoke(obj, args);
        }
    }
    internal static class Embedded
    {
        // The rows of a CSV file in Data/ (embedded in the DLL), split at commas; with a header, its first line is skipped.
        internal static IEnumerable<string[]> Csv(string name, bool header = true)
        {
            using (var reader = new StreamReader(typeof(Embedded).Assembly.GetManifestResourceStream("TentandPlank.Data." + name)))
            {
                if (header) reader.ReadLine();
                for (string line; (line = reader.ReadLine()) != null;) yield return line.Split(',');
            }
        }
    }

    // ---- Settings ----
    internal static class Settings
    {
        internal static ConfigEntry<bool> WaterDamage, WaterDamageHint, CoverHint, TarpWear, CargoDamageHint, FragileCargo;
        internal static ConfigEntry<string> TarpColour, TarpColourCode;
        internal static ConfigEntry<KeyboardShortcut> BraceKey;
        // The pole's and plank's size keys, shortcuts as the brace key (BOARD_PLANK_DRAFT.md; the user, 2026-11-08: "Add hotkey configuration
        // for length/radius control of poles, and lenght/width/thickness control of plank in configurator"); read by RodKeys (Item.cs).
        internal static ConfigEntry<KeyboardShortcut> PoleLongerKey, PoleShorterKey, PoleThickerKey, PoleThinnerKey,
            PlankLongerKey, PlankShorterKey, PlankWiderKey, PlankNarrowerKey, PlankThickerKey, PlankThinnerKey;
        // The held pole's or plank's weight on the line under the view (the user, 2026-11-08; default off), read by PoleText (Item.cs).
        internal static ConfigEntry<bool> ShowRodWeight;
        internal static bool RodWeightShown => ShowRodWeight?.Value ?? false;
        // Hull repair with wood planks (the user, 2026-10-27): "Hammering time: a slider ... set time to 0-20s, 1s per step, this is
        // uncaulked time" (a caulked hull half, as before), "default still 20s"; "Plank needed: 2 buttons, 1 is current (name Fixing fee
        // equivalent), another is Fixed 0.5% per plank" (the caulking rules the same in both).
        // The fixed button became a slider (the user, 2026-11-16, both mods: "Change the 0.5% hull damage per plank setting to slider, 0.5%
        // step, range 0.5% to 10%, default 0.5%", then "only replace the fixed 0.5% per plank"): the fee button stays; the slider's percent is
        // its own hidden entry, drawn in this one. The enum keeps its name FixedHalfPercent: config files store it by name.
        internal enum PlankCount { FeeEquivalent, FixedHalfPercent }
        internal static ConfigEntry<int> HammerTime;
        internal static ConfigEntry<PlankCount> PlanksNeeded;
        internal static ConfigEntry<float> PlankRepairPercent;
        internal static float HammerSeconds => HammerTime?.Value ?? 20;
        internal static bool FixedPlanks => PlanksNeeded != null && PlanksNeeded.Value == PlankCount.FixedHalfPercent;
        internal static double FixedRepairPercent => Rules.PlankRepairPercent(PlankRepairPercent?.Value ?? .5);
        private static void PlankCountButtons(ConfigEntryBase entry)
        {
            bool wasFixed = FixedPlanks; float was = (float)FixedRepairPercent;
            GUILayout.BeginVertical();
            bool fee = GUILayout.Toggle(!wasFixed, "Fixing fee equivalent", "Button", GUILayout.ExpandWidth(true));
            GUILayout.BeginHorizontal();
            bool fix = GUILayout.Toggle(wasFixed, "Fixed " + Rules.PercentText(was) + "% per plank", "Button", GUILayout.Width(160));
            float now = (float)Rules.PlankRepairPercent(GUILayout.HorizontalSlider(was, (float)Rules.PlankRepairLeast, (float)Rules.PlankRepairMost, GUILayout.ExpandWidth(true)));
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            // moving the slider picks the fixed way too
            if (now != was) { PlankRepairPercent.Value = now; PlanksNeeded.Value = PlankCount.FixedHalfPercent; }
            else if (fix && !wasFixed) PlanksNeeded.Value = PlankCount.FixedHalfPercent;
            else if (fee && wasFixed) PlanksNeeded.Value = PlankCount.FeeEquivalent;
        }
        // Water damage and drying speeds (the user, 2026-11-16, for this mod, after EconomyOverhaul 1.2.1's of 2026-11-14: "Water damage
        // speed: 0.25x, 0.5x, 0.75x, 1x(default)", "Drying speed: As water damage speed (default), 1x, 1.5x, 2x, 2.5x, 3x"); the multipliers:
        // Rules.WaterDamageSpeeds, Rules.DryingSpeeds. EconomyOverhaul's code, copied.
        internal enum WaterSpeed { Quarter, Half, ThreeQuarters, Normal }
        internal enum DryingSpeedChoice { AsWaterDamage, Normal, OneAndHalf, Double, TwoAndHalf, Triple }
        internal static ConfigEntry<WaterSpeed> WaterDamageSpeedOption;
        internal static ConfigEntry<DryingSpeedChoice> DryingSpeedOption;
        internal static double WaterDamageSpeed => Rules.WaterDamageSpeed(WaterDamageSpeedOption != null ? (int)WaterDamageSpeedOption.Value : 3);
        internal static double DryingSpeed => Rules.DryingSpeed(DryingSpeedOption != null ? (int)DryingSpeedOption.Value : 0, WaterDamageSpeed);
        // Lantern drying: cargo near a lit lantern dries as if its cover were at most this, 20-90% in 1% steps (Rules.LanternCover).
        internal static ConfigEntry<int> LanternCoverOption;
        internal static int LanternCover => LanternCoverOption?.Value ?? Rules.LanternCoverDefault;
        private static readonly string[] WaterSpeedNames = { "0.25x", "0.5x", "0.75x", "1x" };
        private static readonly string[] DryingSpeedNames = { "1x", "1.5x", "2x", "2.5x", "3x" };
        private static void WaterSpeedButtons(ConfigEntryBase entry)
        {
            int was = (int)WaterDamageSpeedOption.Value, now = GUILayout.Toolbar(was, WaterSpeedNames, GUILayout.ExpandWidth(true));
            if (now != was) WaterDamageSpeedOption.Value = (WaterSpeed)now;
        }
        // Six choices: "As water damage speed" is too long for a sixth of a row, so it has a row of its own over the five speeds.
        private static void DryingSpeedButtons(ConfigEntryBase entry)
        {
            int was = (int)DryingSpeedOption.Value;
            GUILayout.BeginVertical();
            bool asWater = GUILayout.Toggle(was == 0, "As water damage speed", "Button", GUILayout.ExpandWidth(true));
            int row = GUILayout.Toolbar(was == 0 ? -1 : was - 1, DryingSpeedNames, GUILayout.ExpandWidth(true));
            GUILayout.EndVertical();
            if (asWater && was != 0) DryingSpeedOption.Value = DryingSpeedChoice.AsWaterDamage;
            else if (row >= 0 && row != was - 1) DryingSpeedOption.Value = (DryingSpeedChoice)(row + 1);
        }
        // Water damage and fragile cargo are off by default in this mod (the user, 2026-10-15); tarp wearing too (the user, 2026-10-24;
        // on in EconomyOverhaul).
        internal static bool WaterEnabled => WaterDamage?.Value ?? false;
        internal static bool FragileEnabled => FragileCargo?.Value ?? false;
        internal static bool WaterHintEnabled => WaterDamageHint?.Value ?? true;
        internal static bool CoverHintEnabled => CoverHint?.Value ?? false;
        internal static bool CargoDamageHintEnabled => CargoDamageHint?.Value ?? true;
        internal static bool TarpWearing => TarpWear?.Value ?? false;
        private static bool tarpWearWas = false;   // the option's value before its last change
        // The blue look outline of cargo getting wetter (the user, 2026-10-24: "Default on (but since water damage is default off, it
        // will never show if water damage is off)"; WetOutline).
        internal static ConfigEntry<bool> WetOutlineOption;
        internal static bool WetOutlineEnabled => WetOutlineOption?.Value ?? true;
        // The yellow-orange look outline of cargo drying now (WetOutline), on by default.
        internal static ConfigEntry<bool> DryingOutlineOption;
        internal static bool DryingOutlineEnabled => DryingOutlineOption?.Value ?? true;
        internal static void Bind(ConfigFile config)
        {
            WaterDamage = config.Bind("Cargo", "Enable water damage", false,
                "Cargo gets wet and loses value. Off: damage pauses, cargo at full value.");
            WaterDamageHint = config.Bind("Cargo", "Show water damage percentage", true,
                "Show cargo's water condition (100% to 0%) in its hint.");
            WaterDamageSpeedOption = config.Bind("Cargo", "Water damage speed", WaterSpeed.Normal, new ConfigDescription(
                "How fast cargo takes water damage.",
                null, new ConfigurationManagerAttributes { CustomDrawer = WaterSpeedButtons }));
            DryingSpeedOption = config.Bind("Cargo", "Drying speed", DryingSpeedChoice.AsWaterDamage, new ConfigDescription(
                "How fast wet cargo dries.",
                null, new ConfigurationManagerAttributes { CustomDrawer = DryingSpeedButtons }));
            LanternCoverOption = config.Bind("Cargo", "Lantern drying as % covered", Rules.LanternCoverDefault, new ConfigDescription(
                "Near a lit lantern, cargo dries as if this % covered. Big lantern: 20% less.",
                new AcceptableValueRange<int>(Rules.LanternCoverLeast, Rules.LanternCoverMost)));
            LanternCoverOption.SettingChanged += (s,e) => Lanterns.Changed();
            CoverHint =config.Bind("Cargo", "Show cover percentage", false,
                "Show how much of the cargo's top is covered, in its hint.");
            WetOutlineOption = config.Bind("Cargo", "Deep blue outline on wet cargo", true,
                "Outline cargo deep blue while it is getting wet.");
            DryingOutlineOption = config.Bind("Cargo", "Yellow outline for drying cargo", true,
                "Outline cargo yellow while it is drying.");
            FragileCargo = config.Bind("Cargo", "Enable fragile cargo", false,
                "Hull impacts damage fragile cargo. Off: damage pauses.");
            CargoDamageHint = config.Bind("Cargo", "Show cargo damage percentage", true,
                "Show fragile cargo's damage (0% to 100%) in its hint.");
            ConfigEntry<KeyboardShortcut> Key(string section, string key, KeyCode code, string shown, int order, string tip) =>
                config.Bind(section, key, new KeyboardShortcut(code), new ConfigDescription(tip, null, new ConfigurationManagerAttributes { DispName = shown, Order = order }));
            BraceKey = Key("Wood pole", "Brace key", KeyCode.H, "Brace key", 6, "Brace a held pole; with the pick-up key it pushes boats, docks or the sea bed.");
            PoleLongerKey = Key("Wood pole", "Longer key", KeyCode.Q, "Increase length", 5, "Lengthen a held or attached (not nailed) pole by 0.1 m. With the mouse wheel: lean it.");
            PoleShorterKey = Key("Wood pole", "Shorter key", KeyCode.E, "Decrease length", 4, "Shorten a held or attached (not nailed) pole by 0.1 m.");
            PoleThickerKey = Key("Wood pole", "Thicker key", KeyCode.O, "Increase thickness", 3, "Thicken a held or attached (not nailed) pole.");
            PoleThinnerKey = Key("Wood pole", "Thinner key", KeyCode.L, "Decrease thickness", 2, "Thin a held or attached (not nailed) pole.");
            PlankLongerKey = Key("Wood plank", "Longer key", KeyCode.Q, "Increase length", 6, "Lengthen a plank being placed or attached (not nailed) by 0.1 m.");
            PlankShorterKey = Key("Wood plank", "Shorter key", KeyCode.E, "Decrease length", 5, "Shorten a plank being placed or attached (not nailed) by 0.1 m.");
            PlankWiderKey = Key("Wood plank", "Wider key", KeyCode.O, "Increase width", 4, "Widen a plank being placed or attached (not nailed) by 0.05 m.");
            PlankNarrowerKey = Key("Wood plank", "Narrower key", KeyCode.L, "Decrease width", 3, "Narrow a plank being placed or attached (not nailed) by 0.05 m.");
            PlankThickerKey = Key("Wood plank", "Thicker key", KeyCode.I, "Increase thickness", 2, "Thicken a plank being placed or attached (not nailed) by 0.05 m.");
            PlankThinnerKey = Key("Wood plank", "Thinner key", KeyCode.K, "Decrease thickness", 1, "Thin a plank being placed or attached (not nailed) by 0.05 m.");
            // The user, 2026-11-08: "also add a configurator option, default off, when enable, show the weight of the current plank/pole on the text also".
            ShowRodWeight = config.Bind("Wood pole", "Show pole and plank weight", false,
                "Show a held pole's or plank's weight.");
            HammerTime = config.Bind("Wood plank", "Hammering time", 20, new ConfigDescription(
                "Seconds to hammer in one plank. Halved on a caulked hull.",
                new AcceptableValueRange<int>(0, 20)));
            PlanksNeeded = config.Bind("Wood plank", "Planks needed", PlankCount.FeeEquivalent, new ConfigDescription(
                "Planks per 1% of hull: as the shipyard's fee, or a fixed % per plank.",
                null, new ConfigurationManagerAttributes { CustomDrawer = PlankCountButtons }));
            PlankRepairPercent = config.Bind("Wood plank", "Hull repaired per plank", .5f, new ConfigDescription(
                "Hull % one plank repairs on Fixed.",
                new AcceptableValueRange<float>((float)Rules.PlankRepairLeast, (float)Rules.PlankRepairMost), new ConfigurationManagerAttributes { Browsable = false }));
            TarpWear = config.Bind("Canvas", "Tarp wearing", false,
                "Tied tarps lose 10 health a day and tear at 0. Off: wear pauses.");
            WaterDamage.SettingChanged += (s, e) => { foreach (var c in CargoCondition.Active) c.RefreshSettings(); };
            WaterDamageHint.SettingChanged += (s, e) => { foreach (var c in CargoCondition.Active) c.RefreshHint(); };
            CoverHint.SettingChanged += (s, e) => { foreach (var c in CargoCondition.Active) c.RefreshHint(); };
            CargoDamageHint.SettingChanged += (s, e) => { foreach (var c in CargoCondition.Active) c.RefreshHint(); };
            FragileCargo.SettingChanged += (s, e) => { foreach (var c in CargoCondition.Active) { c.RefreshHint(); c.RefreshAppearance(); } };
            TarpWear.SettingChanged += (s, e) => { tarpWearWas = TarpCloth.Rebase(tarpWearWas); };
            tarpWearWas = TarpWear.Value;
            TarpColour = config.Bind("Canvas", "Tarp colour", Rules.TarpDefault, new ConfigDescription(
                "Color new tarps are tied in. R on a tarp's knot gives it this color, then the next.",
                null, new ConfigurationManagerAttributes { DispName = "Tarp color", CustomDrawer = TarpColours.Draw }));
            TarpColourCode = config.Bind("Canvas", "Tarp colour code", "#FFFFFF", new ConfigDescription(
                "Custom Color as #RRGGBB.",
                null, new ConfigurationManagerAttributes { DispName = "Tarp color code", Browsable = false }));
            TarpColours.ReadOld();
        }
    }
    // Read by the configurator (Configuration Manager) by name: draws a setting with the mod's own controls.
    internal sealed class ConfigurationManagerAttributes { public Action<ConfigEntryBase> CustomDrawer; public bool? HideDefaultButton; public bool? Browsable; public string DispName; public int? Order; }

    // ---- Notices ----
    // The game shows a notification as one text over a parchment of fixed size and never wraps it: each line is wrapped at
    // word gaps to 92% of the parchment's width, measured in the text's own font and units.
    internal static class Notice
    {
        internal const float Fill = .92f;
        private static float width;
        internal static void Show(string text) { if (NotificationUi.instance) NotificationUi.instance.ShowNotification(Wrap(text)); }
        internal static string Wrap(string text)
        {
            var ui = NotificationUi.instance; var mesh = ui ? Fields.Get<TextMesh>(ui, "text") : null;
            if (!mesh || !mesh.font || string.IsNullOrEmpty(text)) return text;
            if (width <= 0) width = BoxWidth(ui, mesh) * Fill;
            if (width <= 0) return text;
            return string.Join("\n", text.Split('\n').Select(line => WrapLine(mesh, line)).ToArray());
        }
        private static float Measure(TextMesh mesh, string line)
        {
            mesh.font.RequestCharactersInTexture(line, mesh.fontSize, mesh.fontStyle); float w = 0;
            foreach (char c in line) if (mesh.font.GetCharacterInfo(c, out var info, mesh.fontSize, mesh.fontStyle)) w += info.advance * .1f * mesh.characterSize;
            return w;
        }
        private static string WrapLine(TextMesh mesh, string line)
        {
            var lines = new List<string>(); string current = "";
            foreach (var word in line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string next = current.Length == 0 ? word : current + " " + word;
                if (current.Length > 0 && Measure(mesh, next) > width) { lines.Add(current); current = word; } else current = next;
            }
            if (current.Length > 0) lines.Add(current);
            return string.Join("\n", lines.ToArray());
        }
        private static float BoxWidth(NotificationUi ui, TextMesh mesh)
        {
            var box = Fields.Get<GameObject>(ui, "UI"); if (!box) return 0;
            float best = 0;
            foreach (var f in box.GetComponentsInChildren<MeshFilter>(true))
                if (f.gameObject != mesh.gameObject && f.sharedMesh && f.sharedMesh.bounds.size.x * Scale(f.transform, box.transform) > best)
                    best = f.sharedMesh.bounds.size.x * Scale(f.transform, box.transform);
            float unit = Scale(mesh.transform, box.transform);
            return unit > 0 ? best / unit : 0;
        }
        private static float Scale(Transform t, Transform root) { float s = 1; for (; t && t != root; t = t.parent) s *= Mathf.Abs(t.localScale.x); return s; }
    }

    // ---- Rules shared by the item and cargo code ----
    public static partial class Rules
    {
        public static double Clamp(double x, double lo, double hi) => Math.Max(lo, Math.Min(hi, x));
        public static int Round(double x) => checked((int)Math.Round(x, MidpointRounding.ToEven));
        // The mod's data is stale when the game saved after it without the mod: the hour stored with the data differs from the
        // save's own.
        public static bool StaleSave(double savedHour, double gameHour) => savedHour > 0 && Math.Abs(savedHour - gameHour) > .01;
    }
    public enum PriceProfile { Staple, ConsumerGoods, Industrial, Precious, Luxury }
    internal sealed class GoodRow { internal int Good; internal PriceProfile? Profile; internal bool WaterProof, Liquid, Fragile, Cargo; }
    internal static class Content
    {
        private static GoodRow[] goods;
        private static GoodRow[] Goods => goods ?? (goods = Read());
        private static GoodRow[] Read()
        {
            var rows = Embedded.Csv("goods.csv", false).ToList();
            string[] head = rows[0];
            int Column(string name) { int i = Array.IndexOf(head, name); if (i < 0) throw new InvalidDataException("goods.csv has no column " + name); return i; }
            int good = Column("good"), profile = Column("profile"), waterproof = Column("waterproof"), liquid = Column("liquid"), fragile = Column("fragile"), cargo = Column("cargo");
            var list = rows.Skip(1).Select(c => new GoodRow { Good = int.Parse(c[good]), Profile = c[profile].Length > 0 ? (PriceProfile?)(PriceProfile)Enum.Parse(typeof(PriceProfile), c[profile]) : null,
                WaterProof = c[waterproof] == "1", Liquid = c[liquid] == "1", Fragile = c[fragile].Length > 0 && float.Parse(c[fragile], System.Globalization.CultureInfo.InvariantCulture) >= 1,
                Cargo = c[cargo] == "1" }).ToList();
            var table = new GoodRow[list.Max(g => g.Good) + 1];
            foreach (var g in list) table[g.Good] = g;
            return table;
        }
        internal static GoodRow Good(int good) => (uint)good < (uint)Goods.Length ? Goods[good] : null;
        internal static HashSet<int> GoodSet(Func<GoodRow, bool> test) => new HashSet<int>(Goods.Where(g => g != null && test(g)).Select(g => g.Good));
    }
    internal static class Uninstall { internal static bool Prepared => false; }
    internal static class Startup { internal static bool BlocksGameplay => false; }
    public sealed partial class CargoCondition
    {
        private static partial bool FragileMission(CargoState c, Good g) => false;
        internal static partial bool Delivered(int id) => false;
    }

    // Ships by their save index (a tied tarp remembers its ship by it), from the save manager's list: the game switches off ships
    // far from the player, and a scene search would skip them.
    internal static class Pledges
    {
        internal static IEnumerable<PurchasableBoat> All()
        {
            var objects = SaveLoadManager.instance ? SaveLoadManager.instance.GetCurrentObjects() : null;
            return objects == null ? Enumerable.Empty<PurchasableBoat>() : objects.Where(o => o && o.sceneIndex > 0).Select(o => o.GetComponent<PurchasableBoat>()).Where(b => b);
        }
        internal static PurchasableBoat Find(int index) => All().FirstOrDefault(b => Index(b) == index);
        internal static int Index(PurchasableBoat b) => b.GetComponent<SaveableObject>().sceneIndex;
    }

    // A ship's deck drop point (EconomyOverhaul's ForcedMove.DropPoint, copied as is): 1.5 m over a flat stretch of its walk
    // collider's top, tried outward from the middle along both axes, carried back to its real frame; with none found, 10 m over
    // its origin. Tarps fall to it (Tarps' floor search) when no deck is hit under a corner.
    internal static class ForcedMove
    {
        internal static Vector3 DropPoint(PurchasableBoat ship) => DeckDrop(ship) ?? ship.transform.position + Vector3.up * 10;
        private static Vector3? DeckDrop(PurchasableBoat ship)
        {
            var link = Link(ship);
            var walk = link ? link.walkCollider : null; var frame = link ? link.transform.parent : null;
            if (walk && frame)
                foreach (float d in new[] { 0f, 1.5f, 3f, 4.5f, 6f })
                    foreach (var at in d == 0 ? new[] { Vector2.zero } : new[] { new Vector2(d, 0), new Vector2(-d, 0), new Vector2(0, d), new Vector2(0, -d) })
                    {
                        var spot = Surface(walk, at.x, at.y); if (spot == null) continue;
                        var top = spot.Value; float y = walk.InverseTransformPoint(top.point).y;
                        bool flat = new[] { new Vector2(.4f, 0), new Vector2(-.4f, 0), new Vector2(0, .4f), new Vector2(0, -.4f) }
                            .All(o => { var s = Surface(walk, at.x + o.x, at.y + o.y); return s != null && s.Value.collider == top.collider && Mathf.Abs(walk.InverseTransformPoint(s.Value.point).y - y) <= .5f; });
                        if (flat) return frame.TransformPoint(walk.InverseTransformPoint(top.point)) + Vector3.up * 1.5f;
                    }
            return null;
        }
        // The ship's boarding trigger that names its walk collider, the player-sized one first (the game boards from either).
        private static BoatEmbarkCollider Link(PurchasableBoat ship) => ship.GetComponentsInChildren<BoatEmbarkCollider>(true)
            .Where(c => c.walkCollider).OrderBy(c => c.CompareTag("EmbarkColPlayer") ? 0 : 1).FirstOrDefault();
        // The top of the walk collider straight down through (x, z) of its own frame.
        private static RaycastHit? Surface(Transform walk, float x, float z)
        {
            var hits = Physics.RaycastAll(walk.TransformPoint(new Vector3(x, 15, z)), -walk.up, 40, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => h.collider.transform.IsChildOf(walk)).OrderBy(h => h.distance).ToArray();
            return hits.Length > 0 ? hits[0] : (RaycastHit?)null;
        }
    }

    // ---- Save data ----
    [Serializable] public sealed class SaveState
    {
        public int version = 1;
        public List<CargoState> cargo = new List<CargoState>();
        public List<int> removedCargo = new List<int>();
        // Optional, as EconomyOverhaul's: data without it (none written by this mod so far) reads as no tarps.
        [System.Runtime.Serialization.OptionalField] public List<TarpState> tarps = new List<TarpState>();
        // Tarps of 3 spots or 5 and more (2026-10-26, EconomyOverhaul's TARP_SPOTS_DRAFT.md): apart from `tarps`, which an older mod
        // checks for four spots each (it refuses the whole save on any other); an older mod skips this list.
        [System.Runtime.Serialization.OptionalField] public List<TarpState> otherTarps = new List<TarpState>();
        public double savedHour;
    }
    internal static class StateCodec
    {
        // Not JsonUtility: Unity 2019's leaves out lists of a mod's own classes.
        private static DataContractJsonSerializer Serializer() => new DataContractJsonSerializer(typeof(SaveState),
            new DataContractJsonSerializerSettings { MaxItemsInObjectGraph = int.MaxValue });
        internal static string Write(SaveState state)
        {
            using (var stream = new MemoryStream()) { Serializer().WriteObject(stream, state); return Encoding.UTF8.GetString(stream.ToArray()); }
        }
        internal static SaveState Read(string json)
        {
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
            {
                var result = (SaveState)Serializer().ReadObject(stream);
                if (result != null && result.tarps == null) result.tarps = new List<TarpState>();
                if (result != null && result.otherTarps == null) result.otherTarps = new List<TarpState>();   // data before 2026-10-26
                Validate(result); return result;
            }
        }
        // The slot a failed save keeps (World.KeepLastGood), dated to that save: the same data with the save's hour. A slot without an
        // hour (0) is never stale: returned as it is.
        internal static string Restamp(string slot, double hour)
        {
            var state = Read(slot);
            if (state.savedHour <= 0) return slot;
            state.savedHour = hour;
            return Write(state);
        }
        private static bool Finite(double n) => !double.IsNaN(n) && !double.IsInfinity(n);
        internal static void Validate(SaveState s)
        {
            bool valid = s != null && s.version == 1 && s.cargo != null && s.removedCargo != null && s.tarps != null && Finite(s.savedHour) && s.savedHour >= 0 &&
                s.cargo.All(c => c != null && c.id > 0 && c.good >= 1 && c.good <= 64 && c.good != 45 && Finite(c.health) && c.health >= 0 && c.health <= 100 &&
                    Finite(c.impact) && c.impact >= 0 && c.impact <= 100 && (c.stainHistory == null || c.stainHistory.Length == CargoStainHistory.Bytes)) &&
                s.cargo.Select(c => c.id).Distinct().Count() == s.cargo.Count && s.tarps.All(t => TarpRecords.ValidRecord(t) && TarpRecords.FourSpots(t)) &&
                (s.otherTarps == null || s.otherTarps.All(TarpRecords.ValidRecord));
            if (!valid) throw new InvalidDataException("Tent and Plank save records failed integrity checks");
        }
    }
    internal static class World
    {
        internal static SaveState State = new SaveState();
        // Ready: a game is running with the mod's data in place. SaveBlocked: the save's data could not be read; the save keeps it
        // as it was (the mod's key is left untouched) and the mod's cargo state is off for this session.
        internal static bool Ready, Loading, SaveBlocked;
        internal static readonly Dictionary<int, CargoState> Cargo = new Dictionary<int, CargoState>();
        internal static readonly HashSet<int> Removed = new HashSet<int>();
        internal static double CalendarHour => GameState.day * 24.0 + (Sun.sun ? Sun.sun.globalTime : 0);
        internal static void Reset()
        {
            Ready = false; Loading = false; SaveBlocked = false; State = new SaveState();
            Cargo.Clear(); Removed.Clear(); TarpRecords.Clear();
        }
        internal static void Save()
        {
            if (!Ready || SaveBlocked) return;
            foreach (var c in CargoCondition.Active) c.PrepareSave();
            CargoRecords.Prune();
            var tarps = TarpRecords.Records(); State.tarps = tarps.Where(TarpRecords.FourSpots).ToList(); State.otherTarps = tarps.Where(t => !TarpRecords.FourSpots(t)).ToList();
            State.savedHour = CalendarHour;
            StateCodec.Validate(State);
            GameState.modData[Plugin.Guid] = StateCodec.Write(State);
        }
        // A save that failed keeps the slot's previous data, dated to this save (StateCodec.Restamp): with its own older hour the next
        // load took it for data the game had saved past without the mod (Rules.StaleSave) and started fresh, losing it (as
        // EconomyOverhaul's World.KeepLastGood, its deep review of 2026-11-02; the user: "need to fix on tent and plank"). Should that
        // fail, the slot stays as it was, as before.
        internal static void KeepLastGood()
        {
            try { if (GameState.modData != null && GameState.modData.TryGetValue(Plugin.Guid, out string slot)) GameState.modData[Plugin.Guid] = StateCodec.Restamp(slot, CalendarHour); }
            catch (Exception e) { Plugin.Log?.LogError("Tent and Plank: the last save's data could not be dated to this save; its next load may start fresh. " + e); }
        }
        internal static void Load()
        {
            State = new SaveState();
            if (GameState.modData.TryGetValue(Plugin.Guid, out string json))
            {
                try { State = StateCodec.Read(json); }
                catch (Exception e)
                {
                    SaveBlocked = true; Ready = false; Loading = false;
                    Plugin.Log.LogError("Tent and Plank data could not be read; it is kept in the save unchanged and the mod's cargo state is off until it is reloaded. " + e);
                    Notice.Show("Tent and Plank: save data unreadable; see BepInEx log.");
                    return;
                }
                // The game saved since without the mod: the data is from before, so start fresh.
                if (Rules.StaleSave(State.savedHour, CalendarHour)) { Plugin.Log.LogWarning("Tent and Plank data older than the save; starting fresh."); State = new SaveState(); }
            }
            Cargo.Clear(); Removed.Clear();
            foreach (var c in State.cargo) Cargo.Add(c.id, c);
            foreach (int id in State.removedCargo) Removed.Add(id);
            Ready = true; Loading = false;
            TarpRecords.Loaded();
            foreach (var c in new List<CargoCondition>(CargoCondition.Active)) c.Restore();
        }
    }
    [HarmonyPatch(typeof(StartMenu), "StartNewGame")] internal static class NewGamePatch
    {
        static void Prefix() => World.Reset();
        static void Postfix() { World.Ready = true; }
    }
    [HarmonyPatch(typeof(SaveLoadManager), "LoadGame")] internal static class BeginLoadPatch
    {
        static void Prefix() { World.Reset(); World.Loading = true; }
        static void Postfix() { World.Loading = false; }
    }
    [HarmonyPatch(typeof(SaveLoadManager), "SaveModData")] internal static class SavePatch
    {
        static void Prefix()
        {
            try { World.Save(); }
            catch (Exception e) { Plugin.Log.LogError("Tent and Plank data not saved (the save's previous copy is kept). " + e); World.KeepLastGood(); }
        }
    }
    [HarmonyPatch(typeof(SaveLoadManager), "LoadModData")] internal static class LoadPatch { static void Postfix() => World.Load(); }

    internal static class CargoRecords
    {
        internal static CargoState Of(ShipItem item)
        {
            var save = item ? item.GetComponent<SaveablePrefab>() : null;
            return save && World.Cargo.TryGetValue(save.instanceId, out var record) ? record : null;
        }
        internal static void Destroyed(int id)
        {
            if (id <= 0 || !World.Cargo.ContainsKey(id)) return;
            if (World.Removed.Add(id)) World.State.removedCargo.Add(id);
            Prune();
        }
        // Only explicit permanent removals establish absence; cached or stored items and load teardown keep their records.
        internal static void Prune()
        {
            foreach (var c in World.State.cargo.Where(c => World.Removed.Contains(c.id)).ToArray()) { World.State.cargo.Remove(c); World.Cargo.Remove(c.id); }
        }
        // A destroyed item's record retires unless the item comes back. One the game caches far off (save parent -2) respawns from
        // its ship's cached items; so does one aboard a ship that sank (-3) that the game cached, but cargo it lost in the sinking
        // (BoatLocalItems.CacheItemsOnSinking) is destroyed at the recovery and never comes back: its record retires (PLG-5 of
        // EconomyOverhaul's deep review, the user, 2026-11-02: "can we remove it"; until then every -3 record was kept for good).
        internal static bool Retires(int parent, bool comesBack) => parent != -2 && (parent != -3 || !comesBack);
        // A copy of this item waits in a ship's cached items, or another live item has its id (the cached copy already respawned).
        // The game destroys a sunk ship's items at the recovery's black screen, before its cached items respawn.
        internal static bool ComesBack(SaveablePrefab save)
        {
            var manager = SaveLoadManager.instance; if (!manager) return true;   // not known: kept, as before
            int id = save.instanceId;
            foreach (var obj in manager.GetCurrentObjects())
            {
                var cached = obj && obj.localItems ? obj.localItems.GetCachedItems() : null;
                if (cached != null) foreach (var data in cached) if (data != null && data.instanceId == id) return true;
            }
            foreach (var other in manager.GetCurrentPrefabs()) if (other && other != save && other.instanceId == id) return true;
            return false;
        }
    }
    // The record goes only when the destroy really ran: another mod's prefix may refuse it and the item stays (New Beginnings' starter items;
    // EconomyOverhaul's deep review of 2026-11-09, question 4a). The postfix reads __runOriginal, which holds every prefix's answer whatever their
    // order; the parent is read in the prefix, before ExitBoat sets it to -1.
    internal static class RetireCargoRecordPatch
    {
        internal static void Prefix(ShipItem __instance, out int __state)
        {
            __state = 0;
            if (!World.Ready || World.Loading || GameState.currentlyLoading || World.SaveBlocked) return;
            var save = __instance.GetComponent<SaveablePrefab>(); if (!save) return;
            int parent = save.GetParentObject();
            // the search only for a sunk item that has a record
            bool comesBack = parent == -3 && World.Cargo.ContainsKey(save.instanceId) && CargoRecords.ComesBack(save);
            if (CargoRecords.Retires(parent, comesBack)) __state = save.instanceId;
        }
        internal static void Postfix(int __state, bool __runOriginal) { if (__runOriginal) CargoRecords.Destroyed(__state); }
    }

    internal static class ShopSaleValuePatch
    {
        internal static void Postfix(Shopkeeper __instance, ShipItem item, ref int __result)
        {
            if (!item) return;
            if (item.sold) { __result = Mathf.RoundToInt(__result * CargoCondition.Factor(item)); return; }
            bool pallet = WoodPallets.IsPallet(item); if (!WoodPlanks.IsBundle(item) && !pallet) return;
            var economy = Fields.Get<IslandEconomy>(__instance, "economy"); var m = economy ? economy.GetComponent<IslandMarket>() : null;
            int price = BundlePrice(m, pallet); if (price > 0) __result = price;
        }
        internal static int BundlePrice(IslandMarket m, bool pallet = false)
        {
            if (!m) return 0;
            var kicia = Port.ports != null && Rules.KiciaPort < Port.ports.Length && Port.ports[Rules.KiciaPort] ? Port.ports[Rules.KiciaPort].GetComponent<IslandMarket>() : null;
            int lumber = LumberAsk(kicia ? kicia : m);
            return lumber > 0 ? Rules.WoodShare(lumber, Rules.WoodHundredths(pallet, m.GetPortIndex())) : 0;
        }
        // The market's ask for one lumber: its own price report's buy price, or its current price when it has none.
        internal static int LumberAsk(IslandMarket m)
        {
            if (!m) return 0;
            var own = m.knownPrices != null && m.GetPortIndex() >= 0 && m.GetPortIndex() < m.knownPrices.Length ? m.knownPrices[m.GetPortIndex()] : null;
            return own?.buyPrices != null && own.buyPrices.Length > WoodPlanks.LumberGood && own.buyPrices[WoodPlanks.LumberGood] > 0
                ? own.buyPrices[WoodPlanks.LumberGood] : m.GetGoodPrice(WoodPlanks.LumberGood);
        }
    }
    // A bought item leaves its own shop area's list too: the wood vendors' stock and Kicia Bay's pallets and pole bundles sell through
    // a keeper of another shop area (SharedKeeper), and the game takes a bought item off the keeper's own list only.
    [HarmonyPatch(typeof(Shopkeeper), "SellItem")] internal static class OwnStockSalePatch
    { static void Prefix(ShipItem item) { var area = item ? Fields.Get<ShopArea>(item, "shopArea") : null; if (area) area.itemsForSale.Remove(item); } }
    // A trade-book sale: the game pays its price, then sells the first full crate of the good in the market area
    // (IslandMarketWarehouseArea.SellGood); the payment is cut to that crate's condition.
    // shortcut: the receipt and day log show the full price; replace if the trade book shows wrong totals to players.
    [HarmonyPatch(typeof(EconomyUI), "SellGood")] internal static class BookSaleValuePatch
    {
        internal struct Sale { internal int currency, price, goods; internal float factor; internal IslandMarket market; internal int good; }
        static void Prefix(EconomyUI __instance, out Sale __state)
        {
            __state = default;
            var market = Fields.Get<IslandMarket>(__instance, "currentIsland"); int good = __instance.currentSelectedGood;
            if (!market || market.currentPlayerGoods[good] <= 0) return;
            var area = Fields.Get<IslandMarketWarehouseArea>(market, "warehouseArea"); if (!area) return;
            Fields.Call(area, "ValidateList");
            Good crate = null;
            foreach (var g in Fields.Get<List<Good>>(area, "goodsInArea"))
                if ((int)Fields.Call(area, "GetGoodIndex", g) == good && (bool)Fields.Call(area, "IsGoodValid", g)) { crate = g; break; }
            float factor = crate ? CargoCondition.Factor(crate.GetComponent<ShipItem>()) : 1;
            if (factor >= 1) return;
            __state = new Sale { currency = (int)Fields.Get<Currency>(__instance, "currentPlayerCurrency"), market = market, good = good, factor = factor,
                goods = market.currentPlayerGoods[good], price = (int)Fields.Call(__instance, "GetSellPrice", market.GetPortIndex(), good) };
        }
        static void Postfix(Sale __state)
        {
            if (!__state.market || __state.market.currentPlayerGoods[__state.good] >= __state.goods) return;   // nothing sold
            PlayerGold.currency[__state.currency] -= __state.price - Mathf.RoundToInt(__state.price * __state.factor);
        }
    }

    // ---- Mission pay x the delivered crate's condition (the user, 2026-10-15) ----
    // As EconomyOverhaul's missions without modifiers: the game's gold and reputation for one delivered crate x its condition
    // (water condition when water damage is on x how intact it is when fragile cargo is on; 1 with both off).
    internal static class Delivery
    {
        [ThreadStatic] internal static Good Delivering;
        internal static float Factor(Mission m) => Delivering && Delivering.GetAssignedMission() == m ? CargoCondition.Factor(Delivering.GetComponent<ShipItem>()) : 1;
    }
    [HarmonyPatch(typeof(Good), "Deliver")] internal static class DeliveryContextPatch
    {
        static void Prefix(Good __instance, out Good __state) { __state = Delivery.Delivering; Delivery.Delivering = __instance; }
        static Exception Finalizer(Exception __exception, Good __state) { Delivery.Delivering = __state; return __exception; }
    }
    [HarmonyPatch(typeof(Mission), "GetDeliveryPrice")] internal static class MissionGoldPatch
    {
        static void Postfix(Mission __instance, ref int __result) { if (__result > 0) __result = Mathf.RoundToInt(__result * Delivery.Factor(__instance)); }
    }
    [HarmonyPatch(typeof(Mission), "GetDeliveryRep")] internal static class MissionRepPatch
    {
        [HarmonyPriority(Priority.Last)] [HarmonyAfter("com.DogEggz.postalexpansion")]
        static void Postfix(Mission __instance, ref int __result) { if (__result > 0) __result = Mathf.RoundToInt(__result * Delivery.Factor(__instance)); }
    }

    internal static class Hooks
    {
        [HarmonyPatch(typeof(CrateSealUI), "ShowUI")] internal static class CrateSealUIShowUI
        {
            static void Prefix() => UnbundleCratePatch.Prefix();
        }
        [HarmonyPatch(typeof(GoPointerButton), "OnAltActivate", new[] { typeof(GoPointer) })] internal static class GoPointerButtonOnAltActivate
        {
            static bool Prefix(GoPointerButton __instance, GoPointer activatingPointer) => TarpTiePatch.Prefix(__instance, activatingPointer);
            static void Postfix(GoPointerButton __instance, GoPointer activatingPointer) { UnbundlePatch.Postfix(__instance, activatingPointer); PalletItemSnapPatch.Postfix(__instance, activatingPointer); }
        }
        [HarmonyPatch(typeof(GoPointer), "DropItem")] internal static class GoPointerDropItem
        {
            internal struct State { internal bool brace; internal ShipItem cargo; }
            static bool Prefix(GoPointer __instance, out State __state)
            {
                __state = default;
                bool run = PoleBraceDropPatch.Prefix(__instance, out __state.brace);
                CargoPlacementPatch.Prefix(__instance, out __state.cargo);
                return run;
            }
            static void Postfix(State __state) { PoleBraceDropPatch.Postfix(__state.brace); CargoPlacementPatch.Postfix(__state.cargo); }
        }
        [HarmonyPatch(typeof(GoPointer), "LateUpdate")] internal static class GoPointerLateUpdate
        {
            static void Prefix(GoPointer __instance) { PoleBracePointerPatch.Prefix(__instance); PoleLeanPointerPatch.Prefix(__instance); RodUnblockedDropPatch.Prefix(__instance); }
            static void Postfix() => PoleBracePointerPatch.Postfix();
            [HarmonyPostfix, HarmonyAfter(DeftHands.Guid)] static void PostfixKeys(GoPointer __instance) => PoleKeysPatch.Postfix(__instance);
            [HarmonyPostfix] static void PostfixRest(GoPointer __instance) { PoleLeanPointerPatch.Postfix(); PalletPointerPatch.Postfix(__instance); TarpAimPatch.Postfix(__instance); }
            static Exception Finalizer(Exception __exception) => PoleBracePointerPatch.Finalizer(__exception);
        }
        [HarmonyPatch(typeof(GoPointer), "PickUpItem")] internal static class GoPointerPickUpItem
        {
            static void Prefix(PickupableItem item) => CoverPickupPatch.Prefix(item);
            [HarmonyAfter(DeftHands.Guid)] static void Postfix(PickupableItem item) => PoleDeftPickupPatch.Postfix(item);
            [HarmonyPostfix] static void PostfixPack(GoPointer __instance, PickupableItem item) => PackHoldPatch.Postfix(__instance, item);
        }
        [HarmonyPatch(typeof(ItemRigidbody), "FixedUpdate")] internal static class ItemRigidbodyFixedUpdate
        {
            static bool Prefix(ItemRigidbody __instance) => PoleBraceStepPatch.Prefix(__instance);
            static void Postfix(ItemRigidbody __instance) { PoleCarryStepPatch.Postfix(__instance); PalletCarryStepPatch.Postfix(__instance); }
        }
        [HarmonyPatch(typeof(LookUI), "ShowLookText")] internal static class LookUIShowLookText
        {
            static void Postfix(LookUI __instance, GoPointerButton button, TextMesh ___controlsText, TextMesh ___hintText)
            {
                PlankLookUIPatch.Postfix(__instance, button, ___controlsText, ___hintText);
                RodPointedHintPatch.Postfix(__instance, button);
                NailedCargoControlsPatch.Postfix(__instance, button, ___controlsText);
                TarpKnotHint.Postfix(__instance, button, ___controlsText);
            }
        }
        [HarmonyPatch(typeof(PrefabsDirectory), "Start")] internal static class PrefabsDirectoryStart
        {
            static void Prefix(PrefabsDirectory __instance) => PlankRegistrationPatch.Prefix(__instance);
        }
        [HarmonyPatch(typeof(SaveablePrefab), "Load")] internal static class SaveablePrefabLoad
        {
            static void Postfix(SaveablePrefab __instance) { PlankLoadPatch.Postfix(__instance); CargoLoadPatch.Postfix(__instance); }
        }
        [HarmonyPatch(typeof(ShipItem), "DestroyItem")] internal static class ShipItemDestroyItem
        {
            static void Prefix(ShipItem __instance, out int __state)
            {
                RetireCargoRecordPatch.Prefix(__instance, out __state);
                CoverRemovePatch.Prefix(__instance);
            }
            [HarmonyPrefix, HarmonyPriority(Priority.Last)]
            static void PrefixLast(ShipItem __instance, bool __runOriginal) { PoleRemovePatch.Prefix(__instance, __runOriginal); PalletRemovePatch.Prefix(__instance, __runOriginal); }
            static void Postfix(int __state, bool __runOriginal) => RetireCargoRecordPatch.Postfix(__state, __runOriginal);
        }
        [HarmonyPatch(typeof(ShipItemHammer), "OnAltActivate", new Type[0])] internal static class ShipItemHammerOnAltActivate
        {
            [HarmonyPrefix, HarmonyPriority(Priority.First), HarmonyBefore("com.dizzy.sailwind.nudge")]
            static void PrefixFirst(ShipItemHammer __instance, out ShipItem __state) => TarpUnnailPatch.Prefix(__instance, out __state);
            static bool Prefix(ShipItemHammer __instance, bool __runOriginal) => PlankHammerPatch.Prefix(__instance, __runOriginal);
            static void Postfix(ShipItem __state) => TarpUnnailPatch.Postfix(__state);
        }
        [HarmonyPatch(typeof(ShipItem), "OnPickup")] internal static class ShipItemOnPickup
        {
            static void Prefix(ShipItem __instance) { PolePickupPatch.Prefix(__instance); PalletPickupPatch.Prefix(__instance); }
            static void Postfix(ShipItem __instance) { PlankPickupPatch.Postfix(__instance); PolePickupPatch.Postfix(__instance); CargoPickupPatch.Postfix(__instance); }
        }
        [HarmonyPatch(typeof(Shopkeeper), "GetPrice")] internal static class ShopkeeperGetPrice
        {
            static void Postfix(Shopkeeper __instance, ShipItem item, ref int __result) { ShopSaleValuePatch.Postfix(__instance, item, ref __result); OpenedCargoShopPatch.Postfix(item, ref __result); }
        }
    }
}