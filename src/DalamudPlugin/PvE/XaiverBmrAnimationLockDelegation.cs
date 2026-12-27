using System;
using System.Linq;
using System.Threading;
using Dalamud.Bindings.ImGui;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Delegates the experimental option to exactly one verified BMR provider's existing native hook.
/// Uses only documented owner-scoped temporary configuration IPC; never writes game memory itself.</summary>
internal sealed class XaiverBmrAnimationLockDelegation(IDalamudPluginInterface pi) : IDisposable
{
    private readonly XaiverBmrAnimationLockLease lease = new();
    private int userRequest;
    private long nextProbe;
    private string status = "尚未核對 BMR／Xaiver B.M.R；本次試驗預設關閉。";
    private string? leaseProvider;
    private bool lastPveContext;
    private readonly record struct Capability(bool Ready, bool? Enabled, int Delay, string Detail, string? Provider = null);

    private bool CompetingPlugin()
    {
        try
        {
            return pi.InstalledPlugins.Any(p => p.IsLoaded &&
                (XaiverBmrAnimationLockLease.IsCompetingName(p.InternalName) ||
                 XaiverBmrAnimationLockLease.IsCompetingName(p.Name)));
        }
        catch { return true; }
    }

    private Capability Probe(string? expected = null)
    {
        try
        {
            var provider = XaiverBossModRoute.Resolve(pi);
            if (provider is null || (expected is not null && provider != expected))
                return new(false, null, 0, "未能確認唯一且相同的 BMR 來源；未啟用。");
            var get = pi.GetIpcSubscriber<string, string?>(XaiverBossModRoute.Name(provider, "BossMod.Config.Get"));
            var set = pi.GetIpcSubscriber<string, string, string, bool>(XaiverBossModRoute.Name(provider, "BossMod.Config.SetTemporary"));
            var clear = pi.GetIpcSubscriber<string, int>(XaiverBossModRoute.Name(provider, "BossMod.Config.ClearTemporary"));
            if (!get.HasFunction || !set.HasFunction || !clear.HasFunction)
                return new(false, null, 0, "BMR 版本尚未提供必要的獨立暫存介面；未啟用。");
            if (!bool.TryParse(get.InvokeFunc(XaiverBmrAnimationLockLease.EnabledPath), out var effective))
                return new(false, null, 0, "BMR 未提供可驗證的有效設定值；未啟用。");
            if (CompetingPlugin())
                return new(false, effective, 0, "偵測到其他動畫鎖補償工具或無法確認插件清單；未提出請求。");
            if (!bool.TryParse(get.InvokeFunc(XaiverBmrAnimationLockLease.ConflictProtectionPath), out var protection) || !protection)
                return new(false, effective, 0, "BMR 的衝突保護未確認開啟；未提出請求。");
            if (!XaiverBmrAnimationLockLease.ValidDelay(get.InvokeFunc(XaiverBmrAnimationLockLease.DelayPath), out var delay))
                return new(false, effective, 0, "BMR 的保留延遲值未確認有效；未提出請求。");
            if (XaiverBossModRoute.Resolve(pi) != provider)
                return new(false, effective, 0, "BMR 來源在檢查期間變更；未啟用。");
            var label = provider == XaiverBossModRoute.Fork ? "Xaiver B.M.R" : "原版 BMR";
            return new(true, effective, delay, effective
                ? $"{label} 已自行啟用（保留延遲上限 {delay} ms）；Xaiver 不另外補償。"
                : $"{label} 已就緒（目前關閉，保留延遲上限 {delay} ms）。", provider);
        }
        catch { return new(false, null, 0, "暫時讀不到 BMR；未啟用。"); }
    }

    private bool? ReadReadyEffective()
    {
        if (leaseProvider is null) return null;
        var capability = Probe(leaseProvider);
        return capability.Ready ? capability.Enabled : null;
    }

    private int ClearOwn(string owner)
    {
        // Never issue new commands through an ambiguous or replaced provider.
        // A confirmed unload discards the provider's in-memory temporary stack.
        if (leaseProvider is not { } provider) return -1;
        if (XaiverBossModRoute.Loaded(pi, provider) == false) return 0;
        if (XaiverBossModRoute.Resolve(pi) != provider) return -1;
        var clear = pi.GetIpcSubscriber<string, int>(XaiverBossModRoute.Name(provider, "BossMod.Config.ClearTemporary"));
        if (!clear.HasFunction) return -1;
        return clear.InvokeFunc(owner);
    }

