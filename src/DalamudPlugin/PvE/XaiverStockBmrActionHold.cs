using System;
using System.Linq;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;

namespace Xaiver.Dalamud;

/// <summary>Read-only original BMR pre-activation Pyretic veto. No writes,
/// active cast cancellation, movement arbitration or action submission.</summary>
internal sealed class XaiverStockBmrActionHold(IDalamudPluginInterface pi)
{
    internal readonly record struct Scope(ulong Actor, uint Territory, uint Duty);
    private sealed class ReadRoute(IDalamudPluginInterface pi, string prefix)
    {
        internal readonly ICallGateSubscriber<bool> Active = pi.GetIpcSubscriber<bool>(prefix + "HasActiveModule");
        internal readonly ICallGateSubscriber<string?> ModuleName = pi.GetIpcSubscriber<string?>(prefix + "ActiveModuleName");
        internal readonly ICallGateSubscriber<string?> ModuleType = pi.GetIpcSubscriber<string?>(prefix + "ActiveModuleType");
        internal readonly ICallGateSubscriber<int> Mode = pi.GetIpcSubscriber<int>(prefix + "Hints.SpecialModeType");
        internal readonly ICallGateSubscriber<float> Time = pi.GetIpcSubscriber<float>(prefix + "Hints.SpecialModeIn");
        internal readonly ICallGateSubscriber<ulong,uint,ulong,int> Exact = pi.GetIpcSubscriber<ulong,uint,ulong,int>(prefix + "Hints.GetExternalActionBlockReason");

        internal bool Any => Active.HasFunction || ModuleName.HasFunction || ModuleType.HasFunction || Mode.HasFunction || Time.HasFunction || Exact.HasFunction;
        internal bool Complete => Active.HasFunction && ModuleName.HasFunction && ModuleType.HasFunction && Mode.HasFunction && Time.HasFunction && !Exact.HasFunction;
    }

    private readonly ReadRoute legacy = new(pi, "BossMod.");
    private readonly ReadRoute modern = new(pi, "BossModReborn.");
    private readonly ICallGateSubscriber<(int,int)> version = pi.GetIpcSubscriber<(int,int)>("BossModReborn.ApiVersion");

    private ReadRoute? Select()
    {
        // Ambiguous prefix capability is not evidence. Never read a partial
        // modern sample with legacy fallback fields, or vice versa.
        if (XaiverBossModRoute.Resolve(pi) != XaiverBossModRoute.Original ||
            pi.InstalledPlugins.Any(p=>p.IsLoaded && string.Equals(p.InternalName,"BossMod",StringComparison.OrdinalIgnoreCase)))
            return null;
        if (version.HasFunction || modern.Any)
            return !legacy.Any && modern.Complete && version.HasFunction && version.InvokeFunc() == (1,0)
                ? modern : null;
        return legacy.Complete ? legacy : null;
    }

    internal bool ShouldHold(Func<Scope?> readScope, Func<long> now)
    {
        try
        {
            var started = now();
            if (started < 0 || readScope() is not { Actor: not 0 and not 0xE000_0000, Territory: not 0, Duty: not 0 } scope ||
                Select() is not { } route || !route.Active.InvokeFunc()) return false;
            var moduleName = route.ModuleName.InvokeFunc();
            var moduleType = route.ModuleType.InvokeFunc();
            if (string.IsNullOrWhiteSpace(moduleName) || string.IsNullOrWhiteSpace(moduleType)) return false;
            var firstMode = route.Mode.InvokeFunc();
            var firstTime = route.Time.InvokeFunc();
            var secondMode = route.Mode.InvokeFunc();
            var secondTime = route.Time.InvokeFunc();
            // BMR declares no attacks or casts at Pyretic activation. NoMovement
            // and Freezing do not have the same rule. Old public IPC lacks an end
            // marker, so an already-negative time is not guessed to remain active.
            if (firstMode != 1 || secondMode != firstMode ||
                !float.IsFinite(firstTime) || !float.IsFinite(secondTime) ||
                firstTime is < 0 or > 1 || secondTime is < 0 or > 1 ||
                Math.Abs(firstTime-secondTime)> .05f) return false;
            if (!route.Active.InvokeFunc() ||
                !string.Equals(moduleName,route.ModuleName.InvokeFunc(),StringComparison.Ordinal) ||
                !string.Equals(moduleType,route.ModuleType.InvokeFunc(),StringComparison.Ordinal) ||
                Select()!=route || readScope()!=scope) return false;
            var finished=now();
            return finished>=started && finished-started<=50;
        }
        catch { return false; }
    }
}
