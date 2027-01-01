// Copyright (C) 2026 FadedAtlas
// SPDX-License-Identifier: LGPL-2.1-or-later

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BHLGamepad
{
    public enum Ctx { None, Field, Talk, Map, LevelUp, Training, Pause, Equip, Options, Files }

    /// <summary>Per-frame pad state, screen detection, and the merged input the game sees.</summary>
    public static class Pad
    {
        static PadState cur, prev;
        static int frame = -1;
        static bool connected;

        public static bool Using;                 // pad was the last device touched
        public static Ctx Context;
        public static Vector2 Left, Right;
        public static Vector2 Cursor;
        public static bool CursorOn;              // always on in menus, optional in the field and on the map
        static float cursorIdle;
        static Vector3 lastMouse;

        static bool click, armed;
        static int pulse;                         // frames left of a synthetic click
        static readonly HashSet<string> down = new HashSet<string>();
        static bool escape;

        static MotherBrain_Ground ground;
        static MotherBrain_Map map;
        static MotherBrain_FileIO files;
        static float nextFind;
        static bool cornerWas;
        static Vector2 flickPrev;
        static float homeUntil;                   // keep trying to place the cursor while a menu slides in
        static int filesPage = -1;

        public static MotherBrain_Ground Ground { get { return ground; } }
        public static MotherBrain_Map Map { get { return map; } }
        public static MotherBrain_FileIO Files { get { return files; } }

        public static bool Held(Btn b) { return (cur.Buttons & (ushort)b) != 0; }
        public static bool Pressed(Btn b) { return Held(b) && (prev.Buttons & (ushort)b) == 0; }
        public static bool LT { get { return cur.LT > 60; } }
        const float TapTime = 0.3f;
        static bool ltWas;
        static float ltTap = -1f;                 // when LT went down, or -1 once it cannot be a tap any more
        static bool RTPressed { get { return cur.RT > 60 && prev.RT <= 60; } }

        // ---- What the game calls instead of UnityEngine.Input ----
        public static bool GetMouseButton(int b)
        {
            Poll();
            return RealMouse.Get(b) || (b == 0 && click);
        }
        public static Vector3 get_mousePosition()
        {
            Poll();
            return Using ? (Vector3)Cursor : Input.mousePosition;
        }
        public static bool GetKey(string k) { Poll(); return RealKeys.Get(k).Held; }
        // The game casts on key release; reporting the release on press makes the pad respond at once.
        public static bool GetKeyUp(string k) { Poll(); return RealKeys.Get(k).Released || down.Contains(k); }
        public static bool GetKeyDown(string k) { Poll(); return RealKeys.Get(k).Pressed || down.Contains(k); }
        public static bool GetKeyDown(KeyCode k)
        {
            Poll();
            if (NamePad.On) return false;   // Enter would confirm the name while it is being written
            if (k == KeyCode.Escape) return RealKeys.Get("escape").Pressed || escape;
            return Input.GetKeyDown(k);
        }

        static Vector2 Stick(short x, short y)
        {
            var v = new Vector2(x / 32767f, y / 32767f);
            float m = v.magnitude, dz = Plugin.DeadZone.Value;
            return m <= dz ? Vector2.zero : v / m * Mathf.Clamp01((m - dz) / (1f - dz));
        }

        public static void Poll()
        {
            if (frame == Time.frameCount) return;
            frame = Time.frameCount;
            prev = cur;
            down.Clear();
            escape = false;
            Field.WantSelect = Field.WantCycle = Field.WantClear = false;

#if LAB
            connected = Lab.Read(out cur);
#else
            connected = XInput.Read(out cur);
            if (!Application.isFocused) cur = default(PadState);
#endif
            RealMouse.Step(connected && Plugin.IgnoreMouseClicksFromTriggers.Value, cur.LT > 20 || cur.RT > 20);
            RealKeys.Step(connected && Plugin.IgnoreKeysFromButtons.Value, cur.Buttons != 0 || cur.LT > 20 || cur.RT > 20);
            Left = Stick(cur.LX, cur.LY);
            Right = Stick(cur.RX, cur.RY);

            var mouse = Input.mousePosition;
            if (connected && (cur.Buttons != 0 || cur.LT > 60 || cur.RT > 60 || Left != Vector2.zero || Right != Vector2.zero))
            {
                if (!Using) { Using = true; Cursor = Clamp(mouse); lastMouse = mouse; }
            }
            else if (Using && ((mouse - lastMouse).sqrMagnitude > 16f || RealMouse.Get(0) || !connected))
                Using = false;
            lastMouse = mouse;
            if (UnityEngine.Cursor.visible == Using) UnityEngine.Cursor.visible = !Using;

            var was = Context;
            Context = Detect();
            if (Context != was)
            {
                armed = false;
                CursorOn = false;
                cornerWas = false;
                ltTap = -1f;
                pulse = 0;
                homeUntil = Time.unscaledTime + 0.8f;
            }
            if (Context == Ctx.Files)
            {
                int page = Priv.Get<int>(files, "currentPage") * 100 + files.editingSlot;
                if (page != filesPage) { filesPage = page; homeUntil = Time.unscaledTime + 0.8f; }
            }
            NamePad.Check(files);
            if (!Held(Btn.A) && !Held(Btn.R3)) armed = true;
            if (pulse > 0) { pulse--; click = pulse > 0; if (Using) return; }
            click = false;
            if (Using) Act();
        }

        static Ctx Detect()
        {
            if (Time.unscaledTime >= nextFind && (!ground || !map || !files))
            {
                nextFind = Time.unscaledTime + 0.5f;
                if (!ground) ground = UnityEngine.Object.FindObjectOfType<MotherBrain_Ground>();
                if (!files) files = UnityEngine.Object.FindObjectOfType<MotherBrain_FileIO>();
                if (!map && !ground) map = UnityEngine.Object.FindObjectOfType<MotherBrain_Map>();
            }
            if (files) return files.noInput ? Ctx.None : Ctx.Files;
            if (ground)
            {
                map = ground.inventoryBrain;
                if (map && map.enabled) return map.killInput ? Ctx.None : Ctx.Equip;
                if (ground.autoPilot || ground.transitioning || ground.playerState == CharacterState.dead) return Ctx.None;
                if (ground.paused) return Ctx.Pause;
                if (ground.levelingUp) return Ctx.LevelUp;
                if (ground.merchantActive) return Ctx.Training;
                return ground.playerState == CharacterState.talking ? Ctx.Talk : Ctx.Field;
            }
            if (map && map.onMapScreen)
                switch (map.controlMode)
                {
                    case ControlMode.Map: return Ctx.Map;
                    case ControlMode.Equip: return Ctx.Equip;
                    case ControlMode.Options: return Ctx.Options;
                }
            return Ctx.None;
        }

        static Vector2 Clamp(Vector2 p)
        {
            return new Vector2(Mathf.Clamp(p.x, 0, Screen.width - 1), Mathf.Clamp(p.y, 0, Screen.height - 1));
        }

        static void MoveCursor(Vector2 v)
        {
            // Squared response: fine control near the centre, full speed at the edge.
            Cursor = Clamp(Cursor + v * v.magnitude * Plugin.CursorSpeed.Value * Screen.height * Time.unscaledDeltaTime);
        }

        public static void ClickAt(Vector2 p) { Cursor = Clamp(p); pulse = 3; click = true; }

        static bool ClickNamed(Camera cam, params string[] names)
        {
            // Several screens reuse names such as exitButton, so take the one this camera can see.
            if (cam)
                foreach (var c in UnityEngine.Object.FindObjectsOfType<Collider>())
                {
                    if (Array.IndexOf(names, c.name) < 0) continue;
                    var p = cam.WorldToScreenPoint(c.bounds.center);
                    if (p.z <= 0 || p.x < 0 || p.y < 0 || p.x > Screen.width || p.y > Screen.height) continue;
                    ClickAt(p);
                    return true;
                }
            return false;
        }

        static Vector2 DPad()
        {
            if (Pressed(Btn.Up)) return Vector2.up;
            if (Pressed(Btn.Down)) return Vector2.down;
            if (Pressed(Btn.Left)) return Vector2.left;
            return Pressed(Btn.Right) ? Vector2.right : Vector2.zero;
        }

        static void Act()
        {
            switch (Context)
            {
                case Ctx.None:
                    click = Held(Btn.A) && armed;   // skips the title screen
                    return;
                case Ctx.Field: FieldButtons(); return;
                case Ctx.Talk: Talk(); return;
                case Ctx.Map: MapScreen(); return;
            }

            if (NamePad.On)
            {
                CursorOn = false;
                bool done = NamePad.Step();
                if (NamePad.On) return;
                CursorOn = true;
                armed = false;
                homeUntil = 0f;
                if (done) Nav.First(files.IOCamera, files.cornerArrowMask, "next");
                return;
            }

            // Everything else is a menu driven by the cursor.
            CursorOn = true;
            var d = DPad();
            if (Left != Vector2.zero || d != Vector2.zero || Pressed(Btn.A)) homeUntil = 0f;
            if (Time.unscaledTime < homeUntil) Nav.Home(Views());   // follows panels that slide in
            MoveCursor(Left);
            if (d != Vector2.zero) Nav.Snap(d, Views());
            click = Held(Btn.A) && armed;

            switch (Context)
            {
                case Ctx.Pause:
                    escape = Pressed(Btn.B) || Pressed(Btn.Start);
                    break;
                case Ctx.LevelUp:
                    if (Pressed(Btn.Start) || (Pressed(Btn.B) && Priv.Get<int>(ground, "levelUpPointsSpent") == 0))
                        ClickNamed(ground.HUDCamera, "levelUp_confirmButton");
                    break;
                case Ctx.Training:
                    if (Pressed(Btn.B)) ClickNamed(ground.merchantUI.HUDCamera, "Button_Cancel");
                    break;
                case Ctx.Options:
                    if (Pressed(Btn.B) || Pressed(Btn.Start)) ClickNamed(map.optionsCamera, "exitButton");
                    break;
                case Ctx.Equip: Equip(); break;
                case Ctx.Files:
                    Rect box;
                    if (Pressed(Btn.A) && NamePad.Box(files, out box) && box.Contains(Cursor)) { click = CursorOn = false; NamePad.Open(); }
                    else if (Pressed(Btn.B)) ClickNamed(files.IOCamera, files.editingSlot > 0 ? "close" : "back");
                    else if (Pressed(Btn.Start) && Priv.Get<int>(files, "currentPage") != 0) ClickNamed(files.IOCamera, "next");
                    break;
            }
        }

        static void Equip()
        {
            if (Right.y != 0f)
            {
                bool second = Priv.Get<int>(map, "inventoryPage") == 1;
                // The stat list sits left of centre and the item list right of it.
                var t = map.equipMenuCamera && Priv.Get<bool>(map, "inventoryPresent")
                    ? (second ? map.inventoryPositionTarget2 : map.inventoryPositionTarget)
                    : map.statPositionTarget;
                t.position += Vector3.down * Right.y * 6f * Time.unscaledDeltaTime;
            }
            if (Pressed(Btn.LB) || Pressed(Btn.RB))
            {
                if (map.activeMerchant >= 0) ClickNamed(map.equipMenuCamera, Pressed(Btn.LB) ? "Button_Buy" : "Button_Sell");
                else
                {
                    int page = (Priv.Get<int>(map, "currentPage") + (Pressed(Btn.RB) ? 1 : 2)) % 3;
                    ClickNamed(map.equipMenuCamera, new[] { "equipButton", "skillsButton", "passiveButton" }[page]);
                }
            }
            else if (Pressed(Btn.B) && Priv.Get<int>(map, "inventoryPage") == 1)
            {
                // Back out of a skill category, as the game's swipe gesture does.
                map.selectedSlot = null;
                Priv.Set(map, "selectedCategory", null);
                Priv.Set(map, "inventoryPage", 0);
                map.highlight(null, string.Empty);
                map.printText(string.Empty);
            }
            else if (Pressed(Btn.B) || Pressed(Btn.Back) || Pressed(Btn.Start)) escape = true;
        }

        /// <summary>The camera and layer pairs the current screen raycasts against.</summary>
        static List<Nav.View> Views()
        {
            var v = new List<Nav.View>();
            switch (Context)
            {
                case Ctx.Pause: v.Add(new Nav.View(ground.cameraLensOverlay, ground.pauseMenuMask)); break;
                case Ctx.LevelUp: v.Add(new Nav.View(ground.HUDCamera, ground.levelUpMask)); break;
                case Ctx.Training: v.Add(new Nav.View(ground.merchantUI.HUDCamera, ground.merchantUI.levelUpMask)); break;
                case Ctx.Equip: v.Add(new Nav.View(map.equipMenuCamera, map.mainMenuMask)); break;
                case Ctx.Options: v.Add(new Nav.View(map.optionsCamera, map.mainMenuMask)); break;
                case Ctx.Map:
                    if (map.showCornerMenu) v.Add(new Nav.View(map.cornerCameraLens, map.mainMenuMask));
                    v.Add(new Nav.View(map.cameraLens, map.mainMenuMask));
                    break;
                case Ctx.Files:
                    if (Priv.Get<int>(files, "currentPage") != 0) v.Add(new Nav.View(files.IOCamera, files.cornerArrowMask));
                    else if (files.editingSlot > 0) v.Add(new Nav.View(files.IOCamera, files.subButtonsMask));
                    else
                    {
                        v.Add(new Nav.View(files.IOCamera, files.IOMask));
                        v.Add(new Nav.View(files.IOCamera, files.CogMask));
                        v.Add(new Nav.View(files.IOCamera, files.quitMask));
                    }
                    break;
            }
            return v;
        }

        /// <summary>The name box is not a collider, so D-pad navigation asks for it separately.</summary>
        public static bool NameBox(out Vector2 p)
        {
            Rect r;
            p = Vector2.zero;
            if (Context != Ctx.Files || !NamePad.Box(files, out r)) return false;
            p = r.center;
            return true;
        }

        static void FreeCursor()
        {
            if (Right != Vector2.zero)
            {
                if (!CursorOn) { CursorOn = true; Cursor = new Vector2(Screen.width / 2f, Screen.height / 2f); }
                MoveCursor(Right);
                cursorIdle = 0f;
            }
            else if (CursorOn && !click && (cursorIdle += Time.unscaledDeltaTime) > 4f) CursorOn = false;
        }

        static void MapScreen()
        {
            FreeCursor();
            var d = DPad();
            if (d != Vector2.zero) { CursorOn = true; cursorIdle = 0f; homeUntil = 0f; Nav.Snap(d, Views()); }

            // Standing on a location opens its menu: offer the first entry so A enters it.
            bool corner = map.showCornerMenu;
            if (corner && !cornerWas && (cornerWas = Nav.First(map.cornerCameraLens, map.mainMenuMask, "slot"))) homeUntil = Time.unscaledTime + 0.8f;
            else if (corner && cornerWas && Time.unscaledTime < homeUntil && d == Vector2.zero && Right == Vector2.zero)
                Nav.First(map.cornerCameraLens, map.mainMenuMask, "slot");   // follows the panel as it slides in
            else if (!corner && cornerWas) cornerWas = CursorOn = false;
            if (corner && cornerWas) { cursorIdle = 0f; CursorOn = true; }

            if (CursorOn) click = armed && (Held(Btn.A) || Held(Btn.R3));
            if (Pressed(Btn.Back) || Pressed(Btn.Y)) down.Add("i");
            // Escape quits to the title from here, so Start opens the options screen instead.
            if (Pressed(Btn.Start)) ClickNamed(map.cameraLens, "options");
            Field.MoveOnMap(map, Left);
        }

        public static readonly Btn[] SkillButtons = { Btn.X, Btn.Y, Btn.B, Btn.RB };

        static void FieldButtons()
        {
            FreeCursor();
            if (Left != Vector2.zero && Right == Vector2.zero && !click) CursorOn = false;
            if (CursorOn) click = armed && (Held(Btn.A) || Held(Btn.R3));

            for (int i = 0; i < SkillButtons.Length; i++)
                if (Pressed(SkillButtons[i])) down.Add((i + (LT ? 5 : 1)).ToString());
            if (Pressed(Btn.LB)) down.Add("q");
            if (Pressed(Btn.Back)) down.Add("i");
            escape = Pressed(Btn.Start);

            if (Pressed(Btn.A) && armed && !CursorOn)
            {
                int k = Field.FriendlyAction(ground);
                if (k >= 0) down.Add((k + 1).ToString());
                else Field.WantSelect = true;
            }
            Field.WantCycle = RTPressed || Pressed(Btn.Right);
            Field.WantClear = Pressed(Btn.L3) || Pressed(Btn.Down) || LTTapped();
            if (Pressed(Btn.Up)) ClickNamed(ground.HUDCamera, "LevelUpButton");
        }

        // LT is also the modifier for skills 5-8, so only a short press with no other button counts.
        static bool LTTapped()
        {
            bool lt = LT, tapped = false;
            if (lt && !ltWas) ltTap = Time.unscaledTime;
            if (cur.Buttons != 0 || cur.RT > 60) ltTap = -1f;
            if (!lt && ltWas) { tapped = ltTap >= 0f && Time.unscaledTime - ltTap <= TapTime; ltTap = -1f; }
            ltWas = lt;
            return tapped;
        }

        /// <summary>Replies that are only an icon have nothing to preview: the game says them on the first press.</summary>
        public static bool Immediate(MotherBrain_Ground g, int slot)
        {
            // By slot, not by dialogFunctions[slot], because that is what the game checks.
            var r = g.DB.dialog.dialog[g.playerTarget.myDialog].exchanges[g.playerTarget.currentExchange].responses[slot];
            return (r.icon == ResponseIcon.next || r.icon == ResponseIcon.exit) && r.speech == string.Empty;
        }

        static void Talk()
        {
            var g = ground;
            if (!g.playerTarget || g.actionBarState != ActionBarState.talk) return;
            var flick = new Vector2(Mathf.Abs(Left.x) > 0.6f ? Mathf.Sign(Left.x) : 0f, 0f);
            var d = DPad();
            if (d == Vector2.zero && flick != flickPrev) d = flick;
            flickPrev = flick;

            // The red borders say "available" for hidden slots too, so ask which slots hold a reply.
            var open = new List<int>();
            for (int i = 0; i < g.dialogFunctions.Length; i++)
                if (g.dialogFunctions[i] >= 0) open.Add(i);
            if (open.Count == 0) return;

            int lit = open.IndexOf(g.litDialogChoice);
            // First press previews a reply, a second press on the same reply says it.
            if (d.x != 0f)
            {
                int to = open[lit < 0 ? 0 : (lit + (d.x > 0 ? 1 : open.Count - 1)) % open.Count];
                if (open.Count > 1 && !Immediate(g, to)) down.Add((to + 1).ToString());
            }
            else if (Pressed(Btn.A) && armed)
                down.Add((open[lit < 0 ? 0 : lit] + 1).ToString());
            else
                for (int i = 0; i < SkillButtons.Length; i++)
                    if (Pressed(SkillButtons[i]) && open.Contains(i)) down.Add((i + 1).ToString());
        }
    }

    /// <summary>Real mouse buttons and touch, minus the clicks Steam Input sends together with a trigger.</summary>
    static class RealMouse
    {
        enum Phase { Up, Waiting, Passed, Blocked }

        static readonly Phase[] phase = new Phase[2];
        static readonly bool[] on = new bool[2];
        static readonly float[] since = new float[2];
        static readonly int[] frames = new int[2];
        static float triggerTime = -1f;

        public static bool Get(int b) { return b < on.Length ? on[b] : Input.GetMouseButton(b); }

        public static void Step(bool filter, bool trigger)
        {
            float now = Time.unscaledTime;
            if (trigger) triggerTime = now;
            for (int b = 0; b < on.Length; b++)
            {
                bool raw = Input.GetMouseButton(b);
                if (!filter) { on[b] = raw; phase[b] = raw ? Phase.Passed : Phase.Up; frames[b] = 2; continue; }

                if (phase[b] == Phase.Up && raw) { phase[b] = Phase.Waiting; since[b] = now; frames[b] = 0; }
                // The click can arrive just before its trigger, so a new press is held back briefly.
                // A tap that ends in the meantime still goes through, late.
                if (phase[b] == Phase.Waiting)
                {
                    if (now - triggerTime < 0.1f) phase[b] = Phase.Blocked;
                    else if (++frames[b] > 2 && now - since[b] >= 0.06f) { phase[b] = Phase.Passed; frames[b] = 0; }
                }
                // The game needs to see a press for a frame or two before the release.
                if (phase[b] == Phase.Passed && !raw && frames[b] >= 2) phase[b] = Phase.Up;
                else if (phase[b] == Phase.Blocked && !raw) phase[b] = Phase.Up;
                on[b] = phase[b] == Phase.Passed;
                if (on[b]) frames[b]++;
            }
        }
    }

    /// <summary>Real keyboard keys, minus the ones Steam Input sends together with a pad button.</summary>
    static class RealKeys
    {
        internal enum Phase { Up, Waiting, Passed, Blocked }

        public class Key
        {
            public bool Held, Pressed, Released;
            internal string Name;
            internal Phase State;
            internal int Frames;
            internal float Since;
        }

        static readonly Dictionary<string, Key> keys = new Dictionary<string, Key>();
        static float padTime = -1f;

        static RealKeys()
        {
            // Every key the redirected game code asks for by name, and Escape.
            foreach (var n in new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "q", "c", "i", "escape" })
                keys[n] = new Key { Name = n };
        }

        public static Key Get(string k) { return keys[k]; }

        public static void Step(bool filter, bool pad)
        {
            float now = Time.unscaledTime;
            if (pad) padTime = now;
            foreach (var k in keys.Values)
            {
                bool raw = Input.GetKey(k.Name), was = k.Held;
                if (!filter)
                {
                    k.Held = raw; k.Pressed = Input.GetKeyDown(k.Name); k.Released = Input.GetKeyUp(k.Name);
                    k.State = raw ? Phase.Passed : Phase.Up;
                    continue;
                }

                var s = k.State;
                if (s != Phase.Waiting && s != Phase.Up && !raw) s = Phase.Up;
                else if (s == Phase.Up && (raw || Input.GetKeyDown(k.Name))) { s = Phase.Waiting; k.Since = now; k.Frames = 0; }
                // The key can arrive just before its button, so a new press is held back briefly.
                // Once blocked it stays blocked until released, because the game acts on the release.
                if (s == Phase.Waiting)
                {
                    if (now - padTime < 0.15f) s = Phase.Blocked;
                    else if (++k.Frames > 2 && now - k.Since >= 0.06f) s = Phase.Passed;
                }
                k.State = s;
                k.Held = s == Phase.Passed;
                k.Pressed = k.Held && !was;
                k.Released = was && !k.Held;
            }
        }
    }

    /// <summary>D-pad navigation between whatever colliders the current screen makes clickable.</summary>
    static class Nav
    {
        public struct View
        {
            public Camera Cam; public int Mask;
            public View(Camera c, LayerMask m) { Cam = c; Mask = m; }
        }

        static bool Point(View v, Collider c, out Vector2 p)
        {
            p = Vector2.zero;
            if (!v.Cam || !c.enabled || (v.Mask & (1 << c.gameObject.layer)) == 0 || c.name == "PlayerPreviewHitbox") return false;
            if (c.name != "slot" && c.name != "levelUp_confirmButton")
            {
                // Hidden plus/minus buttons keep their colliders.
                var r = c.GetComponent<Renderer>();
                if (Pad.Context == Ctx.LevelUp && r && !r.enabled) return false;
            }
            var s = v.Cam.WorldToScreenPoint(c.bounds.center);
            if (s.z <= 0 || s.x < 0 || s.y < 0 || s.x >= Screen.width || s.y >= Screen.height) return false;
            RaycastHit hit;
            if (!Physics.Raycast(v.Cam.ScreenPointToRay(s), out hit, 2000f, v.Mask) || hit.collider != c) return false;
            p = s;
            return true;
        }

        static void Consider(Vector2 p, Vector2 dir, ref Vector2 best, ref float bestScore)
        {
            var d = p - Pad.Cursor;
            float along = Vector2.Dot(d, dir);
            if (along < Screen.height * 0.012f) return;
            float score = along + 2.5f * (d - dir * along).magnitude;
            if (score < bestScore) { bestScore = score; best = p; }
        }

        public static void Snap(Vector2 dir, List<View> views)
        {
            var best = Vector2.zero;
            float bestScore = float.MaxValue;
            foreach (var c in UnityEngine.Object.FindObjectsOfType<Collider>())
                foreach (var v in views)
                {
                    Vector2 p;
                    if (!Point(v, c, out p)) continue;
                    Consider(p, dir, ref best, ref bestScore);
                }
            Vector2 name;
            if (Pad.NameBox(out name)) Consider(name, dir, ref best, ref bestScore);
            if (bestScore < float.MaxValue) Pad.Cursor = best;
        }

        /// <summary>Puts the cursor on the control nearest the middle when a menu opens.</summary>
        public static void Home(List<View> views)
        {
            Vector2 name;
            if (Pad.NameBox(out name)) { Pad.Cursor = name; return; }
            var from = new Vector2(Screen.width * 0.46f, Screen.height * 0.55f);
            float best = float.MaxValue;
            foreach (var c in UnityEngine.Object.FindObjectsOfType<Collider>())
                foreach (var v in views)
                {
                    Vector2 p;
                    if (!Point(v, c, out p)) continue;
                    bool preferred = c.name == "weaponFrame" || c.name == "Button_Train" || c.name == "resume";
                    float d = preferred ? -1f : (p - from).sqrMagnitude;
                    if (d >= best) continue;
                    best = d;
                    Pad.Cursor = p;
                }
        }

        /// <summary>Moves the cursor to the topmost collider with this name.</summary>
        public static bool First(Camera cam, LayerMask mask, string name)
        {
            bool found = false;
            var best = Vector2.zero;
            foreach (var c in UnityEngine.Object.FindObjectsOfType<Collider>())
            {
                Vector2 p;
                if (c.name != name || !Point(new View(cam, mask), c, out p) || (found && p.y <= best.y)) continue;
                found = true;
                best = p;
            }
            if (found) Pad.Cursor = best;
            return found;
        }
    }
}
