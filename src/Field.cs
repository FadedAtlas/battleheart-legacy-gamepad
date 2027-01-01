// Copyright (C) 2026 FadedAtlas
// SPDX-License-Identifier: LGPL-2.1-or-later

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace BHLGamepad
{
    /// <summary>Direct movement and targeting while walking around.</summary>
    public static class Field
    {
        public static bool WantSelect, WantCycle, WantClear;
        public static Target Candidate;
        /// <summary>Whether RT has an enemy to go to.</summary>
        public static bool CanCycle;
        static bool moving, mapMoving;
        static MotherBrain_Ground movingIn;

        // Runs right before the game's own PlayerInput, so only when the game accepts input.
        public static void BeforePlayerInput(MotherBrain_Ground __instance)
        {
            var g = __instance;
            Pad.Poll();
            if (movingIn != g) { moving = false; movingIn = g; }
            if (!Pad.Using || Pad.Context != Ctx.Field) { Candidate = null; CanCycle = false; StopMoving(g); return; }

            Move(g);
            Candidate = Pick(g, false);
            var next = Pick(g, true);
            CanCycle = next;
            if (WantClear) Clear(g);
            else if (WantCycle) { if (next) Select(g, next); }
            else if (WantSelect)
            {
                // With nothing else in view, A goes back to the current foe even if it is off screen.
                var t = Candidate ? Candidate : g.playerTarget;
                if (t && (t == Candidate || !Attackable(g, t) || g.validTarget(t))) Select(g, t);
            }
        }

        static Vector3 WorldDir(MotherBrain_Ground g, Vector2 stick)
        {
            var cam = g.cameraLens.transform;
            var f = cam.forward; f.y = 0f;
            if (f.sqrMagnitude < 0.01f) { f = cam.up; f.y = 0f; }
            f.Normalize();
            return (f * stick.y + Vector3.Cross(Vector3.up, f) * stick.x).normalized;
        }

        static void Move(MotherBrain_Ground g)
        {
            if (Pad.Left == Vector2.zero || g.movementLocked || !g.playerAgent.enabled
                || g.playerState == CharacterState.special || g.playerState == CharacterState.opening)
            {
                StopMoving(g);
                return;
            }
            var pos = g.playerTransform.position;
            var dir = WorldDir(g, Pad.Left);
            var dest = pos + dir * 4f;
            NavMeshHit hit;
            if (g.playerAgent.Raycast(dest, out hit))
            {
                // Slide along walls instead of stopping dead against them.
                var rest = dest - hit.position; rest.y = 0f;
                var n = hit.normal; n.y = 0f;
                var slide = rest - n.normalized * Vector3.Dot(rest, n.normalized);
                dest = hit.position + slide;
                NavMeshHit near;
                if (NavMesh.SamplePosition(dest, out near, 2f, g.playerAgent.areaMask)) dest = near.position;
            }
            moving = true;
            // The game's own hold-to-run flag; it also keeps auto-pursuit from fighting the stick.
            g.DB.sustainedMovement = true;
            g.movementCommandInProgress = true;
            g.reticleFade = true;
            if (!g.playerTarget) g.lookAt = lookAtType.ahead;
            g.playerAgent.SetDestination(dest);
        }

        static void StopMoving(MotherBrain_Ground g)
        {
            if (!moving) return;
            moving = false;
            g.DB.sustainedMovement = false;
            // The game only fades its run arrow on release while that flag is still set.
            g.arrowReticleFade = true;
            if (g.playerAgent.enabled && !g.autoPilot && !g.movementLocked && g.playerState != CharacterState.special)
                g.playerAgent.SetDestination(g.playerTransform.position);
        }

        public static bool Attackable(MotherBrain_Ground g, Target t) { return t.hostile || g.crazyMode; }

        static Target Pick(MotherBrain_Ground g, bool cycle)
        {
            if (g.targetArray == null) return null;
            var pos = g.playerTransform.position;
            var dir = Pad.Left != Vector2.zero ? WorldDir(g, Pad.Left) : g.playerTransform.forward;
            float curDist = cycle && g.playerTarget ? Vector3.Distance(pos, g.playerTarget.myTransform.position) : -1f;
            Target best = null, first = null;
            float bestScore = float.MaxValue, firstScore = float.MaxValue;
            foreach (var t in g.targetArray)
            {
                if (!t || !t.myTransform || !t.gameObject.activeInHierarchy || t.hidden || t.pet) continue;
                if ((g.inputTargetMask.value & (1 << t.gameObject.layer)) == 0) continue;
                bool foe = Attackable(g, t);
                if (foe ? !g.validTarget(t) : (cycle || t.myState == TargetState.waiting || t.myState == TargetState.dead || (t.container && t.opened))) continue;
                var to = t.myTransform.position - pos;
                float dist = to.magnitude;
                if (dist > (foe ? 35f : 16f)) continue;
                var s = g.cameraLens.WorldToViewportPoint(t.myTransform.position);
                if (s.z <= 0 || s.x < 0 || s.x > 1 || s.y < 0 || s.y > 1) continue;
                if (cycle)
                {
                    // Next foe outward from the current one, wrapping round to the nearest.
                    if (t == g.playerTarget) continue;
                    if (dist < firstScore) { firstScore = dist; first = t; }
                    if (dist > curDist && dist < bestScore) { bestScore = dist; best = t; }
                }
                else
                {
                    to.y = 0f;
                    float score = dist * (1f + Vector3.Angle(dir, to) / 60f);
                    if (score < bestScore) { bestScore = score; best = t; }
                }
            }
            return best ? best : first;
        }

        /// <summary>Same steps the game takes when a target is clicked.</summary>
        static void Select(MotherBrain_Ground g, Target t)
        {
            if (Priv.Get<bool>(g, "lockTargetSwitching")) return;
            bool changed = t != g.playerTarget;
            if (changed) { g.crazyMode = false; g.movementLocked = false; }
            bool foe = Attackable(g, t);
            g.PlaySound(g.globalAudioClips[13], 0.6f, 1f);
            if (g.playerState == CharacterState.idle && changed && foe)
                g.playerAnimation.Play(Priv.Get<string>(g, "idle2CombatAnim"));
            if (foe) t.acquireHealthBar();
            Priv.Set(g, "tempTarget", t);
            g.playerTarget = t;
            g.checkLOS();
            t.lightUp();
            g.lookAt = lookAtType.myTarget;
            if (!foe) Priv.Set(g, "lookSpeed", 7f);
            g.attackReticleAnim.Play("start");
            g.attackReticleRend.enabled = true;

            // Pressing A again on the same target walks over to it.
            if (!changed && !moving && CanWalkTo(g, t))
            {
                g.movementCommandInProgress = true;
                g.reticleFade = true;   // the clicked spot is no longer where we are going
                g.playerAgent.SetDestination(t.myTransform.position);
            }
        }

        static bool CanWalkTo(MotherBrain_Ground g, Target t)
        {
            return !g.movementLocked && g.playerAgent.enabled && g.playerState != CharacterState.special
                && (!Attackable(g, t) || Vector3.Distance(g.playerTransform.position, t.myTransform.position) > g.DB.attackRange);
        }

        /// <summary>Whether A would walk over to the current target.</summary>
        public static bool CanApproach(MotherBrain_Ground g)
        {
            var t = g.playerTarget;
            return t && (!Candidate || Candidate == t) && (Candidate || !Attackable(g, t) || g.validTarget(t)) && CanWalkTo(g, t);
        }

        // The right-click branch of PlayerInput, but also allowed while attacking: standing next to a foe the
        // character is always in that state. The game's attack loop cancels the swing once the target is gone.
        static void Clear(MotherBrain_Ground g)
        {
            if (g.playerState != CharacterState.idle && g.playerState != CharacterState.moving && g.playerState != CharacterState.attacking) return;
            g.playerTarget = null;
            g.movementLocked = false;
            Priv.Set(g, "lookSpeed", 7f);
            g.lookAt = lookAtType.ahead;
        }

        /// <summary>Slot A should trigger for the selected NPC or chest, or -1 when A should select instead.</summary>
        public static int FriendlyAction(MotherBrain_Ground g)
        {
            if (g.actionBarState != ActionBarState.friendly || !g.playerTarget) return -1;
            if (Candidate && Candidate != g.playerTarget) return -1;
            for (int i = 0; i < g.friendlyFunctions.Length && i < g.redBorders.Length; i++)
            {
                var f = g.friendlyFunctions[i];
                if (g.redBorders[i].localPosition.y != 0f && f != FriendlyFunction.thievery && f != FriendlyFunction.attack && f != FriendlyFunction.empty)
                    return i;
            }
            return -1;
        }

        public static void MoveOnMap(MotherBrain_Map m, Vector2 stick)
        {
            if (!m.playerAgent || !m.playerAgent.enabled) return;
            if (stick == Vector2.zero)
            {
                if (mapMoving) m.playerAgent.SetDestination(m.playerTransform.position);
                mapMoving = false;
                return;
            }
            // Aim at a point a little ahead of the player on screen, as if it had been clicked.
            var p = (Vector2)m.cameraLens.WorldToScreenPoint(m.playerTransform.position) + stick.normalized * Screen.height * 0.12f;
            RaycastHit hit;
            if (!Physics.Raycast(m.cameraLens.ScreenPointToRay(p), out hit, 2000f, m.inputPlaneMask)) return;
            mapMoving = true;
            m.playerAgent.SetDestination(hit.point);
        }
    }
}
