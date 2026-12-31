// Copyright (C) 2026 FadedAtlas
// SPDX-License-Identifier: LGPL-2.1-or-later

using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BHLGamepad
{
    /// <summary>
    /// Letter picker for the character name. The name box is a Unity UI field, which the redirected
    /// mouse input never reaches, so the picker writes its text directly and never gives it focus:
    /// a focused field would also type any keys a Steam Input layout sends alongside the pad.
    /// </summary>
    static class NamePad
    {
        public static readonly string[] Rows = { "1234567890", "qwertyuiop", "asdfghjkl'", "zxcvbnm-._" };
        public static readonly string[] Actions = { "Shift", "Space", "Delete", "Done" };
        const int Cols = 10;

        public static bool On, Upper;
        public static int Row, Col;               // Row == Rows.Length is the action row, Col still counts letters

        static MotherBrain_FileIO owner;
        static TMP_InputField field;
        static string original;                   // what the box held on arrival (placeholder or last character), replaced by the first letter
        static Vector2 heldDir;
        static float repeatAt;

        public static int Action { get { return Row == Rows.Length ? Col * Actions.Length / Cols : -1; } }
        public static string Text { get { return field ? field.text : ""; } }
        static bool Fresh { get { return field.text == original; } }

        static bool Find(MotherBrain_FileIO f)
        {
            if (!f || !f.showInputField || !f.inputField || Priv.Get<int>(f, "currentPage") != 2) { owner = null; return false; }
            if (owner != f || !field)
            {
                field = f.inputField.GetComponentInChildren<TMP_InputField>(true);
                if (!field) return false;
                owner = f;
                original = field.text;
            }
            return field.isActiveAndEnabled;
        }

        /// <summary>Where the name box is on screen, in the same coordinates as the cursor.</summary>
        public static bool Box(MotherBrain_FileIO f, out Rect r)
        {
            r = new Rect();
            if (!Find(f)) return false;
            var canvas = field.GetComponentInParent<Canvas>();
            if (!canvas) return false;
            canvas = canvas.rootCanvas;
            var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var c = new Vector3[4];
            ((RectTransform)field.transform).GetWorldCorners(c);
            var a = RectTransformUtility.WorldToScreenPoint(cam, c[0]);
            var b = RectTransformUtility.WorldToScreenPoint(cam, c[2]);
            r = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            return r.width > 1f && r.center.x > 0 && r.center.x < Screen.width;
        }

        public static void Open()
        {
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            field.DeactivateInputField();
            On = true;
            Row = 1; Col = 0;
            heldDir = Vector2.zero;
            AutoShift();
        }

        /// <summary>Tracks the name page, and closes the picker if the page has gone or another device took over.</summary>
        public static void Check(MotherBrain_FileIO f)
        {
            bool there = Find(f);   // every frame, so that each visit to the page is noticed
            if (!Pad.Using || !there) On = false;
        }

        static void AutoShift() { Upper = Fresh || Text.Length == 0 || Text.EndsWith(" "); }

        static void Type(char ch)
        {
            string t = Fresh ? "" : field.text;
            if (field.characterLimit > 0 && t.Length >= field.characterLimit) return;
            if (ch == ' ' && t.Length == 0) return;
            field.text = t + (Upper ? char.ToUpperInvariant(ch) : ch);
            AutoShift();
        }

        static void Delete()
        {
            string t = field.text;
            field.text = Fresh || t.Length == 0 ? "" : t.Substring(0, t.Length - 1);
            AutoShift();
        }

        static void Move(Vector2 d)
        {
            int rows = Rows.Length + 1;
            Row = (Row - (int)d.y + rows) % rows;
            if (d.x == 0f) return;
            if (Row < Rows.Length) Col = (Col + (int)d.x + Cols) % Cols;
            else
            {
                int n = Actions.Length, k = (Action + (int)d.x + n) % n;
                Col = (k * Cols + Cols / 2) / n;   // a column under the middle of that key
            }
        }

        static Vector2 Direction()
        {
            if (Pad.Held(Btn.Up)) return Vector2.up;
            if (Pad.Held(Btn.Down)) return Vector2.down;
            if (Pad.Held(Btn.Left)) return Vector2.left;
            if (Pad.Held(Btn.Right)) return Vector2.right;
            var v = Pad.Left;
            if (v.magnitude < 0.5f) return Vector2.zero;
            return Mathf.Abs(v.x) > Mathf.Abs(v.y) ? new Vector2(Mathf.Sign(v.x), 0) : new Vector2(0, Mathf.Sign(v.y));
        }

        /// <summary>One frame of input. Returns true when the name was finished with Done or Start.</summary>
        public static bool Step()
        {
            var d = Direction();
            if (d != heldDir) { heldDir = d; repeatAt = Time.unscaledTime + 0.4f; if (d != Vector2.zero) Move(d); }
            else if (d != Vector2.zero && Time.unscaledTime >= repeatAt) { repeatAt = Time.unscaledTime + 0.11f; Move(d); }

            if (Pad.Pressed(Btn.B)) { On = false; return false; }
            if (Pad.Pressed(Btn.Start)) { On = false; return true; }
            if (Pad.Pressed(Btn.X)) Delete();
            else if (Pad.Pressed(Btn.Y)) Upper = !Upper;
            else if (Pad.Pressed(Btn.A))
                switch (Action)
                {
                    case -1: Type(Rows[Row][Col]); break;
                    case 0: Upper = !Upper; break;
                    case 1: Type(' '); break;
                    case 2: Delete(); break;
                    case 3: On = false; return true;
                }
            return false;
        }
    }
}
