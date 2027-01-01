// Copyright (C) 2026 FadedAtlas
// SPDX-License-Identifier: LGPL-2.1-or-later

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace BHLGamepad
{
    [BepInPlugin("bhl.gamepad", "Battleheart Legacy Gamepad", "1.1.1")]
    public class Plugin : BaseUnityPlugin
    {
        public static ManualLogSource Log;
        public static ConfigEntry<float> DeadZone, CursorSpeed;
        public static ConfigEntry<bool> ShowPrompts, ShowLegend, IgnoreMouseClicksFromTriggers, IgnoreKeysFromButtons;

        void Awake()
        {
            Log = Logger;
            DeadZone = Config.Bind("Sticks", "DeadZone", 0.24f, new ConfigDescription("Stick dead zone", new AcceptableValueRange<float>(0.05f, 0.9f)));
            CursorSpeed = Config.Bind("Sticks", "CursorSpeed", 0.9f, new ConfigDescription("Menu cursor speed, in screen heights per second", new AcceptableValueRange<float>(0.2f, 3f)));
            ShowPrompts = Config.Bind("Display", "ShowPrompts", true, "Draw button prompts while a controller is in use");
            ShowLegend = Config.Bind("Display", "ShowLegend", true, "List the buttons you can use right now in the bottom left corner, while a controller is in use");
            IgnoreMouseClicksFromTriggers = Config.Bind("Triggers", "IgnoreMouseClicksFromTriggers", true,
                "With a keyboard/mouse controller layout in Steam, pressing RT also sends a left click and LT a right click.\n"
                + "So when you press RT to target an enemy, your character also walks off to where you last aimed\n"
                + "with the right stick, and holding LT for skills 5-8 clears your target.\n"
                + "true = ignore those extra clicks, so this does not happen. LT and RT still work as gamepad buttons.\n"
                + "false = let the clicks through.");
            IgnoreKeysFromButtons = Config.Bind("Buttons", "IgnoreKeysFromButtons", true,
                "With a keyboard/mouse controller layout in Steam, gamepad buttons also send keyboard keys, for example\n"
                + "the D-pad sends 1-4. So when you press the D-pad while talking to someone, a reply is accepted right away\n"
                + "instead of only being highlighted, because the same keys pick replies (and use skills in combat).\n"
                + "true = ignore keys that arrive together with a gamepad button, so this does not happen. A real keyboard still works.\n"
                + "false = let the keys through.");

            var h = new Harmony("bhl.gamepad");
            Patches.Apply(h);
#if LAB
            Lab.Apply(h);
#endif
            // The game destroys nothing marked this way, so the driver survives scene loads.
            var go = new GameObject("BHLGamepad") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<Driver>();
        }
    }

    public class Driver : MonoBehaviour
    {
        void Update() { Pad.Poll(); }
        void OnGUI() { if (Event.current.type == EventType.Repaint) Overlay.Draw(); }
    }

    /// <summary>Redirects the game's UnityEngine.Input calls to Pad, which merges real and pad input.</summary>
    static class Patches
    {
        static readonly Dictionary<MethodInfo, MethodInfo> Map = new Dictionary<MethodInfo, MethodInfo>();
        static int replaced;

        static void Redirect(string name, params Type[] args)
        {
            var from = typeof(Input).GetMethod(name, args);
            var to = typeof(Pad).GetMethod(name, args);
            if (from == null || to == null) throw new MissingMethodException(name);
            Map[from] = to;
        }

        public static void Apply(Harmony h)
        {
            Redirect("GetMouseButton", typeof(int));
            Redirect("get_mousePosition");
            Redirect("GetKey", typeof(string));
            Redirect("GetKeyUp", typeof(string));
            Redirect("GetKeyDown", typeof(string));
            Redirect("GetKeyDown", typeof(KeyCode));

            const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var targets = new List<MethodBase>();
            // liveCheatMode watches for a long right click, which LT can send through Steam Input.
            foreach (var n in new[] { "liveCheatMode", "PCKeys", "SimpleInput", "PauseInput", "PlayerInput", "LevelUpScreen" })
                targets.Add(typeof(MotherBrain_Ground).GetMethod(n, F));
            targets.Add(typeof(MotherBrain_FileIO).GetMethod("checkInput", F));
            targets.Add(typeof(Title).GetMethod("Update", F));
            targets.Add(typeof(MotherBrain_Merchants).GetMethod("trainerUI", F));
            // The map, options and equipment screens read input inside coroutines.
            foreach (var outer in typeof(MotherBrain_Map).GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
                if (outer.Name.Contains("Input"))
                    foreach (var inner in outer.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
                        targets.Add(inner.GetMethod("MoveNext", F));

            var tr = new HarmonyMethod(typeof(Patches), "Transpile");
            foreach (var t in targets)
            {
                replaced = 0;
                try
                {
                    if (t == null) throw new Exception("method not found");
                    h.Patch(t, transpiler: tr);
                    Plugin.Log.LogInfo("Patched " + t.DeclaringType.FullName + "." + t.Name + ": " + replaced + " input calls");
                }
                catch (Exception e) { Plugin.Log.LogError("Could not patch " + t + ": " + e); }
            }
            h.Patch(typeof(MotherBrain_Ground).GetMethod("PlayerInput", F), prefix: new HarmonyMethod(typeof(Field), "BeforePlayerInput"));
        }

        static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> code)
        {
            foreach (var c in code)
            {
                var m = c.operand as MethodInfo;
                MethodInfo to;
                if (m != null && Map.TryGetValue(m, out to))
                {
                    c.opcode = OpCodes.Call;
                    c.operand = to;
                    replaced++;
                }
                yield return c;
            }
        }
    }

    /// <summary>Cached access to the game's private fields.</summary>
    static class Priv
    {
        static readonly Dictionary<string, FieldInfo> cache = new Dictionary<string, FieldInfo>();
        static FieldInfo F(object o, string n)
        {
            string k = o.GetType().Name + "." + n;
            FieldInfo f;
            if (!cache.TryGetValue(k, out f)) cache[k] = f = AccessTools.Field(o.GetType(), n);
            return f;
        }
        public static T Get<T>(object o, string n) { return (T)F(o, n).GetValue(o); }
        public static void Set(object o, string n, object v) { F(o, n).SetValue(o, v); }
    }
}