    private bool SetOwn(string owner)
    {
        if (leaseProvider is not { } provider || ReadReadyEffective() != false ||
            XaiverBossModRoute.Resolve(pi) != provider) return false;
        var set = pi.GetIpcSubscriber<string, string, string, bool>(XaiverBossModRoute.Name(provider, "BossMod.Config.SetTemporary"));
        return set.HasFunction && set.InvokeFunc(owner, XaiverBmrAnimationLockLease.EnabledPath, "true");
    }

    private bool StopOwn(string detail)
    {
        var released = lease.Release(ClearOwn);
        if (released && !lease.Pending) leaseProvider = null;
        status = released ? detail :
            "本次暫存請求尚未確認清除；不會再次啟用。若無法清除，請重新載入原 BMR 來源。";
        return released;
    }

    // Framework thread: explicit click is the only way to acquire; polling never writes true.
    internal void Tick(long now, bool pveContext)
    {
        lastPveContext = pveContext;
        var request = Interlocked.Exchange(ref userRequest, 0);
        if (request < 0)
        {
            StopOwn("已關閉 Xaiver 本次請求；BMR 的原有設定不變。");
            nextProbe = now + 750;
            return;
        }
        if (lease.Pending && !lease.Active)
        {
            if (now >= nextProbe)
            {
                StopOwn("本次暫存請求已清除；須重新手動啟用。");
                nextProbe = now + 750;
            }
            return;
        }
        if (!pveContext)
        {
            if (lease.Pending) StopOwn("已離開可用 PvE 狀態；本次試驗關閉。");
            else if (request > 0 || now >= nextProbe) status = "目前不是可用 PvE 狀態；未啟用。";
            nextProbe = now + 750;
            return;
        }
        if (request > 0 && !lease.Pending)
        {
            var capability = Probe();
            if (!capability.Ready || capability.Enabled != false)
            {
                // External true is only observed, never written or claimed.
                status = capability.Detail;
            }
            else
            {
                leaseProvider = capability.Provider;
                if (leaseProvider is not null && lease.Acquire(ReadReadyEffective, SetOwn, ClearOwn))
                    status = $"本次已提出 BMR 暫存請求（有效：開啟，保留延遲上限 {capability.Delay} ms）。";
                else
                    status = lease.Pending ? "暫存請求結果不確定，等待清除；不會重新啟用。" :
                        "BMR 未接受或未確認暫存請求；本次試驗未啟用。";
                if (!lease.Pending) leaseProvider = null;
            }
            nextProbe = now + 750;
            return;
        }
        if (now < nextProbe) return;
        nextProbe = now + 750;
        var current = Probe(lease.Active ? leaseProvider : null);
        if (lease.Active)
        {
            if (!current.Ready || current.Enabled != true)
            {
                StopOwn("BMR 來源或設定已改變或保護條件失效；本次試驗關閉，須重新手動啟用。");
                return;
            }
            status = $"曾提出本次 BMR 暫存請求；原 BMR 有效值：開啟（保留延遲上限 {current.Delay} ms），不宣稱獨占所有權。";
        }
        else status = current.Detail;
    }

    internal void Draw()
    {
        var checkedNow = lease.Active || Volatile.Read(ref userRequest) > 0;
        var cleanupPending = lease.Pending && !lease.Active;
        ImGui.BeginDisabled(cleanupPending);
        if (ImGui.Checkbox("即發技能網路延遲補償（試驗性、BMR／Xaiver B.M.R）", ref checkedNow))
            Interlocked.Exchange(ref userRequest, checkedNow ? 1 : -1);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("請先停用 NoClippy、XivAlexander 與其他補償工具。只委託已核對的 BMR 來源，不另行掛鉤；本次暫存無法清除時須重載原 BMR 來源。");
        ImGui.TextWrapped("僅於本次啟動手動開啟，委託已核對的 BMR 已有的即發技能補償；不改原生冷卻、技能優先順序或基準動畫鎖，不另掛鉤，也不寫 BMR 永久設定。");
        ImGui.TextWrapped("先確認未同時使用 NoClippy、XivAlexander 或其他動畫鎖補償。無法完整辨識外部工具；BMR 衝突保護須開啟。BMR 若已自行開啟，Xaiver 僅顯示狀態。");
        if (!lastPveContext) ImGui.TextDisabled("目前不可用：須在正常 PvE 狀態中操作。");
        ImGui.TextWrapped(status);
    }

    public void Dispose()
    {
        Interlocked.Exchange(ref userRequest, 0);
        if (!StopOwn("已關閉本次試驗。"))
            Plugin.Log.Warning("Xaiver：無法確認 BMR 動畫鎖暫存請求已清除；請重載原 BMR 來源。");
    }
}
