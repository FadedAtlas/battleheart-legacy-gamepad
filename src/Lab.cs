// Copyright (C) 2026 FadedAtlas
// SPDX-License-Identifier: LGPL-2.1-or-later

#if LAB
using System;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BHLGamepad
{
    /// <summary>Test build only: scripted pad input from a file, screenshots, and no Steam connection.</summary>
    static class Lab
    {
        static readonly string Dir = Environment.GetEnvironmentVariable("BHL_LAB");
        static PadState s;
        static bool ready;
        static uint lastPacket = 99999;

        public static void Apply(Harmony h)
        {
            Application.runInBackground = true;
            var api = AccessTools.TypeByName("Steamworks.SteamAPI");
            foreach (var n in new[] { "RestartAppIfNecessary", "Init" })
                h.Patch(AccessTools.Method(api, n), prefix: new HarmonyMethod(typeof(Lab), "No"));
        }
        static bool No(ref bool __result) { __result = false; return false; }

        public static bool Read(out PadState o)
        {
            string f = Path.Combine(Dir, "cmd");
            try { if (File.Exists(f)) { var l = File.ReadAllLines(f); File.Delete(f); foreach (var c in l) Run(c.Split(' ')); File.WriteAllText(Path.Combine(Dir, "ack"), "ok"); } }
            catch (Exception e) { Plugin.Log.LogError(e); }
            if (Environment.GetEnvironmentVariable("BHL_REALPAD") == "1")
            {
                bool ok = XInput.Read(out o);
                if (o.Packet != lastPacket) { lastPacket = o.Packet; Plugin.Log.LogInfo("xinput ok=" + ok + " buttons=" + (Btn)o.Buttons + " lx=" + o.LX + " ly=" + o.LY + " lt=" + o.LT + " focused=" + Application.isFocused); }
                return ok;
            }
            o = s;
            return ready;
        }

        static short Ax(string v) { return (short)(float.Parse(v) * 32767); }

        static void Run(string[] a)
        {
            if (a[0] == "pad")   // pad BUTTONS lx ly rx ry lt rt
            {
                ready = true;
                s.Buttons = (ushort)(Btn)Enum.Parse(typeof(Btn), a[1]);
                s.LX = Ax(a[2]); s.LY = Ax(a[3]); s.RX = Ax(a[4]); s.RY = Ax(a[5]);
                s.LT = byte.Parse(a[6]); s.RT = byte.Parse(a[7]);
            }
            else if (a[0] == "load") { var db = UnityEngine.Object.FindObjectOfType<Database>(); db.levelToLoad = a[1]; SceneManager.LoadScene("middleman"); }
            else if (a[0] == "xp") { var g = Pad.Ground; for (int i = 0; i < int.Parse(a[1]); i++) g.gainXP((int)g.DB.nextLevel); }
            else if (a[0] == "shop") { Pad.Ground.inventoryBrain.activeMerchant = 0; foreach (var t in Pad.Ground.targetArray) if (t) { t.myMerchant = 0; Pad.Ground.playerTarget = t; break; } Pad.Ground.openMerchant(); }
            else if (a[0] == "train") { var u = Pad.Ground.merchantUI; u.activeUI = 0; u.activeTrainer = 0; Pad.Ground.merchantActive = true; Pad.Ground.showActionBar = false; u.show(); }
            else if (a[0] == "dialogs")
            {
                var w = new System.Text.StringBuilder();
                var ds = Pad.Ground.DB.dialog.dialog;
                for (int d = 0; d < ds.Length; d++)
                    for (int e = 0; e < ds[d].exchanges.Length; e++)
                    {
                        w.Append(d + "/" + e + " " + ds[d].dialogName + ":");
                        foreach (var r in ds[d].exchanges[e].responses) w.Append(" " + r.icon + (r.speech == "" ? "(silent)" : "") + (r.questRequirements.Length + r.questHide.Length > 0 || r.goldRequirement > 0 ? "*" : ""));
                        w.Append("\n");
                    }
                File.WriteAllText(Path.Combine(Dir, "dialogs"), w.ToString());
            }
            else if (a[0] == "skills")
            {
                var db = UnityEngine.Object.FindObjectOfType<Database>();
                db.skillCount = 8;
                for (int i = 0; i < 8; i++) { int k = i < 6 ? i : i + 1; db.equippedSkills[i] = (SkillName)k; db.skills[k].currentRank = Mathf.Max(0, db.skills[k].currentRank); }
                if (Pad.Ground) { Pad.Ground.showActionBar = true; Pad.Ground.ShowActionBar(); }
            }
            else if (a[0] == "friend")   // stand next to the n-th talker, merchant or chest
            {
                int n = int.Parse(a[1]); var g = Pad.Ground;
                foreach (var t in g.targetArray)
                    if (t && t.gameObject.activeInHierarchy && !t.hostile && !t.hidden && !t.pet && t.myState != TargetState.waiting && t.myState != TargetState.dead && n-- == 0)
                    {
                        UnityEngine.AI.NavMeshHit h;
                        if (UnityEngine.AI.NavMesh.SamplePosition(t.myTransform.position + Vector3.back * 4f, out h, 8f, g.playerAgent.areaMask)) g.playerAgent.Warp(h.position);
                    }
            }
            else if (a[0] == "twin")   // a second copy of the current enemy, a few steps away
            {
                var g = Pad.Ground; var t = g.playerTarget;
                var copy = (Target)UnityEngine.Object.Instantiate(t, t.transform.position + Vector3.forward * 4f, t.transform.rotation);
                copy.name = "Twin";
                var list = new System.Collections.Generic.List<Target>(g.targetArray); list.Add(copy); g.targetArray = list.ToArray();
            }
            else if (a[0] == "heal") { foreach (var t in Pad.Ground.targetArray) if (t && t.hostile && t.health > 0f) t.health = float.Parse(a[1]); }
            else if (a[0] == "shot") ScreenCapture.CaptureScreenshot(a[1]);
            else if (a[0] == "dump")
            {
                var g = Pad.Ground;
                string t = "scene=" + SceneManager.GetActiveScene().name + " ctx=" + Pad.Context + " using=" + Pad.Using + " cursor=" + Pad.Cursor + " on=" + Pad.CursorOn + " picker=" + NamePad.On + " key=" + NamePad.Row + "/" + NamePad.Col + " up=" + NamePad.Upper + " name=[" + NamePad.Text + "]";
                t += " legend=["; foreach (var l in Legend.Lines) t += string.Join("/", l.Keys) + ":" + l.Label + (l.Dim ? "(dim)" : "") + "; "; t += "]";
                var fi = UnityEngine.Object.FindObjectOfType<MotherBrain_FileIO>();
                Vector2 nb; if (fi) t += " page=" + Priv.Get<int>(fi, "currentPage") + " label=[" + fi.PCNameText.text + "] box=" + (Pad.NameBox(out nb) ? nb.ToString() : "-") + " saved=[" + Priv.Get<Database>(fi, "DB").playerName + "] slots=" + fi.totalSaveSlots;
                if (g && Pad.Context == Ctx.Talk && g.playerTarget && g.actionBarState == ActionBarState.talk)
                {
                    var r = g.DB.dialog.dialog[g.playerTarget.myDialog].exchanges[g.playerTarget.currentExchange].responses;
                    t += " talk=" + g.playerTarget.myDialog + "/" + g.playerTarget.currentExchange + " replies=";
                    for (int i = 0; i < g.dialogFunctions.Length; i++) t += (i > 0 ? "," : "") + g.dialogFunctions[i] + (g.redBorders[i].localPosition.y != 0f ? "+" : "-") + (i < r.Length ? r[i].icon + (r[i].speech == "" ? "(silent)" : "") : "");
                }
                if (g) t += " state=" + g.playerState + " bar=" + g.actionBarState + " pos=" + g.playerTransform.position + " target=" + (g.playerTarget ? g.playerTarget.name + "/" + g.playerTarget.health : "-") + " cand=" + (Field.Candidate ? Field.Candidate.name : "-") + " hp=" + g.DB.health + " lit=" + g.litDialogChoice + " paused=" + g.paused + " pts=" + g.DB.pointsToSpend + " lvl=" + g.DB.LVL + " str=" + g.DB.STR + " gold=" + g.DB.gold
                    + " arrow=" + g.arrowReticleRend.enabled + " afade=" + g.arrowReticleFade + " apos=" + g.arrowReticle.position + " simple=" + g.simpleReticleRend.enabled + " fade=" + g.reticleFade + " ret=" + g.movementReticleRend.enabled + " retpos=" + g.movementReticle.position + " dest=" + g.playerAgent.destination + " agent=" + g.playerAgent.enabled + " locked=" + g.movementLocked + " cmd=" + g.movementCommandInProgress + " sust=" + g.DB.sustainedMovement + " atk=" + g.currentAttack + " range=" + g.DB.attackRange + " pursuit=" + g.DB.automaticPursuit + " cheat=" + g.DB.cheatMode;
                var m = UnityEngine.Object.FindObjectOfType<MotherBrain_Map>();
                if (m && m.playerTransform) t += " mode=" + m.controlMode + " mappos=" + m.playerTransform.position + " corner=" + m.showCornerMenu;
                File.WriteAllText(Path.Combine(Dir, "dump"), t);
            }
        }
    }
}
#endif
