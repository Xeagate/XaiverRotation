using System.Collections.Generic;
using Dalamud.Bindings.ImGui;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Standalone simulation UI. No client-state reads or game action submission.</summary>
internal sealed class XaiverPvpPracticePanel
{
    private static readonly string[] ScenarioNames = ["爆發銜接", "承壓保命", "防禦窗口", "節奏干擾"];
    private readonly List<XaiverPvpPractice.Beat> history = new();
    private int jobIndex, scenario;
    private XaiverPvpPractice? session;
    private bool enabled;

    internal void SelectJob(uint jobRow)
    {
        var index = 0;
        foreach (var job in XaiverPvpCatalog.Jobs)
        {
            if (job.JobRow == jobRow)
            {
                if (jobIndex != index) Reset();
                jobIndex = index;
                return;
            }
            index++;
        }
    }

    internal void Draw()
    {
        ImGui.TextWrapped("實戰情境演練｜採用 PvP 技能樣本。無須進入 PvP；不讀取遊戲戰況、不送出技能。畫面上的回合與生命值是情境參數，不是遊戲數值。");
        if (ImGui.Checkbox("啟用 PvP 情境演練", ref enabled) && !enabled) Reset();
        if (!enabled) return;
        var jobs = XaiverPvpCatalog.Jobs;
        var job = jobs[jobIndex];
        if (ImGui.BeginCombo("模擬職業", $"{UiZhTw.Label(job.Code)}（{job.Code}）"))
        {
            try
            {
                for (var i = 0; i < jobs.Count; i++)
                    if (ImGui.Selectable($"{UiZhTw.Label(jobs[i].Code)}（{jobs[i].Code}）", i == jobIndex))
                    {
                        if (i != jobIndex) Reset();
                        jobIndex = i;
                    }
            }
            finally { ImGui.EndCombo(); }
        }
        if (ImGui.Combo("模擬情境", ref scenario, ScenarioNames, ScenarioNames.Length)) Reset();
        session ??= XaiverPracticeRouting.CreatePvp(jobs[jobIndex].JobRow, XaiverPracticeRules.Pvp, (XaiverPvpExercise)scenario);
        var run = session;
        ImGui.TextWrapped($"本情境連段：{run.DemoChainLength} 段。{run.Lesson}");
        if (ImGui.Button("重設")) { Reset(); return; }
        ImGui.SameLine();
        if (ImGui.Button("示範一步") && !run.Finished) Remember(run.StepDemo());
        ImGui.SameLine();
        if (ImGui.Button("示範到結束"))
            while (!run.Finished) Remember(run.StepDemo());

        ImGui.TextWrapped($"回合 {run.Time}/{XaiverPvpPractice.Duration} ｜ 生命 {run.Health}% ｜ 情境演練分數 {run.TargetScore}{(run.TargetGuarded ? " ｜ 防禦窗口中" : "")}{(run.Incoming ? " ｜ 即將受壓" : "")}{(run.TempoWindow ? " ｜ 干擾時機" : "")}");
        var state = run.State;
        ImGui.TextWrapped($"{run.JobMechanic.Resource} {state.Resource}/100 ｜ GCD 剩餘 {state.GcdRemaining} 回合 ｜ 插入 {state.Weaves}/{XaiverPvpPractice.MaxWeaves}");
        if (state.WindowRemaining > 0)
            ImGui.TextWrapped($"{run.JobMechanic.Window}：剩 {state.WindowRemaining} 回合");
        if (run.NextComboMove is { } nextCombo)
            ImGui.TextWrapped($"下一段：{DisplayName(nextCombo.Name)} ｜ 連段剩 {state.ComboRemaining} 回合");
        if (job.JobRow == 31)
            ImGui.TextWrapped(state.OverheatRemaining > 0
                ? $"過熱剩 {state.OverheatRemaining} 回合 ｜ 野火剩 {state.WildfireRemaining} 回合"
                : $"過熱充能 {state.ChargeStacks}/3");
        if (!run.Finished)
        {
            var suggestion = run.Suggest();
            ImGui.TextWrapped(suggestion is null ? $"示範建議：{run.WaitReason}" :
                $"示範建議：{DisplayName(suggestion.Move.Name)}｜{suggestion.Why}");
            ImGui.TextDisabled("手動演練：選一個動作，或等待下一回合。");
            foreach (var option in run.Options())
            {
                var kind = option.Move.Kind;
                if (!option.Available) ImGui.BeginDisabled();
                if (ImGui.Button($"{DisplayName(option.Move.Name)} [{SlotLabel(option.Move.Timing)}]##Practice{kind}"))
                    Remember(run.Play(kind));
                if (!option.Available) ImGui.EndDisabled();
                ImGui.SameLine();
                ImGui.TextWrapped(option.Why);
            }
            if (ImGui.Button("等待一回合")) Remember(run.Wait());
        }
        else ImGui.TextDisabled(run.Health == 0 ? "演練結束：模擬角色生命耗盡。" : "演練結束。可重設重比。");

        if (history.Count > 0 && ImGui.CollapsingHeader("演練紀錄", ImGuiTreeNodeFlags.DefaultOpen))
            for (var i = history.Count - 1; i >= 0; i--)
            {
                var beat = history[i];
                ImGui.TextWrapped($"#{beat.Time + 1} {beat.HealthBefore}%｜{(beat.Action is null ? "等待" : DisplayName(beat.Action))}｜{SlotLabel(beat.Timing)}｜{beat.Why}（資源 {beat.Before.Resource} → {beat.After.Resource}，+{beat.TargetPoints} 分）");
            }
    }

    private static string SlotLabel(XaiverPvpPractice.Slot? slot) => slot switch
    {
        XaiverPvpPractice.Slot.Gcd => "GCD",
        XaiverPvpPractice.Slot.Ogcd => "oGCD",
        XaiverPvpPractice.Slot.IndependentWeaponskill => "獨立冷卻戰技",
        _ => "無動作"
    };

    private static string DisplayName(string action) => UiZhTw.PvpLabel(action);
    private void Remember(XaiverPvpPractice.Beat? beat) { if (beat is not null) history.Add(beat); }
    private void Reset() { session = null; history.Clear(); }
}
