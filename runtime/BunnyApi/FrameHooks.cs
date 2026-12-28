using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Graphics;
using Terraria.Graphics.Renderers;

namespace BunnyLoader.Interop;

public static class DesktopFrameHooks
{
    public delegate void orig_DoUpdate(Main self, GameTime time);
    public delegate void hook_DoUpdate(orig_DoUpdate orig, Main self, GameTime time);
    public delegate void orig_DrawPlayers(LegacyPlayerRenderer self, Camera camera, GameObject players);
    public delegate void hook_DrawPlayers(orig_DrawPlayers orig, LegacyPlayerRenderer self, Camera camera, GameObject players);

    private static hook_DoUpdate updates;
    private static hook_DrawPlayers draws;
    private static orig_DoUpdate updateChain;
    private static orig_DrawPlayers drawChain;

    // A desktop orig delegate belongs to the current detour invocation. Save
    // and restore it for nested frames, keeping ordinary frame dispatch allocation-free.
    [ThreadStatic] private static On_Main.orig_DoUpdate updateOriginal;
    [ThreadStatic] private static GameTime updatedTime;
    [ThreadStatic] private static On_LegacyPlayerRenderer.orig_DrawPlayers drawOriginal;

    public static event hook_DoUpdate DoUpdate
    {
        add { updates += value; RefreshUpdates(); }
        remove { updates -= value; RefreshUpdates(); }
    }

    public static event hook_DrawPlayers DrawPlayers
    {
        add { draws += value; RefreshDraws(); }
        remove { draws -= value; RefreshDraws(); }
    }

    internal static void Reset()
    {
        updates = null;
        draws = null;
        RefreshUpdates();
        RefreshDraws();
    }

    private static void RefreshUpdates()
    {
        if (updates == null) {
            if (updateChain != null) On_Main.DoUpdate -= DispatchUpdate;
            updateChain = null;
            return;
        }
        orig_DoUpdate chain = ForwardUpdate;
        foreach (hook_DoUpdate hook in updates.GetInvocationList()) {
            var next = chain;
            chain = (self, time) => hook(next, self, time);
        }
        bool attach = updateChain == null;
        updateChain = chain;
        if (attach) On_Main.DoUpdate += DispatchUpdate;
    }

    private static void RefreshDraws()
    {
        if (draws == null) {
            if (drawChain != null) On_LegacyPlayerRenderer.DrawPlayers -= DispatchDraw;
            drawChain = null;
            return;
        }
        orig_DrawPlayers chain = ForwardDraw;
        foreach (hook_DrawPlayers hook in draws.GetInvocationList()) {
            var next = chain;
            chain = (self, camera, players) => hook(next, self, camera, players);
        }
        bool attach = drawChain == null;
        drawChain = chain;
        if (attach) On_LegacyPlayerRenderer.DrawPlayers += DispatchDraw;
    }

    private static void DispatchUpdate(On_Main.orig_DoUpdate orig, Main self, ref GameTime time)
    {
        var previous = updateOriginal;
        var previousTime = updatedTime;
        updateOriginal = orig;
        updatedTime = time;
        try { updateChain(self, time); }
        finally {
            time = updatedTime;
            updatedTime = previousTime;
            updateOriginal = previous;
        }
    }

    private static void ForwardUpdate(Main self, GameTime time)
    {
        updatedTime = time;
        updateOriginal(self, ref updatedTime);
    }

    private static void DispatchDraw(On_LegacyPlayerRenderer.orig_DrawPlayers orig, LegacyPlayerRenderer self,
        Camera camera, IEnumerable<Player> players)
    {
        var previous = drawOriginal;
        drawOriginal = orig;
        try { drawChain(self, camera, new GameObject(players)); }
        finally { drawOriginal = previous; }
    }

    private static void ForwardDraw(LegacyPlayerRenderer self, Camera camera, GameObject players) =>
        drawOriginal(self, camera, (IEnumerable<Player>)players.ManagedValue);
}
