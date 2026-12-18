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
    [BepInPlugin(Guid, "Tent and Plank", Version)]
    [BepInIncompatibility("DogEggz.EconomyOverhaul")]
    [BepInDependency(CustomShipPaintCompat.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(DeftHands.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "DogEggz.TentandPlank";
        public const string Version = "1.2.0";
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
                try { CustomShipPaintCompat.Install(harmony, "planks and poles"); }
                catch (Exception e) { Logger.LogWarning("Custom Ship Paint compatibility unavailable: " + e.Message); }
                DeftHands.Start(BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(DeftHands.Guid, out var deftHands) ? deftHands : null);
                Logger.LogInfo("Tent and Plank " + Version + " loaded.");
            }
            catch (Exception e)
            {
                harmony?.UnpatchSelf();
                Logger.LogError("Tent and Plank could not initialize. No partial patch set retained. " + e);
                enabled = false;
            }
        }
        private void Update() { WoodPlanks.Tick(); KnotNails.Tick(); }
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
        private static readonly Dictionary<(Type, string), FieldInfo> cache = new Dictionary<(Type, string), FieldInfo>();
        public static FieldInfo Find(Type type, string name)
        {
            var key = (type, name);
            if (!cache.TryGetValue(key, out FieldInfo f)) cache[key] = f = AccessTools.Field(type, name) ?? throw new MissingFieldException(type.FullName + "." + name);
            return f;
        }
        public static T Get<T>(object obj, string name) => (T)Find(obj.GetType(), name).GetValue(obj);
        public static void Set(object obj, string name, object value) => Find(obj.GetType(), name).SetValue(obj, value);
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
        internal static IEnumerable<string[]> Csv(string name, bool header = true)
        {
            using (var reader = new StreamReader(typeof(Embedded).Assembly.GetManifestResourceStream("TentandPlank.Data." + name)))
            {
                if (header) reader.ReadLine();
                for (string line; (line = reader.ReadLine()) != null;) yield return line.Split(',');
            }
        }
    }

    internal static class Settings
    {
        internal static ConfigEntry<bool> WaterDamage, WaterDamageHint, CoverHint, TarpWear, CargoDamageHint, FragileCargo;
        internal static ConfigEntry<string> TarpColour, TarpColourCode;
        internal static ConfigEntry<string> PlankTexture, PlankColour, PlankColourCode;
        internal static ConfigEntry<string> PoleTexture, PoleColour, PoleColourCode;
        internal static ConfigEntry<KeyboardShortcut> BraceKey, PuntKey, SnapKey, GroupSelectKey, MakeGroupKey;
        internal static ConfigEntry<KeyboardShortcut> PoleLongerKey, PoleShorterKey, PoleThickerKey, PoleThinnerKey,
            PlankLongerKey, PlankShorterKey, PlankWiderKey, PlankNarrowerKey, PlankThickerKey, PlankThinnerKey;
        internal static ConfigEntry<bool> ShowRodWeight;
        internal static bool RodWeightShown => ShowRodWeight?.Value ?? false;
        internal static ConfigEntry<float> PlankWeight, PoleWeight;
        internal static ConfigEntry<bool> PalletNailToSnap, CargoNailToMove;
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
            if (now != was) { PlankRepairPercent.Value = now; PlanksNeeded.Value = PlankCount.FixedHalfPercent; }
            else if (fix && !wasFixed) PlanksNeeded.Value = PlankCount.FixedHalfPercent;
            else if (fee && wasFixed) PlanksNeeded.Value = PlankCount.FeeEquivalent;
        }
        internal enum WaterSpeed { Quarter, Half, ThreeQuarters, Normal }
        internal enum DryingSpeedChoice { AsWaterDamage, Normal, OneAndHalf, Double, TwoAndHalf, Triple }
        internal static ConfigEntry<WaterSpeed> WaterDamageSpeedOption;
        internal static ConfigEntry<DryingSpeedChoice> DryingSpeedOption;
        internal static double WaterDamageSpeed => Rules.WaterDamageSpeed(WaterDamageSpeedOption != null ? (int)WaterDamageSpeedOption.Value : 3);
        internal static double DryingSpeed => Rules.DryingSpeed(DryingSpeedOption != null ? (int)DryingSpeedOption.Value : 0, WaterDamageSpeed);
        internal static ConfigEntry<int> LanternCoverOption;
        internal static int LanternCover => LanternCoverOption?.Value ?? Rules.LanternCoverDefault;
        private static readonly string[] WaterSpeedNames = { "0.25x", "0.5x", "0.75x", "1x" };
        private static readonly string[] DryingSpeedNames = { "1x", "1.5x", "2x", "2.5x", "3x" };
        private static void WaterSpeedButtons(ConfigEntryBase entry)
        {
            int was = (int)WaterDamageSpeedOption.Value, now = GUILayout.Toolbar(was, WaterSpeedNames, GUILayout.ExpandWidth(true));
            if (now != was) WaterDamageSpeedOption.Value = (WaterSpeed)now;
        }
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
        internal static bool WaterEnabled => WaterDamage?.Value ?? false;
        internal static bool FragileEnabled => FragileCargo?.Value ?? false;
        internal static bool WaterHintEnabled => WaterDamageHint?.Value ?? true;
        internal static bool CoverHintEnabled => CoverHint?.Value ?? false;
        internal static bool CargoDamageHintEnabled => CargoDamageHint?.Value ?? true;
        internal static bool TarpWearing => TarpWear?.Value ?? false;
        private static bool tarpWearWas = false;
        internal static ConfigEntry<bool> WetOutlineOption;
        internal static bool WetOutlineEnabled => WetOutlineOption?.Value ?? true;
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
            KeyPanel.Clear();
            ConfigEntry<KeyboardShortcut> Key(string section, string key, KeyCode code, string shown, string tip) =>
                KeyPanel.Add(config.Bind(section, key, new KeyboardShortcut(code), new ConfigDescription(tip, null, new ConfigurationManagerAttributes { DispName = shown, Browsable = false })), shown);
            BraceKey = Key("Wood pole", "Brace key", KeyCode.H, "Brace key", "Brace a held pole; with the pick-up key it pushes boats, docks or the sea bed.");
            PoleLongerKey = Key("Wood pole", "Longer key", KeyCode.Q, "Increase length", "Lengthen a held or attached (not nailed) pole by 0.1 m. With the mouse wheel: lean it.");
            PoleShorterKey = Key("Wood pole", "Shorter key", KeyCode.E, "Decrease length", "Shorten a held or attached (not nailed) pole by 0.1 m.");
            PoleThickerKey = Key("Wood pole", "Thicker key", KeyCode.O, "Increase thickness", "Thicken a held or attached (not nailed) pole.");
            PoleThinnerKey = Key("Wood pole", "Thinner key", KeyCode.L, "Decrease thickness", "Thin a held or attached (not nailed) pole.");
            PuntKey = Key("Wood pole", "Punt mode key", KeyCode.P, "Punt mode key", "Hold a pole upright to punt: Q forward, R back.");
            SnapKey = Key("Wood pole", "Snap key", KeyCode.LeftShift, "Snap key", "Hold to snap a plank or pole you place to a placed one beside it or end to end.");
            GroupSelectKey = Key("Wood pole", "Group select key", KeyCode.Q, "Group select key", "With the hammer: select a plank or pole for a group, or take a grouped one out.");
            MakeGroupKey = Key("Wood pole", "Make group key", KeyCode.E, "Make group key", "With the hammer: make the selected pieces a group, or add them to the group you point at.");
            PlankLongerKey = Key("Wood plank", "Longer key", KeyCode.Q, "Increase length", "Lengthen a plank being placed or attached (not nailed) by 0.1 m.");
            PlankShorterKey = Key("Wood plank", "Shorter key", KeyCode.E, "Decrease length", "Shorten a plank being placed or attached (not nailed) by 0.1 m.");
            PlankWiderKey = Key("Wood plank", "Wider key", KeyCode.O, "Increase width", "Widen a plank being placed or attached (not nailed) by 0.05 m.");
            PlankNarrowerKey = Key("Wood plank", "Narrower key", KeyCode.L, "Decrease width", "Narrow a plank being placed or attached (not nailed) by 0.05 m.");
            PlankThickerKey = Key("Wood plank", "Thicker key", KeyCode.I, "Increase thickness", "Thicken a plank being placed or attached (not nailed) by 0.05 m.");
            PlankThinnerKey = Key("Wood plank", "Thinner key", KeyCode.K, "Decrease thickness", "Thin a plank being placed or attached (not nailed) by 0.05 m.");
            config.Bind("Key bindings", "Key bindings", "", new ConfigDescription(
                "Show or hide the mod's keys.",
                null, new ConfigurationManagerAttributes { CustomDrawer = KeyPanel.Draw, HideDefaultButton = true, HideSettingName = true }));
            ShowRodWeight = config.Bind("Wood pole", "Show pole and plank weight", false,
                "Show a held pole's or plank's weight.");
            PoleTexture = config.Bind("Wood pole", "Pole texture", Rules.PlankDefault, new ConfigDescription("", null, new ConfigurationManagerAttributes { CustomDrawer = PlankLooks.DrawPoleTexture }));
            PoleColour = config.Bind("Wood pole", "Pole color", Rules.PlankDefault, new ConfigDescription("", null, new ConfigurationManagerAttributes { CustomDrawer = PlankLooks.DrawPoleColour }));
            PoleColourCode = config.Bind("Wood pole", "Pole color code", "#FFFFFF", new ConfigDescription(
                "#RRGGBB for Custom Color.",
                null, new ConfigurationManagerAttributes { Browsable = false }));
            HammerTime = config.Bind("Wood plank", "Hammering time", 20, new ConfigDescription(
                "Seconds to hammer in one plank. Halved on a caulked hull.",
                new AcceptableValueRange<int>(0, 20)));
            PlanksNeeded = config.Bind("Wood plank", "Planks needed", PlankCount.FeeEquivalent, new ConfigDescription(
                "Planks per 1% of hull: as the shipyard's fee, or a fixed % per plank.",
                null, new ConfigurationManagerAttributes { CustomDrawer = PlankCountButtons }));
            PlankRepairPercent = config.Bind("Wood plank", "Hull repaired per plank", .5f, new ConfigDescription(
                "Hull % one plank repairs on Fixed.",
                new AcceptableValueRange<float>((float)Rules.PlankRepairLeast, (float)Rules.PlankRepairMost), new ConfigurationManagerAttributes { Browsable = false }));
            PlankTexture = config.Bind("Wood plank", "Plank texture", Rules.PlankDefault, new ConfigDescription("", null, new ConfigurationManagerAttributes { CustomDrawer = PlankLooks.DrawTexture }));
            PlankColour = config.Bind("Wood plank", "Plank color", Rules.PlankDefault, new ConfigDescription("", null, new ConfigurationManagerAttributes { CustomDrawer = PlankLooks.DrawColour }));
            PlankColourCode = config.Bind("Wood plank", "Plank color code", "#FFFFFF", new ConfigDescription(
                "#RRGGBB for Custom Color.",
                null, new ConfigurationManagerAttributes { Browsable = false }));
            PlankWeight = config.Bind("Wood plank", "Plank weight", Rules.PlankMass0, new ConfigDescription(
                "Weight of a shop-size plank. Other sizes scale by volume.",
                new AcceptableValueRange<float>(Rules.WoodLeast, Rules.PlankWeightMost), new ConfigurationManagerAttributes { CustomDrawer = WoodWeights.DrawPlank }));
            PoleWeight = config.Bind("Wood pole", "Pole weight", Rules.PoleLbPerMetre, new ConfigDescription(
                "Weight per meter of pole. Thicker poles weigh more.",
                new AcceptableValueRange<float>(Rules.WoodLeast, Rules.PoleWeightMost), new ConfigurationManagerAttributes { CustomDrawer = WoodWeights.DrawPole }));
            PlankWeight.SettingChanged += (s, e) => WoodWeights.Changed();
            PoleWeight.SettingChanged += (s, e) => WoodWeights.Changed();
            PalletNailToSnap = config.Bind("Wood pallet", "Pallet must be nailed to snap cargo", true,
                "Off: cargo also snaps onto a pallet that isn't nailed.");
            CargoNailToMove = config.Bind("Wood pallet", "Cargo must be nailed to move with pallet", true,
                "Off: a picked-up pallet carries all its snapped cargo.");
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
    internal sealed class ConfigurationManagerAttributes { public Action<ConfigEntryBase> CustomDrawer; public bool? HideDefaultButton; public bool? HideSettingName; public bool? Browsable; public string DispName; public int? Order; }

    internal static class KeyPanel
    {
        private static readonly List<KeyValuePair<GUIContent, ConfigEntry<KeyboardShortcut>>> rows = new List<KeyValuePair<GUIContent, ConfigEntry<KeyboardShortcut>>>();
        private static ConfigEntry<KeyboardShortcut> waiting;
        private static KeyCode[] codes;
        private static bool open;
        internal static IEnumerable<string> Rows => rows.Select(r => r.Value.Definition.Section + ": " + r.Key.text);
        internal static void Clear() { rows.Clear(); waiting = null; }
        internal static ConfigEntry<KeyboardShortcut> Add(ConfigEntry<KeyboardShortcut> entry, string shown)
        {
            rows.Add(new KeyValuePair<GUIContent, ConfigEntry<KeyboardShortcut>>(new GUIContent(shown, entry.Description.Description), entry));
            return entry;
        }
        internal static void Draw(ConfigEntryBase entry)
        {
            bool shown = open; string section = null;
            GUILayout.BeginVertical();
            if (GUILayout.Button(shown ? "[-] Key bindings" : "[+] Key bindings", GUILayout.ExpandWidth(true))) { open = !shown; waiting = null; }
            if (shown)
                foreach (var row in rows)
                {
                    if (row.Value.Definition.Section != section) GUILayout.Label(section = row.Value.Definition.Section);
                    Row(row.Key, row.Value);
                }
            GUILayout.EndVertical();
        }
        private static void Row(GUIContent name, ConfigEntry<KeyboardShortcut> key)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(name, GUILayout.Width(160));
            if (waiting == key)
            {
                GUILayout.Label("Press a key", GUILayout.ExpandWidth(true));
                GUIUtility.keyboardControl = -1;
                if (GUILayout.Button("Cancel", GUILayout.ExpandWidth(false))) waiting = null;
                else if (Event.current.type == EventType.Repaint) Read(key);
            }
            else
            {
                if (GUILayout.Button(key.Value.ToString(), GUILayout.ExpandWidth(true))) waiting = key;
                if (GUILayout.Button("Clear", GUILayout.ExpandWidth(false))) key.Value = KeyboardShortcut.Empty;
                if (GUILayout.Button("Reset", GUILayout.ExpandWidth(false))) key.Value = (KeyboardShortcut)key.DefaultValue;
            }
            GUILayout.EndHorizontal();
        }
        private static void Read(ConfigEntry<KeyboardShortcut> key)
        {
            var input = UnityInput.Current;
            if (codes == null) codes = input.SupportedKeyCodes.Where(c => c != KeyCode.None && c != KeyCode.Mouse0).ToArray();
            foreach (var code in codes)
                if (input.GetKeyUp(code)) { key.Value = new KeyboardShortcut(code, codes.Where(c => input.GetKey(c)).ToArray()); waiting = null; return; }
        }
    }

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

    public static partial class Rules
    {
        public static double Clamp(double x, double lo, double hi) => Math.Max(lo, Math.Min(hi, x));
        public static int Round(double x) => checked((int)Math.Round(x, MidpointRounding.ToEven));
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
        private static BoatEmbarkCollider Link(PurchasableBoat ship) => ship.GetComponentsInChildren<BoatEmbarkCollider>(true)
            .Where(c => c.walkCollider).OrderBy(c => c.CompareTag("EmbarkColPlayer") ? 0 : 1).FirstOrDefault();
        private static RaycastHit? Surface(Transform walk, float x, float z)
        {
            var hits = Physics.RaycastAll(walk.TransformPoint(new Vector3(x, 15, z)), -walk.up, 40, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => h.collider.transform.IsChildOf(walk)).OrderBy(h => h.distance).ToArray();
            return hits.Length > 0 ? hits[0] : (RaycastHit?)null;
        }
    }

    [Serializable] public sealed class SaveState
    {
        public int version = 1;
        public List<CargoState> cargo = new List<CargoState>();
        public List<int> removedCargo = new List<int>();
        [System.Runtime.Serialization.OptionalField] public List<TarpState> tarps = new List<TarpState>();
        [System.Runtime.Serialization.OptionalField] public List<TarpState> otherTarps = new List<TarpState>();
        public double savedHour;
    }
    internal static class StateCodec
    {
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
                if (result != null && result.otherTarps == null) result.otherTarps = new List<TarpState>();
                Validate(result); return result;
            }
        }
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
        static void Prefix() { World.Reset(); WoodCuts.Reset(); }
        static void Postfix() { World.Ready = true; }
    }
    [HarmonyPatch(typeof(SaveLoadManager), "LoadGame")] internal static class BeginLoadPatch
    {
        static void Prefix() { World.Reset(); WoodCuts.Reset(); World.Loading = true; }
        static void Postfix() { World.Loading = false; }
    }
    [HarmonyPatch(typeof(SaveLoadManager), "SaveModData")] internal static class SavePatch
    {
        static void Prefix()
        {
            WoodCuts.Save();
            WoodGroups.Save();
            try { World.Save(); }
            catch (Exception e) { Plugin.Log.LogError("Tent and Plank data not saved (the save's previous copy is kept). " + e); World.KeepLastGood(); }
        }
    }
    [HarmonyPatch(typeof(SaveLoadManager), "LoadModData")] internal static class LoadPatch { static void Postfix() { WoodCuts.Load(); WoodGroups.Load(); World.Load(); } }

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
        internal static void Prune()
        {
            foreach (var c in World.State.cargo.Where(c => World.Removed.Contains(c.id)).ToArray()) { World.State.cargo.Remove(c); World.Cargo.Remove(c.id); }
        }
        internal static bool Retires(int parent, bool comesBack) => parent != -2 && (parent != -3 || !comesBack);
        internal static bool ComesBack(SaveablePrefab save)
        {
            var manager = SaveLoadManager.instance; if (!manager) return true;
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
    internal static class RetireCargoRecordPatch
    {
        internal static void Prefix(ShipItem __instance, out int __state)
        {
            __state = 0;
            if (!World.Ready || World.Loading || GameState.currentlyLoading || World.SaveBlocked) return;
            var save = __instance.GetComponent<SaveablePrefab>(); if (!save) return;
            int parent = save.GetParentObject();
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
        internal static int LumberAsk(IslandMarket m)
        {
            if (!m) return 0;
            var own = m.knownPrices != null && m.GetPortIndex() >= 0 && m.GetPortIndex() < m.knownPrices.Length ? m.knownPrices[m.GetPortIndex()] : null;
            return own?.buyPrices != null && own.buyPrices.Length > WoodPlanks.LumberGood && own.buyPrices[WoodPlanks.LumberGood] > 0
                ? own.buyPrices[WoodPlanks.LumberGood] : m.GetGoodPrice(WoodPlanks.LumberGood);
        }
    }
    [HarmonyPatch(typeof(Shopkeeper), "SellItem")] internal static class OwnStockSalePatch
    { static void Prefix(ShipItem item) { var area = item ? Fields.Get<ShopArea>(item, "shopArea") : null; if (area) area.itemsForSale.Remove(item); } }
    [HarmonyPatch(typeof(EconomyUI), "SellGood")] internal static class BookSaleValuePatch
    {
        internal struct Sale { internal int currency, goods, cut; internal IslandMarket market; internal int good; }
        internal static int OpenGood = -1, OpenCurrency, OpenItem, OpenCut;
        internal static bool LogDue, ReceiptDue;
        [HarmonyPriority(Priority.First)]
        static void Prefix(EconomyUI __instance, out Sale __state)
        {
            __state = default;
            var market = Fields.Get<IslandMarket>(__instance, "currentIsland"); int good = __instance.currentSelectedGood;
            if (!market || market.currentPlayerGoods[good] <= 0) return;
            var area = Fields.Get<IslandMarketWarehouseArea>(market, "warehouseArea"); if (!area) return;
            Fields.Call(area, "ValidateList");
            Good crate = null;
            foreach (var g in Fields.Get<List<Good>>(area, "goodsInArea"))
                if (g && (int)Fields.Call(area, "GetGoodIndex", g) == good && (bool)Fields.Call(area, "IsGoodValid", g)) { crate = g; break; }
            float factor = crate ? CargoCondition.Factor(crate.GetComponent<ShipItem>()) : 1;
            if (factor >= 1) return;
            int price = (int)Fields.Call(__instance, "GetSellPrice", market.GetPortIndex(), good), cut = price - Mathf.RoundToInt(price * factor);
            if (cut <= 0) return;
            __state = new Sale { currency = (int)Fields.Get<Currency>(__instance, "currentPlayerCurrency"), market = market, good = good, cut = cut,
                goods = market.currentPlayerGoods[good] };
            OpenGood = good; OpenCurrency = __state.currency; OpenItem = PrefabsDirectory.GoodToItemIndex(good); OpenCut = cut; LogDue = ReceiptDue = true;
        }
        static void Postfix(Sale __state)
        {
            if (!__state.market || __state.market.currentPlayerGoods[__state.good] >= __state.goods) return;
            PlayerGold.currency[__state.currency] -= __state.cut;
        }
        static Exception Finalizer(Exception __exception) { OpenGood = -1; LogDue = ReceiptDue = false; return __exception; }
    }
    [HarmonyPatch(typeof(DayLog), "LogTransaction", new[] { typeof(int), typeof(ShipItem) })] internal static class BookSaleLogPatch
    {
        static void Prefix(ref int price, ShipItem item)
        {
            if (!BookSaleValuePatch.LogDue || price <= 0 || !item || item.gameObject != PrefabsDirectory.instance.directory[BookSaleValuePatch.OpenItem]) return;
            BookSaleValuePatch.LogDue = false; price -= BookSaleValuePatch.OpenCut;
        }
    }
    [HarmonyPatch(typeof(EconomyUIReceiptScribe), "AddTransaction")] internal static class BookSaleReceiptPatch
    {
        static void Prefix(int goodIndex, int amount, ref int price, int currency)
        {
            if (!BookSaleValuePatch.ReceiptDue || amount != -1 || goodIndex != BookSaleValuePatch.OpenGood || currency != BookSaleValuePatch.OpenCurrency) return;
            BookSaleValuePatch.ReceiptDue = false; price -= BookSaleValuePatch.OpenCut;
        }
    }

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
            static void Postfix(GoPointerButton __instance, GoPointer activatingPointer) { UnbundlePatch.Postfix(__instance, activatingPointer); PalletItemSnapPatch.Postfix(__instance, activatingPointer); PlankStepPatch.Postfix(__instance, activatingPointer); }
        }
        [HarmonyPatch(typeof(GoPointer), "DropItem")] internal static class GoPointerDropItem
        {
            static bool Prefix(GoPointer __instance, out ShipItem __state)
            {
                bool run = PoleBraceDropPatch.Prefix(__instance);
                CargoPlacementPatch.Prefix(__instance, out __state);
                return run;
            }
            static void Postfix(ShipItem __state) => CargoPlacementPatch.Postfix(__state);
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
            static void Postfix(GoPointer __instance, PickupableItem item) => PackHoldPatch.Postfix(__instance, item);
        }
        [HarmonyPatch(typeof(IslandMarketWarehouseArea), "IsGoodValid")] internal static class IslandMarketWarehouseAreaIsGoodValid
        {
            static void Postfix(Good good, ref bool __result) => OpenedCargoMarketPatch.Postfix(good, ref __result);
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
            [HarmonyPostfix, HarmonyPriority(Priority.Last), HarmonyAfter(RodHints.NudgeGuid)] static void PostfixAfterNudge(LookUI __instance) => RodHintIconGuardPatch.Postfix(__instance);
        }
        [HarmonyPatch(typeof(PrefabsDirectory), "Start")] internal static class PrefabsDirectoryStart
        {
            static void Prefix(PrefabsDirectory __instance) => PlankRegistrationPatch.Prefix(__instance);
        }
        [HarmonyPatch(typeof(SaveablePrefab), "Load")] internal static class SaveablePrefabLoad
        {
            static void Postfix(SaveablePrefab __instance, SavePrefabData data) { PlankLoadPatch.Postfix(__instance, data); CargoLoadPatch.Postfix(__instance); }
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
            static bool Prefix(ShipItemHammer __instance, bool __runOriginal)
            {
                bool run = PlankHammerPatch.Prefix(__instance, __runOriginal);
                return run && KnotNailPatch.Prefix(__instance);
            }
            static void Postfix(ShipItem __state) => TarpUnnailPatch.Postfix(__state);
        }
        [HarmonyPatch(typeof(ShipItemHammer), "OnAltHeld", new Type[0])] internal static class ShipItemHammerOnAltHeld
        {
            static bool Prefix(ShipItemHammer __instance)
            {
                bool run = PlankHammerHeldPatch.Prefix(__instance);
                return run && KnotNailHeldPatch.Prefix(__instance);
            }
        }
        [HarmonyPatch(typeof(ShipItem), "OnPickup")] internal static class ShipItemOnPickup
        {
            static void Prefix(ShipItem __instance) { PolePickupPatch.Prefix(__instance); PalletPickupPatch.Prefix(__instance); }
            static void Postfix(ShipItem __instance) { PlankPickupPatch.Postfix(__instance); PolePickupPatch.Postfix(__instance); CargoPickupPatch.Postfix(__instance); }
        }
        [HarmonyPatch(typeof(StartMenu), "LateUpdate")] internal static class StartMenuLateUpdate
        {
            static bool Prefix(bool __runOriginal) => PlankViewEscapePatch.Prefix(__runOriginal);
        }
        [HarmonyPatch(typeof(Shopkeeper), "GetPrice")] internal static class ShopkeeperGetPrice
        {
            static void Postfix(Shopkeeper __instance, ShipItem item, ref int __result) { ShopSaleValuePatch.Postfix(__instance, item, ref __result); OpenedCargoShopPatch.Postfix(item, ref __result); }
        }
    }
}