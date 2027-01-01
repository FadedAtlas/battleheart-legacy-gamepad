// Copyright (C) 2026 FadedAtlas
// SPDX-License-Identifier: LGPL-2.1-or-later

using System.Collections.Generic;
using UnityEngine;

namespace BHLGamepad
{
    /// <summary>The list in the bottom left corner: which buttons do something on this screen right now.</summary>
    static class Legend
    {
        public struct Line { public string[] Keys; public string Label; public bool Dim; }

        /// <summary>Key names Overlay draws as a D-pad instead of text.</summary>
        public const string DPad = "+", DPadUp = "+up";

        public static readonly List<Line> Lines = new List<Line>();

        static void Add(string label, params string[] keys) { Lines.Add(new Line { Keys = keys, Label = label }); }

        /// <summary>A button that belongs here but has nothing to do at the moment.</summary>
        static void AddDim(string label, params string[] keys) { Lines.Add(new Line { Keys = keys, Label = label, Dim = true }); }

        static void AddCursor() { Add("Cursor", "L Stick", DPad); }

        /// <summary>Works out the lines for this frame, top to bottom. Lasting ones go last, so they stay in place.</summary>
        public static void Update()
        {
            Lines.Clear();
            switch (Pad.Context)
            {
                case Ctx.Field: Walking(Pad.Ground); break;
                case Ctx.Talk: Talking(Pad.Ground); break;
                case Ctx.Map:
                    if (Pad.CursorOn) Add(Pad.Map.showCornerMenu ? "Enter" : "Click", "A");
                    Add("Travel", "L Stick");
                    Add("Inventory", "Y");
                    Add("Options", "START");
                    break;
                case Ctx.Pause:
                    AddCursor();
                    Add("Select", "A");
                    Add("Resume", "B");
                    break;
                case Ctx.LevelUp:
                    AddCursor();
                    Add("Select", "A");
                    // B does nothing once points are spent, so that they are not confirmed by accident.
                    if (Priv.Get<int>(Pad.Ground, "levelUpPointsSpent") == 0) Add("Close", "B");
                    else Add("Confirm", "START");
                    break;
                case Ctx.Training:
                    AddCursor();
                    Add("Select", "A");
                    Add("Cancel", "B");
                    break;
                case Ctx.Options:
                    AddCursor();
                    Add("Select", "A");
                    Add("Back", "B");
                    break;
                case Ctx.Equip:
                    AddCursor();
                    Add("Select", "A");
                    if (Pad.Map.activeMerchant >= 0) { Add("Buy", "LB"); Add("Sell", "RB"); }
                    else Add("Tabs", "LB", "RB");
                    Add("Scroll", "R Stick");
                    Add(Priv.Get<int>(Pad.Map, "inventoryPage") == 1 ? "Back" : "Close", "B");
                    break;
                case Ctx.Files: Files(Pad.Files); break;
            }
        }

        static void Walking(MotherBrain_Ground g)
        {
            var target = g.playerTarget;
            var near = Field.Candidate;
            int friendly = Field.FriendlyAction(g);
            bool combat = g.actionBarState == ActionBarState.combat, second = false;
            // By what is learned, not by what is ready, so the line does not blink with every cooldown.
            for (int i = 4; combat && i < 8 && i < g.DB.skillCount; i++) second |= g.DB.equippedSkills[i] != SkillName.Empty;
            // The game keeps its menus shut while anything is after the player.
            bool menus = (g.playerState == CharacterState.idle || g.playerState == CharacterState.moving) && g.menuOkay();

            if (Pad.CursorOn) Add("Click", "A");
            else if (friendly >= 0) Add(Verb(g.friendlyFunctions[friendly]), "A");
            else if (near && near != target) Add(Field.Attackable(g, near) ? "Attack" : "Select", "A");
            else if (Field.CanApproach(g)) Add("Approach", "A");
            if (Field.CanCycle) Add(target ? "Next enemy" : "Target enemy", "RT");
            // Shown even with nobody else to switch to, so that the button can be learned.
            else if (target && Field.Attackable(g, target)) AddDim("Next enemy", "RT");
            if (target) Add("Clear target", "LT");
            if (second) Add("Hold: skills 5-8", "LT");
            if (combat && g.redBorders[8].localPosition.y != 0f) Add("Potion", "LB");
            if (menus && g.DB.pointsToSpend > 0) Add("Level up", DPadUp);
            if (!target)
            {
                if (!Pad.CursorOn) Add("Cursor", "R Stick");
                if (menus) Add("Inventory", "BACK");
            }
            Add("Pause", "START");
        }

        static string Verb(FriendlyFunction f)
        {
            switch (f)
            {
                case FriendlyFunction.talk: return "Talk";
                case FriendlyFunction.buy: return "Trade";
                case FriendlyFunction.train: return "Train";
                case FriendlyFunction.open: return "Open";
            }
            return "Use";
        }

        static void Talking(MotherBrain_Ground g)
        {
            if (!g.playerTarget || g.actionBarState != ActionBarState.talk) return;
            int open = 0, first = -1;
            for (int i = 0; i < g.dialogFunctions.Length; i++)
                if (g.dialogFunctions[i] >= 0) { if (open++ == 0) first = i; }
            if (open == 0) return;
            bool lit = g.litDialogChoice >= 0;
            if (open > 1) Add("Choose", "L Stick", DPad);
            Add(lit ? "Say it" : Pad.Immediate(g, first) ? "Continue" : "Preview", "A");
        }

        static void Files(MotherBrain_FileIO f)
        {
            if (NamePad.On)
            {
                // Its other buttons are marked on the picker itself.
                Add("Choose letter", "L Stick", DPad);
                Add("Type", "A");
                Add("Close", "B");
                return;
            }
            AddCursor();
            Rect box;
            Add(NamePad.Box(f, out box) && box.Contains(Pad.Cursor) ? "Edit name" : "Select", "A");
            bool page = Priv.Get<int>(f, "currentPage") != 0;
            if (page) Add("Next", "START");
            if (page || f.editingSlot > 0) Add("Back", "B");
        }

        /// <summary>How far up to start, in pixels, so a column this wide stays clear of the game's own buttons.</summary>
        public static float Floor(float right)
        {
            float h = Screen.height;
            if (Pad.Context == Ctx.Map) return h * 0.14f;     // quit and options icons
            if (Pad.Context == Ctx.Files && Priv.Get<int>(Pad.Files, "currentPage") != 0) return h * 0.2f;   // the Cancel arrow
            float floor = 0f;
            var g = Pad.Ground;
            if (!g || (Pad.Context != Ctx.Field && Pad.Context != Ctx.Talk)) return floor;
            for (int i = 0; i < g.HUDButtons.Length && i < g.redBorders.Length && i < 9; i++)
            {
                bool shown = g.redBorders[i].localPosition.y != 0f || (g.actionBarState == ActionBarState.combat && i < g.DB.skillCount);
                var c = shown && g.HUDButtons[i] ? g.HUDButtons[i].GetComponent<Collider>() : null;
                if (!c) continue;
                var min = g.HUDCamera.WorldToScreenPoint(c.bounds.min);
                var max = g.HUDCamera.WorldToScreenPoint(c.bounds.max);
                if (Mathf.Min(min.x, max.x) < right) floor = Mathf.Max(floor, Mathf.Max(min.y, max.y) + h * 0.02f);
            }
            return floor;
        }
    }
}
