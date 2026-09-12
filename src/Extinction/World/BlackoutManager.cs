using System;
using System.Drawing;
using Extinction.Core;
using Extinction.Debug;
using GTA;
using GTA.Native;
using GTA.UI;

public static class BlackoutManager
{
    private static bool _enabled;

    public static bool IsEnabled => _enabled;

    public static void SetEnabled(bool enabled)
    {
        _enabled = enabled;
        Apply();
    }

    public static void Toggle()
    {
        SetEnabled(!_enabled);
    }

    public static void Apply()
    {
        // Single source of truth for the mapping (see BlackoutPolicy):
        // blackout ON -> city native true (city dark, per R* docs where
        // true turns off all artificial lights) + vehicle native false
        // (vehicles ignore the blackout, so headlights and sirens work
        // normally). OFF restores both. The vehicle call uses the official
        // enum member Hash.SET_ARTIFICIAL_VEHICLE_LIGHTS_STATE
        // (= 0xE2B187C0939B3D32, present in SHVDN 3.6.0); each native gets
        // its own guarded call so one can never block the other.
        // Called once per toggle/load/shutdown, never per-frame.
        try
        {
            Function.Call(
                Hash.SET_ARTIFICIAL_LIGHTS_STATE,
                BlackoutPolicy.ToNativeState(_enabled)
            );
        }
        catch { }
        try
        {
            Function.Call(
                Hash.SET_ARTIFICIAL_VEHICLE_LIGHTS_STATE,
                BlackoutPolicy.ToVehicleState(_enabled)
            );
        }
        catch { }
    }

    public static void Disable()
    {
        _enabled = false;

        // Restore: city lit + vehicles back to following global state
        // (same values as blackout OFF).
        try
        {
            Function.Call(
                Hash.SET_ARTIFICIAL_LIGHTS_STATE,
                BlackoutPolicy.ToNativeState(false)
            );
        }
        catch { }
        try
        {
            Function.Call(
                Hash.SET_ARTIFICIAL_VEHICLE_LIGHTS_STATE,
                BlackoutPolicy.ToVehicleState(false)
            );
        }
        catch { }
    }
}