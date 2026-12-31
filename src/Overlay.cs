// Copyright (C) 2026 FadedAtlas
// SPDX-License-Identifier: LGPL-2.1-or-later

using UnityEngine;

namespace BHLGamepad
{
    /// <summary>Cursor and button prompts.</summary>
    static class Overlay
    {
        static Texture2D ring, disc;
        static GUIStyle text;
        static readonly string[] Skill = { "X", "Y", "B", "RB" };

        static Texture2D Circle(int n, float inner)
        {
            var t = new Texture2D(n, n, TextureFormat.ARGB32, false) { hideFlags = HideFlags.HideAndDontSave };
            float r = n / 2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    float a = Mathf.Clamp01(r - d) * (inner > 0 ? Mathf.Clamp01(d - inner * r) : 1f);
                    t.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            t.Apply();
            return t;
        }

        static void Tex(Texture2D t, Vector2 p, float size, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(new Rect(p.x - size / 2, Screen.height - p.y - size / 2, size, size), t);
        }

        static Color Tint(string s)
        {
            switch (s[s.Length - 1])
            {
                case 'A': return new Color(0.45f, 0.9f, 0.4f);
                case 'X': return new Color(0.45f, 0.7f, 1f);
                case 'Y': return new Color(1f, 0.85f, 0.3f);
            }
            return s == "B" ? new Color(1f, 0.45f, 0.4f) : Color.white;
        }

        static void Badge(string s, Vector2 p, float alpha)
        {
            float h = Screen.height * 0.034f;
            Tex(disc, p, h, new Color(0.05f, 0.05f, 0.07f, 0.85f * alpha));
            text.fontSize = Mathf.RoundToInt(h * (s.Length > 1 ? 0.5f : 0.66f));
            var c = Tint(s); c.a = alpha;
            GUI.color = c;
            GUI.Label(new Rect(p.x - h, Screen.height - p.y - h / 2, h * 2, h), s, text);
        }

        public static void Draw()
        {
            if (!Pad.Using) return;
            if (!disc)
            {
                ring = Circle(64, 0.72f);
                disc = Circle(64, 0f);
                text = new GUIStyle { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                text.normal.textColor = Color.white;
            }
            GUI.depth = -1000;
            if (Plugin.ShowPrompts.Value) Prompts();
            if (NamePad.On) Letters();
            if (Pad.CursorOn)
            {
                float s = Screen.height * 0.04f;
                Tex(ring, Pad.Cursor, s * 1.12f, new Color(0, 0, 0, 0.8f));
                Tex(ring, Pad.Cursor, s, new Color(1f, 0.85f, 0.3f));
                Tex(disc, Pad.Cursor, s * 0.2f, Color.white);
            }
            GUI.color = Color.white;
        }

        static void Key(string s, Rect r, bool lit)
        {
            GUI.color = lit ? new Color(1f, 0.85f, 0.3f) : new Color(0.16f, 0.15f, 0.13f, 0.95f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = lit ? new Color(0.1f, 0.08f, 0.03f) : new Color(0.98f, 0.94f, 0.8f);
            GUI.Label(r, s, text);
        }

        static void Letters()
        {
            float h = Screen.height, key = h * 0.062f, gap = h * 0.007f, step = key + gap;
            int cols = NamePad.Rows[0].Length, rows = NamePad.Rows.Length;
            float w = cols * step - gap, x0 = (Screen.width - w) / 2, y0 = h * 0.615f, pad = gap * 2;
            GUI.color = new Color(0.04f, 0.04f, 0.05f, 0.92f);
            GUI.DrawTexture(new Rect(x0 - pad, y0 - pad, w + pad * 2, step * (rows + 1) - gap + pad * 2), Texture2D.whiteTexture);

            text.fontSize = Mathf.RoundToInt(key * 0.6f);
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    string s = NamePad.Rows[r][c].ToString();
                    Key(NamePad.Upper ? s.ToUpperInvariant() : s, new Rect(x0 + c * step, y0 + r * step, key, key), r == NamePad.Row && c == NamePad.Col);
                }
            int n = NamePad.Actions.Length;
            float aw = (w + gap) / n, ay = y0 + rows * step;
            for (int i = 0; i < n; i++)
            {
                text.fontSize = Mathf.RoundToInt(key * 0.42f);
                Key(NamePad.Actions[i], new Rect(x0 + i * aw, ay, aw - gap, key), i == NamePad.Action);
                string b = i == 0 ? "Y" : i == 2 ? "X" : i == 3 ? "ST" : null;
                if (b != null) Badge(b, new Vector2(x0 + i * aw + key * 0.4f, h - ay - key / 2), 1f);
            }
        }

        static void Prompts()
        {
            var g = Pad.Ground;
            if (!g || (Pad.Context != Ctx.Field && Pad.Context != Ctx.Talk)) return;

            for (int i = 0; i < g.HUDButtons.Length && i < g.redBorders.Length && i < 9; i++)
            {
                if (g.redBorders[i].localPosition.y == 0f || !g.HUDButtons[i]) continue;
                var c = g.HUDButtons[i].GetComponent<Collider>();
                var b = c ? c.bounds : new Bounds(g.HUDButtons[i].position, Vector3.zero);
                var p = (Vector2)g.HUDCamera.WorldToScreenPoint(new Vector3(b.center.x, b.max.y, b.center.z));
                if (i == 8) { if (g.actionBarState == ActionBarState.combat) Badge("LB", p, 1f); continue; }
                if (i > 3 && g.actionBarState != ActionBarState.combat) continue;
                if (g.actionBarState == ActionBarState.talk && (i == g.litDialogChoice || (i == 0 && g.litDialogChoice < 0))) { Badge("A", p, 1f); continue; }
                bool second = i > 3;
                Badge(Skill[i % 4], p, second == Pad.LT ? 1f : 0.35f);
            }

            var t = Field.Candidate;
            if (Pad.Context == Ctx.Field && !Pad.CursorOn && t && (t != g.playerTarget || Field.FriendlyAction(g) >= 0))
            {
                var p = g.cameraLens.WorldToScreenPoint(t.myTransform.position + Vector3.up * (t.myHeight + 1f));
                if (p.z > 0) Badge("A", p, 1f);
            }
        }
    }
}
