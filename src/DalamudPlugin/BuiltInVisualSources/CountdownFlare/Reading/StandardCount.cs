using System;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace CountdownFlare.Reading;

/// <summary>
/// ゲーム標準のカウントの数字を隠す。隠してよいのは、自分のカウントを描けている間だけ。
/// 描けなくなったら、隠した数字を元に戻す。
/// </summary>
internal sealed unsafe class StandardCount : IDisposable
{
    private const string Name = "ScreenInfo_CountDown";

    /// <summary>最後に描けてから、これより長く空いたら、描けていないとみなす。</summary>
    private const double CoverMs = 250;

    private readonly IAddonLifecycle lifecycle;
    private readonly IGameGui gui;
    private readonly IPluginLog log;
    private readonly Func<double> now;
    private readonly Func<bool>? stillMatches;
    private double coveredMs = double.NegativeInfinity;

    /// <summary>自分が隠した部品。</summary>
    private nint hidden;

    public StandardCount(IAddonLifecycle lifecycle, IGameGui gui, IPluginLog log, Func<double> now, Func<bool>? stillMatches = null)
    {
        (this.lifecycle, this.gui, this.log, this.now, this.stillMatches) = (lifecycle, gui, log, now, stillMatches);
        lifecycle.RegisterListener(AddonEvent.PostSetup, Name, OnAppear);
        lifecycle.RegisterListener(AddonEvent.PostShow, Name, OnAppear);
        lifecycle.RegisterListener(AddonEvent.PreDraw, Name, OnAppear);
        lifecycle.RegisterListener(AddonEvent.PreFinalize, Name, OnGone);
    }

    /// <summary>今までに隠した回数。記録に残す。</summary>
    public int Count { get; private set; }

    /// <summary>自分のカウントを描けたので、標準の数字を隠してよい。描くたびに呼ぶ。</summary>
    public void Covered() => coveredMs = now();

    /// <summary>描けていないのに隠したままなら、元に戻す。毎フレーム呼ぶ。</summary>
    public void Check()
    {
        if (hidden != 0 && !Covering) Release();
    }

    public void Release() { coveredMs=double.NegativeInfinity; Restore(); }

    public void Dispose()
    {
        lifecycle.UnregisterListener(OnAppear);
        lifecycle.UnregisterListener(OnGone);
        Restore();
    }

    private bool Covering
    {
        get
        {
            if(now() - coveredMs > CoverMs)return false;
            try{return stillMatches?.Invoke() ?? true;}
            catch(Exception ex){log.Error(ex,"Could not verify countdown coverage");return false;}
        }
    }

    private void OnAppear(AddonEvent type, AddonArgs args)
    {
        try
        {
            if (!Covering) { Release(); return; }
            // A lifecycle callback may be queued for a previous same-name
            // addon. Never apply a current countdown receipt to that address.
            if (args.Addon.Address == 0 || gui.GetAddonByName(Name).Address != args.Addon.Address) return;
            var addon = (AtkUnitBase*)args.Addon.Address;
            if (addon == null || !addon->IsVisible) return;
            addon->IsVisible = false;
            hidden = args.Addon.Address;
            Count++;
        }
        catch (Exception ex)
        {
            log.Error(ex, "Could not hide the standard countdown");
        }
    }

    private void OnGone(AddonEvent type, AddonArgs args)
    {
        if (args.Addon.Address == hidden) hidden = 0;
    }

    private void Restore()
    {
        var mine = hidden;
        hidden = 0;

        // 番地が今も同じ部品を指しているときだけ触る。
        if (mine == 0 || gui.GetAddonByName(Name).Address != mine) return;
        ((AtkUnitBase*)mine)->IsVisible = true;
    }
}