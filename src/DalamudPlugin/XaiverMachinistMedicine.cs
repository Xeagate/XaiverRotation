using System.Collections.Generic;
using Dalamud.Game;
using Dalamud.Game.ClientState.Conditions;
using Lumina.Excel.Sheets;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal static class XaiverMachinistMedicine
{
    internal static IEnumerable<uint> AvailableRows(uint job, uint? timelineItem = null)
    {
        // A V5 timeline action owns its item selection, independent of the saved
        // medicine checkbox and item dictionary. Retain the actual effective
        // burst disable and native item-name/stat guards.
        if (timelineItem is uint explicitRow)
        {
            if(explicitRow is >0 and <1_000_000 &&
                XaiverBurstMedicineChoice.AllowsAutomatic(job,Plugin.CombatOptionsFor(job),true) &&
                Plugin.DataManager.GetExcelSheet<Item>(ClientLanguage.English).TryGetRow(explicitRow,out var timelineRow) &&
                XaiverBurstMedicineChoice.ItemStat(timelineRow.Name.ToString())==XaiverBurstMedicineChoice.JobStat(job))
                yield return explicitRow;
            yield break;
        }
        var config = Plugin.GetBurstMedicineConfiguration();
        if (config is null) yield break;
        var enabled = IsAutomaticEnabled(job, config);
        var sheet = Plugin.DataManager.GetExcelSheet<Item>(ClientLanguage.English);
        var selected = XaiverBurstMedicineChoice.ResolveAutomatic(job, config.BurstMedicineChoices, enabled,
            row => sheet.TryGetRow(row, out var item) ? item.Name.ToString() : null);
        if (selected is { } row) yield return row;
    }

    // Check the actual effective 120 option, then check the independent saved
    // medicine toggle as well as any effective quick-option disable.
    internal static bool IsAutomaticEnabled(uint job, Configuration config) =>
        XaiverBurstMedicineChoice.AllowsAutomatic(job, config.CombatOptionsFor(job), IsOverlayEnabled(job, config)) &&
        XaiverBurstMedicineChoice.AllowsAutomatic(job, Plugin.CombatOptionsFor(job), true) &&
        (job != 31 || (Plugin.MachinistQuickOptions & XaiverMachinistQuickOption.BurstMedicine) != 0) &&
        (job != 23 || (Plugin.BardQuickOptions & XaiverBardQuickOption.BurstMedicine) != 0);

    internal static bool TimedMode(uint job, Configuration? config) => config?.TimedMedicineFor(job)==true;
    internal static bool CooldownMode(uint job, Configuration? config) => config?.CooldownMedicineFor(job)==true;
    internal static uint TimedItem(uint job,Configuration? config) =>
        XaiverBurstMedicineChoice.JobStat(job) is { } stat && config?.BurstMedicineChoices is { } choices &&
        choices.TryGetValue(stat,out var row)?row:0;
    internal static void ActivateTimed(XaiverObservedMedicineWindow window,XaiverRotationActivation activation,bool started)
    {
        var config=Plugin.GetBurstMedicineConfiguration();
        var actor=Plugin.ObjectTable.LocalPlayer;
        var authorized=config is not null&&IsAutomaticEnabled(activation.Job,config);
        var fresh=started&&activation.ObservedPull&&!activation.Resuming&&authorized;
        var resuming=started&&activation.Resuming&&authorized;
        var scope=new XaiverTimedMedicineWindow.Scope(actor?.GameObjectId??0,activation.Job,Plugin.ClientState.TerritoryType,activation.EncounterStartedAt);
        window.Timed.Activate(fresh,resuming,scope,TimedMode(activation.Job,config),config?.TimedMedicinePlanFor(activation.Job),TimedItem(activation.Job,config));
        window.Cooldown.Activate(fresh,resuming,scope,CooldownMode(activation.Job,config),TimedItem(activation.Job,config));
    }
    internal static bool BurstMode(uint job, Configuration config, XaiverObservedMedicineWindow window) =>
        !TimedMode(job,config)&&!window.Timed.TimedAtActivation&&!CooldownMode(job,config)&&!window.Cooldown.CooldownAtActivation;
    internal static bool TimedDue(uint job, Configuration config, XaiverObservedMedicineWindow window,long now,bool legal) =>
        Plugin.ObjectTable.LocalPlayer is {CurrentHp:>0} local && local.ClassJob.RowId==job &&
        IsAutomaticEnabled(job,config) && window.Timed.MayAttempt(now,Plugin.ObservedCombatElapsed(local.GameObjectId,now),
            local.GameObjectId,job,Plugin.ClientState.TerritoryType,TimedMode(job,config),config.TimedMedicinePlanFor(job),TimedItem(job,config),legal);
    // This only authorizes existing safe item paths. Observe the exact native
    // timer of a previously attempted item before allowing a second request.
    internal static unsafe bool CooldownDue(ActionManager* manager,uint job, Configuration config,
        XaiverObservedMedicineWindow window,long now,bool legal)
    {
        if(!CooldownMode(job,config)||!window.Cooldown.CooldownAtActivation||window.Timed.TimedAtActivation||
            manager==null||!Plugin.ClientState.IsLoggedIn||Plugin.ClientState.IsPvP||Plugin.Transitioning||
            Plugin.ViewingCutscene||Plugin.IsTraining||Plugin.IsTeachingProbe||
            !Plugin.Condition[ConditionFlag.InCombat]||Plugin.Condition[ConditionFlag.Unconscious]||
            Plugin.ObjectTable.LocalPlayer is not {CurrentHp:>0} local||local.ClassJob.RowId!=job||local.IsDead||local.IsCasting||
            !IsAutomaticEnabled(job,config))return false;
        var inventory=InventoryManager.Instance();
        if(inventory==null)return false;
        foreach(var row in AvailableRows(job))
        {
            var item=XaiverBurstMedicineChoice.AvailableItemAction(row,inventory->GetInventoryItemCount(row,true)>0,
                inventory->GetInventoryItemCount(row,false)>0);
            if(item is not { } id)continue;
            var previous=window.Cooldown.AttemptedItemAction;
            var cooling=previous!=0&&manager->IsRecastTimerActive(ActionType.Item,previous);
            var nativeReady=!manager->IsRecastTimerActive(ActionType.Item,id)&&
                manager->GetActionStatus(ActionType.Item,id,0xE0000000)==0;
            var safe=legal&&!manager->ActionQueued&&float.IsFinite(manager->AnimationLock)&&manager->AnimationLock==0&&
                !Plugin.WaitingForActionConfirmation(manager,now);
            return window.Cooldown.MayAttempt(now,Plugin.ObservedCombatElapsed(local.GameObjectId,now),local.GameObjectId,job,
                Plugin.ClientState.TerritoryType,CooldownMode(job,config),row,id,cooling,nativeReady,safe);
        }
        return false;
    }

    internal static bool ClaimCooldownRequest(uint job,XaiverObservedMedicineWindow window,long now,uint nativeItem,uint? timelineItem=null)
    {
        var config=Plugin.GetBurstMedicineConfiguration();
        // Explicit V5 rows remain owned only by the original burst mode, with
        // exact row and effective 120 permission. Never grant that row to a
        // cooldown/elapsed schedule, nor fall through to the saved item.
        if(timelineItem is uint explicitRow)
            return config is not null&&BurstMode(job,config,window)&&explicitRow is >0 and <1_000_000&&
                nativeItem%1_000_000u==explicitRow&&
                XaiverBurstMedicineChoice.AllowsAutomatic(job,Plugin.CombatOptionsFor(job),true);
        if(!window.Cooldown.CooldownAtActivation&&!CooldownMode(job,config))return true;
        return config is not null&&CooldownMode(job,config)&&IsAutomaticEnabled(job,config)&&
            TimedItem(job,config)==nativeItem%1_000_000u&&window.Cooldown.Claim(now,nativeItem);
    }

    internal static void AcceptedWindow(uint job,Configuration config,XaiverObservedMedicineWindow window)
    {
        if(TimedMode(job,config))window.Timed.Accepted();
        else if(!CooldownMode(job,config)&&!window.Cooldown.CooldownAtActivation)window.AcceptedPreparation();
    }

    internal static bool IsOverlayEnabled(uint job, Configuration config) => job switch
        {
            31 => (config.MachinistQuickOptions & XaiverMachinistQuickOption.BurstMedicine) != 0,
            23 => (config.BardQuickOptions & XaiverBardQuickOption.BurstMedicine) != 0,
            _ => XaiverMedicineEffects.For(job) is not null && config.ObservedMedicineJobs?.Contains(job) == true,
        };

    internal static Dictionary<XaiverPotionStat, List<(uint Row, string Name)>> Options()
    {
        var output = new Dictionary<XaiverPotionStat, List<(uint, string)>>();
        foreach (var item in Plugin.DataManager.GetExcelSheet<Item>(ClientLanguage.English))
        {
            if (item.RowId is 0 or >= 1_000_000) continue;
            var english = item.Name.ToString();
            if (XaiverBurstMedicineChoice.ItemStat(english) is not { } stat) continue;
            if (!output.TryGetValue(stat, out var list)) output[stat] = list = new();
            list.Add((item.RowId, DisplayName(item.RowId) ?? english));
        }
        foreach (var list in output.Values) list.Sort((left, right) => right.Item1.CompareTo(left.Item1));
        return output;
    }

    internal static unsafe string Describe(uint job)
    {
        var config = Plugin.GetBurstMedicineConfiguration();
        var sheet = Plugin.DataManager.GetExcelSheet<Item>(ClientLanguage.English);
        var selected = XaiverBurstMedicineChoice.Resolve(job, config?.BurstMedicineChoices, true,
            row => sheet.TryGetRow(row, out var item) ? item.Name.ToString() : null);
        if (selected is not { } row) return "指定藥品：未選。";
        var inventory = InventoryManager.Instance();
        var suffix = inventory != null && inventory->GetInventoryItemCount(row, true) <= 0 &&
            inventory->GetInventoryItemCount(row, false) <= 0 ? "（缺貨）" : "";
        return $"指定藥品：{DisplayName(row) ?? row.ToString()}{suffix}。";
    }

    internal static string? DisplayName(uint row) =>
        Plugin.DataManager.GetExcelSheet<Item>().TryGetRow(row, out var item) ? item.Name.ToString() : null;
}
