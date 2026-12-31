// Copyright (C) 2026 FadedAtlas
// SPDX-License-Identifier: LGPL-2.1-or-later

using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace BHLGamepad
{
    [Flags]
    public enum Btn : ushort
    {
        None = 0, Up = 1, Down = 2, Left = 4, Right = 8, Start = 0x10, Back = 0x20,
        L3 = 0x40, R3 = 0x80, LB = 0x100, RB = 0x200, A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PadState
    {
        public uint Packet;
        public ushort Buttons;
        public byte LT, RT;
        public short LX, LY, RX, RY;
    }

    /// <summary>Reads the first connected controller through whichever XInput DLL exists.</summary>
    public static class XInput
    {
        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")] static extern uint Get14(uint i, out PadState s);
        [DllImport("xinput1_3.dll", EntryPoint = "XInputGetState")] static extern uint Get13(uint i, out PadState s);
        [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")] static extern uint Get91(uint i, out PadState s);

        static int api;          // 0..2 = candidate DLL, 3 = none usable
        static int slot = -1;
        static float nextScan;   // empty slots are slow to query, so only rescan now and then

        static uint Get(uint i, out PadState s)
        {
            while (api < 3)
            {
                try
                {
                    if (api == 0) return Get14(i, out s);
                    if (api == 1) return Get13(i, out s);
                    return Get91(i, out s);
                }
                catch (DllNotFoundException) { api++; }
                catch (EntryPointNotFoundException) { api++; }
            }
            s = default(PadState);
            return 1167; // ERROR_DEVICE_NOT_CONNECTED
        }

        public static bool Read(out PadState s)
        {
            if (slot >= 0)
            {
                if (Get((uint)slot, out s) == 0) return true;
                Plugin.Log.LogInfo("Controller " + slot + " disconnected");
                slot = -1;
            }
            s = default(PadState);
            if (Time.unscaledTime < nextScan) return false;
            nextScan = Time.unscaledTime + 2f;
            for (uint i = 0; i < 4; i++)
                if (Get(i, out s) == 0)
                {
                    slot = (int)i;
                    Plugin.Log.LogInfo("Controller connected in XInput slot " + i);
                    return true;
                }
            return false;
        }
    }
}
