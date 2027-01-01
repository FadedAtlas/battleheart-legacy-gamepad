// Copyright (C) 2026 FadedAtlas
// SPDX-License-Identifier: LGPL-2.1-or-later

using UnityEngine;

namespace BHLGamepad
{
    /// <summary>Cursor and button prompts.</summary>
    static class Overlay
    {
        static Texture2D ring, disc, dot;
        static GUIStyle text, label;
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
                dot = Circle(32, 0f);   // legend badges are small, and a big circle shrunk that far gets rough edges
                text = new GUIStyle { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                text.normal.textColor = Color.white;
                label = new GUIStyle(text) { alignment = TextAnchor.MiddleLeft };
            }
            GUI.depth = -1000;
            if (Plugin.ShowPrompts.Value) Prompts();
            if (Plugin.ShowLegend.Value) Keys();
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

        // ---- Legend ----
        const float KeySize = 0.0255f;   // of the screen height; the prompts use 0.034

        static float KeyWidth(string k, float h)
        {
            if (k.Length == 1 || k[0] == '+') return h;
            text.fontSize = Mathf.RoundToInt(h * 0.62f);
            return Mathf.Round(Mathf.Max(h * 1.4f, text.CalcSize(new GUIContent(k)).x + h * 0.7f));
        }

        static void LegendKey(string k, Rect r, float alpha)
        {
            float h = r.height, half = h / 2;
            GUI.color = new Color(0.24f, 0.24f, 0.27f, 0.95f * alpha);
            // A circle, pulled apart in the middle for longer names.
            GUI.DrawTextureWithTexCoords(new Rect(r.x, r.y, half, h), dot, new Rect(0, 0, 0.5f, 1));
            if (r.width > h) GUI.DrawTexture(new Rect(r.x + half, r.y, r.width - h, h), Texture2D.whiteTexture);
            GUI.DrawTextureWithTexCoords(new Rect(r.xMax - half, r.y, half, h), dot, new Rect(0.5f, 0, 0.5f, 1));
            if (k[0] == '+')
            {
                float arm = Mathf.Round(h * 0.24f), len = Mathf.Round(h * 0.7f);
                float x = Mathf.Round(r.center.x - arm / 2), y = Mathf.Round(r.center.y - arm / 2), side = Mathf.Round((len - arm) / 2);
                bool up = k == Legend.DPadUp;
                GUI.color = up ? new Color(1, 1, 1, 0.4f * alpha) : new Color(1, 1, 1, alpha);
                GUI.DrawTexture(new Rect(x - side, y, arm + side * 2, arm), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(x, y + arm, arm, side), Texture2D.whiteTexture);
                GUI.color = new Color(1, 1, 1, alpha);
                GUI.DrawTexture(new Rect(x, y - side, arm, side), Texture2D.whiteTexture);
                return;
            }
            text.fontSize = Mathf.RoundToInt(h * (k.Length > 1 ? 0.62f : 0.76f));
            var c = k.Length > 1 ? Color.white : Tint(k);
            c.a *= alpha;
            GUI.color = c;
            GUI.Label(r, k, text);
        }

        static void Keys()
        {
            Legend.Update();
            var lines = Legend.Lines;
            if (lines.Count == 0) return;
            float sh = Screen.height, h = Mathf.Round(sh * KeySize), gap = Mathf.Round(h * 0.3f), step = h + gap, margin = Mathf.Round(sh * 0.012f);
            label.fontSize = Mathf.RoundToInt(h * 0.82f);

            float keys = 0f, words = 0f;
            foreach (var l in lines)
            {
                float w = -gap;
                foreach (var k in l.Keys) w += KeyWidth(k, h) + gap;
                keys = Mathf.Max(keys, w);
                words = Mathf.Max(words, label.CalcSize(new GUIContent(l.Label)).x);
            }
            float width = gap + keys + gap * 1.5f + words + gap * 2, height = lines.Count * step + gap;
            float top = Mathf.Round(sh - margin - Legend.Floor(margin + width) - height);
            GUI.color = new Color(0.04f, 0.04f, 0.05f, 0.55f);
            GUI.DrawTexture(new Rect(margin, top, width, height), Texture2D.whiteTexture);

            float y = top + gap;
            foreach (var l in lines)
            {
                float w = -gap;
                foreach (var k in l.Keys) w += KeyWidth(k, h) + gap;
                float x = margin + gap + Mathf.Round((keys - w) / 2), alpha = l.Dim ? 0.4f : 1f;
                foreach (var k in l.Keys) { float kw = KeyWidth(k, h); LegendKey(k, new Rect(x, y, kw, h), alpha); x += kw + gap; }
                GUI.color = new Color(0.98f, 0.94f, 0.8f, alpha);
                GUI.Label(new Rect(margin + gap + keys + gap * 1.5f, y, words + gap, h), l.Label, label);
                y += step;
            }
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
                var r = new Rect(x0 + i * aw, ay, aw - gap, key);
                bool start = i == 3;
                text.fontSize = Mathf.RoundToInt(key * 0.42f);
                Key(start ? "" : NamePad.Actions[i], r, i == NamePad.Action);
                if (start)
                {
                    // Too long for a round badge, so it gets the legend's wide one and the word moves over.
                    float bh = Mathf.Round(h * KeySize), bw = KeyWidth("START", bh);
                    var badge = new Rect(Mathf.Round(r.x + gap), Mathf.Round(r.center.y - bh / 2), bw, bh);
                    text.fontSize = Mathf.RoundToInt(key * 0.42f);
                    GUI.Label(Rect.MinMaxRect(badge.xMax, r.y, r.xMax, r.yMax), NamePad.Actions[i], text);
                    LegendKey("START", badge, 1f);
                }
                string b = i == 0 ? "Y" : i == 2 ? "X" : null;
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
