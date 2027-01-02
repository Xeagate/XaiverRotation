using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Configuration;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

public enum RotationProvider
{
    XaiverBuiltIn = 0
}

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } // Absent in very old saves, so those still migrate.
    public string? LastReadUpdateVersion { get; set; }
    public bool WorkspaceAdvancedMode { get; set; } // Legacy serialized setting; navigation always shows all pages.
    public bool TimelineAdvancedMode { get; set; } // Legacy serialized setting; timeline uses the original tabs.
    // Independent presentation only; older profiles default to off.
    public bool VisualCompanionEnabled { get; set; } // Optional local display; never affects actions.
    public bool VisualCompanionDebuffs { get; set; } = true;
    public bool VisualCompanionTimeline { get; set; } = true;
    public bool VisualCompanionCountdown { get; set; } = true; // Legacy external compatibility preferences remain readable.
    // Independent internal display opt-in. Older external companion consent never silently enables it.
    public bool BuiltInVisualEnabled { get; set; }
    public bool BuiltInVisualDebuffs { get; set; } = true;
    public bool BuiltInVisualTimeline { get; set; } = true;
    public bool BuiltInVisualCountdown { get; set; } = true;
    public string BuiltInDebuffSettings { get; set; } = "";
    public string BuiltInCountdownSettings { get; set; } = "";
    public bool TimelineNoticeEffects { get; set; }
    public float TimelineNoticeX { get; set; } = .5f;
    public float TimelineNoticeY { get; set; } = .18f;
    public float TimelineNoticeWidth { get; set; } = 520f;
    public float TimelineNoticeScale { get; set; } = 1f;
    public int TimelineNoticeEffect { get; set; }
    public int TimelineNoticeRows { get; set; } = 4;
    public float TimelineNoticeSpeed { get; set; } = 1f;
    public int TimelineNoticeSlideDirection { get; set; } // 0 none, 1 from left, 2 from right
    public bool TimelineNoticeCountdown { get; set; } = true;
    public bool ActAutoConnectOnStartup { get; set; } // Absent in older saves: opt-in only.

    public uint[]? StatusReferenceIds { get; set; } // Optional reference only; validated on read.

    // Manual panel annotations only. Keys distinguish status IDs from action IDs.
    public bool StandaloneGazePreview { get; set; }
    public Dictionary<string, uint[]> EncounterWatchLists { get; set; } = new();

    public Dictionary<uint, HashSet<uint>> DisabledSkillsByJob { get; set; } = new();

    public HashSet<uint> DisabledRotationJobs { get; set; } = new();
    // Missing in older profiles: never infer a pull preference from a targeting mode.
    public HashSet<uint> SelectedPullJobs { get; set; } = new();
    internal bool SelectedPullFor(uint job) => job != 0 && SelectedPullJobs?.Contains(job) == true;

    internal void SetSelectedPullFor(uint job, bool enabled)
    {
        if (job == 0 || SelectedPullFor(job) == enabled) return;
        SelectedPullJobs ??= new();
        if (enabled) SelectedPullJobs.Add(job);
        else SelectedPullJobs.Remove(job);
        Save();
    }

    // Retain legacy per-job values for migration and profile compatibility. New PvE controls
    // write a single shared opt-in; null means the old values have not yet been resolved.
    public Dictionary<uint, bool> AreaModeByJob { get; set; } = new();
    public bool? AutomaticAreaEnabled { get; set; }
    internal bool RotationEnabledFor(uint job) => job != 0 && DisabledRotationJobs?.Contains(job) != true;

    internal void SetRotationEnabled(uint job, bool enabled)
    {
        DisabledRotationJobs ??= new();
        if (enabled) DisabledRotationJobs.Remove(job);
        else DisabledRotationJobs.Add(job);
        Save();
    }

    public string Appearance { get; set; } = "Neutral";
    public int AppearanceVariant { get; set; }
    public bool UseGlassBackground { get; set; } = true;
    public bool UseNativeGlass { get; set; } = true;
    public int AppearanceDensity { get; set; } = XaiverSurfaceStyle.DefaultDensityPercent;
    public bool AppearanceDensityCustomized { get; set; }
    internal int DensityFor(XaiverLook look) =>
        look.IsMetallic && !AppearanceDensityCustomized && AppearanceDensity == XaiverSurfaceStyle.DefaultDensityPercent
            ? 40 : AppearanceDensity;
    public uint AppearanceAccent { get; set; }

    private XaiverPaladinRangedOptions paladinRangedOptions = XaiverPaladinRangedOptions.Defaults;
    public XaiverPaladinRangedOptions PaladinRangedOptions
    {
        get => paladinRangedOptions;
        set
        {
            paladinRangedOptions = XaiverPaladinRangedPolicy.Normalize(value);
            if (paladinRangedOptions != XaiverPaladinRangedOptions.None)
                PaladinRangedSelection = paladinRangedOptions;
        }
    }
    public XaiverPaladinRangedOptions PaladinRangedSelection { get; set; } = XaiverPaladinRangedOptions.Defaults;
    public Dictionary<XaiverPotionStat, uint> BurstMedicineChoices { get; set; } = new();
    // Separate opt-in: timelines cannot silently enable these item-consuming job modes.
    public HashSet<uint> ObservedMedicineJobs { get; set; } = new();
    public HashSet<uint> TimedMedicineJobs { get; set; } = new();
    public HashSet<uint> CooldownMedicineJobs { get; set; } = new();
    public Dictionary<uint, XaiverTimedMedicinePlan> TimedMedicinePlans { get; set; } = new();
    internal bool TimedMedicineFor(uint job)=>TimedMedicineJobs?.Contains(job)==true;
    internal bool CooldownMedicineFor(uint job)=>!TimedMedicineFor(job)&&CooldownMedicineJobs?.Contains(job)==true;
    internal XaiverMedicineTiming MedicineTimingFor(uint job)=>TimedMedicineFor(job)?XaiverMedicineTiming.Elapsed:
        CooldownMedicineFor(job)?XaiverMedicineTiming.CooldownReady:XaiverMedicineTiming.Burst;
    internal void SetMedicineTiming(uint job,XaiverMedicineTiming timing)
    {
        if(!XaiverBurstMedicineChoice.HasAutomaticTiming(job)||!Enum.IsDefined(timing))return;
        TimedMedicineJobs??=new();CooldownMedicineJobs??=new();
        TimedMedicineJobs.Remove(job);CooldownMedicineJobs.Remove(job);
        if(timing==XaiverMedicineTiming.Elapsed)TimedMedicineJobs.Add(job);
        if(timing==XaiverMedicineTiming.CooldownReady)CooldownMedicineJobs.Add(job);
    }
    internal XaiverTimedMedicinePlan? TimedMedicinePlanFor(uint job)=>TimedMedicinePlans is not null && TimedMedicinePlans.TryGetValue(job,out var plan)?plan:null;
    public Dictionary<uint, XaiverMedicineStart> ObservedMedicineStarts { get; set; } = new();
    internal XaiverMedicineStart MedicineStartFor(uint job) => ObservedMedicineStarts?.GetValueOrDefault(job) ?? XaiverMedicineStart.Opening;
    public XaiverMachinistQuickOption MachinistQuickOptions { get; set; }
    public XaiverSamuraiQuickOption SamuraiQuickOptions { get; set; }
    // Separate explicit consent per healer, never granted by a timeline or mode switch.
    public float? BmrRaidwideLeadSeconds { get; set; }
    public float? NativeSelfBusterLeadSeconds { get; set; }
    public HashSet<uint> AutoTankDefenseJobs { get; set; } = new();
    // Earlier ordinary pull trigger shares existing self-defense consent; optional per-job override.
    public Dictionary<uint,XaiverTankPullDefenseOptions> TankPullDefenseOptions { get; set; } = new();
    internal XaiverTankPullDefenseOptions TankPullDefenseFor(uint job) =>
        !XaiverTankDefensePolicy.Supported(job) ? XaiverTankPullDefenseOptions.Disabled :
        TankPullDefenseOptions?.TryGetValue(job,out var saved)==true ? saved.Normalize():XaiverTankPullDefenseOptions.Default;
    internal void SetTankPullDefenseFor(uint job,XaiverTankPullDefenseOptions value)
    {
        if(!XaiverTankDefensePolicy.Supported(job)||!value.Valid)return;
        TankPullDefenseOptions??=new();
        if(TankPullDefenseFor(job)==value)return;
        TankPullDefenseOptions[job]=value;Save();
    }
    // Independent opt-in, never inferred from ordinary mitigation or rotation mode.
    public HashSet<uint> AutoEmergencyInvulnerabilityJobs { get; set; } = new();
    // Group mitigation is a separate per-job opt-in; old profiles are copied once
    // because the previous self-defense switch also authorized group mitigation.
    public HashSet<uint> AutoTankRaidwideJobs { get; set; } = new();
    public bool TankRaidwideSettingsMigrated { get; set; }
    internal bool AutoTankRaidwideFor(uint job) =>
        XaiverTankDefensePolicy.Supported(job) && AutoTankRaidwideJobs?.Contains(job) == true;
    internal void SetAutoTankRaidwideFor(uint job, bool enabled)
    {
        if (!XaiverTankDefensePolicy.Supported(job)) return;
        AutoTankRaidwideJobs ??= new();
        if (enabled ? AutoTankRaidwideJobs.Add(job) : AutoTankRaidwideJobs.Remove(job)) Save();
    }
    internal void MigrateTankRaidwideSettings()
    {
        if (TankRaidwideSettingsMigrated) return;
        AutoTankRaidwideJobs = XaiverTankDefensePolicy.MigrateRaidwideJobs(AutoTankDefenseJobs, AutoTankRaidwideJobs);
        TankRaidwideSettingsMigrated = true;
        Save();
    }
    // Independent non-tank party mitigation preferences. Missing in older profiles: opt-in only.
    public HashSet<uint> AutoNonTankPartyMitigationJobs { get; set; } = new();
    // Missing per-job entry deliberately retains the old party mitigation preference.
    public Dictionary<uint, HashSet<uint>> SplitPartyMitigationActions { get; set; } = new();
    public HashSet<uint> AutoReprisalJobs { get; set; } = new();
    public bool ReprisalSettingsMigrated { get; set; }
    internal bool AutoReprisalFor(uint job) =>
        XaiverTankDefensePolicy.Supported(job) && AutoReprisalJobs?.Contains(job) == true;
    internal void SetAutoReprisalFor(uint job, bool enabled)
    {
        if (!XaiverTankDefensePolicy.Supported(job)) return;
        AutoReprisalJobs ??= new();
        if (enabled ? AutoReprisalJobs.Add(job) : AutoReprisalJobs.Remove(job)) Save();
    }
    internal void MigrateReprisalSettings()
    {
        if (ReprisalSettingsMigrated) return;
        AutoReprisalJobs = XaiverTankDefensePolicy.MigrateReprisalJobs(AutoTankDefenseJobs, AutoReprisalJobs);
        ReprisalSettingsMigrated = true;
        Save();
    }
    // Explicit per-tank opt-in; never infer MT/ST from party members or targeting mode.
    public HashSet<uint> AutoTankStanceJobs { get; set; } = new();
    // Saved manual TBN strategy stays independent from automatic tank defense.
    public bool DarkKnightReserveMp { get; set; } = false;
    public HashSet<uint> AutoEsunaJobs { get; set; } = new();
    public bool AutoDissolveScholarUnion { get; set; }
    public bool AutoSummonScholarFairy { get; set; } = true;
    public XaiverBardQuickOption BardQuickOptions { get; set; } = XaiverBardQuickPolicy.Defaults;
    public XaiverDancerQuickOption DancerQuickOptions { get; set; }
    public bool DancerAutoSaberDance { get; set; } = true;
    private int dancerSaberDanceThreshold;
    public int DancerSaberDanceThreshold
    {
        get => dancerSaberDanceThreshold;
        set => dancerSaberDanceThreshold = XaiverDancerSaberPolicy.Normalize(value);
    }
    public XaiverSummonerQuickOption SummonerQuickOptions { get; set; } = XaiverSummonerQuickOption.NoCrimsonGapCloser;
    public XaiverPictomancerQuickOption PictomancerQuickOptions { get; set; }
    public XaiverRedMageQuickOption RedMageQuickOptions { get; set; }
    public XaiverViperQuickOption ViperQuickOptions { get; set; }
    public Dictionary<uint, XaiverMeleeQuickOption> MeleeQuickOptionsByJob { get; set; } = new();
    public Dictionary<uint, XaiverAiMovementMode> AiMovementPreferencesByJob { get; set; } = new();
    private readonly Dictionary<uint, XaiverAiMovementControl> aiMovementSession = new();
    internal XaiverAiMovementMode SavedAiMovementPreference(uint job) =>
        AiMovementControlFor(job).Preferred;
    internal XaiverAiMovementMode SelectedAiMovement(uint job) => AiMovementControlFor(job).Active;

    private XaiverAiMovementControl AiMovementControlFor(uint job) =>
        aiMovementSession.TryGetValue(job, out var control) ? control :
            new(AiMovementPreferencesByJob?.GetValueOrDefault(job) ?? XaiverAiMovementMode.Off);

    internal XaiverMeleeQuickOption MeleeQuickOptionsFor(uint job)
    {
        const XaiverMeleeQuickOption flag = XaiverMeleeQuickOption.BossModPosition;
        // Legacy saved enable bits and timeline overrides are never an activation receipt.
        var saved = XaiverMeleeQuickPolicy.Selected(job, MeleeQuickOptionsByJob) & ~flag;
        return SelectedAiMovement(job) == XaiverAiMovementMode.Off ? saved : saved | flag;
    }

    internal bool SetAiMovementFor(uint job, XaiverAiMovementMode mode, bool fullSupported)
    {
        if (XaiverRoleLab.Find(job).Role != "Melee") return false;
        var control = AiMovementControlFor(job);
        var prior = control.Preferred;
        if (!control.Select(mode, fullSupported)) return false;
        aiMovementSession[job] = control;
        if (mode != XaiverAiMovementMode.Off && (prior != control.Preferred ||
            AiMovementPreferencesByJob?.ContainsKey(job) != true))
        {
            AiMovementPreferencesByJob ??= new();
            AiMovementPreferencesByJob[job] = control.Preferred;
            Save();
        }
        return true;
    }

    internal bool SetAiMovementPreferenceWhileOff(uint job, XaiverAiMovementMode mode, bool fullSupported)
    {
        if (XaiverRoleLab.Find(job).Role != "Melee") return false;
        var control = AiMovementControlFor(job);
        if (!control.SetPreferenceWhileOff(mode, fullSupported)) return false;
        aiMovementSession[job] = control;
        AiMovementPreferencesByJob ??= new();
        AiMovementPreferencesByJob[job] = control.Preferred;
        Save();
        return true;
    }

    public bool MachinistAreaMode { get; set; }
    public bool RangedAreaMode { get; set; }
    public bool MeleeAreaMode { get; set; }
    public bool CasterAreaMode { get; set; }
    public bool HealerAreaMode { get; set; }
    public bool TankAreaMode { get; set; }
    public bool TrainingMode { get; set; }
    public bool VnavPositionalFallback { get; set; }
    public bool TeachingHotbarEnabled { get; set; }
    public uint TeachingHighlightColor { get; set; } = XaiverHotbarTeachingPolicy.DefaultColor;
    public bool TeachingOutlineEnabled { get; set; } = true;
    public bool TeachingEffectsEnabled { get; set; } = true;
    public XaiverTeachingEffect TeachingEffect { get; set; } = XaiverTeachingEffect.Glass;
    public float TeachingHighlightThickness { get; set; } = XaiverHotbarTeachingPolicy.DefaultBorderMultiplier;
    public bool ManualMacroQueue { get; set; }
    public bool UseTrueNorthForPositionals { get; set; } = true;
    public int BardSongOrderIndex { get; set; }
    public int BardMinuetSeconds { get; set; } = XaiverBardSongDurations.DefaultMinuet;
    public int BardBalladSeconds { get; set; } = XaiverBardSongDurations.DefaultBallad;
    public int BardPaeonSeconds { get; set; } = XaiverBardSongDurations.DefaultPaeon;

    internal XaiverBardSongDurations BardSongDurations =>
        new XaiverBardSongDurations(BardMinuetSeconds, BardBalladSeconds, BardPaeonSeconds).Normalize();

    internal void MigrateBardSongDefaults()
    {
        if (Version >= XaiverBardSongDurations.ConfigVersion) return;
        var plan = new XaiverBardSongDurations(BardMinuetSeconds, BardBalladSeconds, BardPaeonSeconds)
            .MigrateDefaults(Version);
        (BardMinuetSeconds, BardBalladSeconds, BardPaeonSeconds) = plan;
        Version = XaiverBardSongDurations.ConfigVersion;
        Save();
    }

    private bool LegacyAreaFor(uint job) => AreaModeByJob is not null && AreaModeByJob.TryGetValue(job, out var area)
        ? area : job == 31 ? MachinistAreaMode : job is 23 or 38 ? RangedAreaMode : job is 20 or 22 or 30 or 34 or 39 or 41 ? MeleeAreaMode : job is 25 or 27 or 35 or 42 ? CasterAreaMode : job is 24 or 28 or 33 or 40 ? HealerAreaMode : TankAreaMode;

    private IEnumerable<bool> LegacyAreaPermissions() => XaiverRoleLab.Jobs
        .Where(job => job.Capability == XaiverJobCapability.ManualStart)
        .Select(job => LegacyAreaFor(job.Row) ||
            job.Row == 38 && DancerQuickOptions.HasFlag(XaiverDancerQuickOption.MultiTarget));

    // Ambiguous legacy per-job modes must not silently grant wider AoE permission.
    internal bool AreaLegacyAmbiguous => AutomaticAreaEnabled is null &&
        XaiverOffensiveAoePolicy.HasMixedLegacyPermission(LegacyAreaPermissions());

    internal bool AreaFor(uint job) => XaiverOffensiveAoePolicy.SharedPermission(
        AutomaticAreaEnabled, LegacyAreaPermissions());

    internal void SetAreaFor(uint job, bool area)
    {
        AutomaticAreaEnabled = area;
        Save();
    }

    public XaiverTargetPriority AutomaticTargetPriority { get; set; } = XaiverTargetPriority.HighestHp;
    public Dictionary<uint, XaiverTargetPriority> TargetPriorityByJob { get; set; } = new();
    public Dictionary<uint, XaiverAutoTargetOptions> AutoTargetOptionsByJob { get; set; } = new();
    public Dictionary<uint, bool> TrueNorthByJob { get; set; } = new();

    public Dictionary<uint, XaiverJobCombatOption> CombatOptionsByJob { get; set; } = new();
    public XaiverGunbreakerQuickOption GunbreakerQuickOptions { get; set; }
    public Dictionary<uint, bool> TankAlign60ByJob { get; set; } = new();
    // Explicit per-job, per-action overrides while the 60 group is off.
    // Legacy profiles missing this field have no standalone consent.
    public Dictionary<uint, HashSet<uint>> Standalone60ByJob { get; set; } = new();
    internal bool SavedSixtyEnabled(uint job) => XaiverSixtySecondBurst.UsesLegacyMeleeFlag(job)
        ? !MeleeQuickOptionsFor(job).Has(XaiverMeleeQuickOption.No60) : TankAlign60For(job);
    internal bool SavedSixtyMemberEnabled(uint job,uint level,uint row) =>
        XaiverSixtySecondBurst.MemberGate(job,level,row,SavedSixtyEnabled(job),false,Standalone60ByJob);
    internal void SetSixtyStandalone(uint job,IEnumerable<uint> rows,bool enabled)
    {
        Standalone60ByJob ??= new();
        if(SavedSixtyEnabled(job)){XaiverSixtySecondBurst.ClearStandalone(Standalone60ByJob,job);return;}
        XaiverSixtySecondBurst.SetStandalone(Standalone60ByJob,job,rows,enabled);
    }
    internal void ClearSixtyStandalone(uint job) =>
        XaiverSixtySecondBurst.ClearStandalone(Standalone60ByJob,job);


    internal bool TankAlign60For(uint job) =>
        XaiverSixtySecondBurst.SavedEnabled(job, TankAlign60ByJob);

    internal void SetTankAlign60For(uint job, bool enabled)
    {
        if (!XaiverSixtySecondBurst.Supports(job) || XaiverSixtySecondBurst.UsesLegacyMeleeFlag(job)) return;
        TankAlign60ByJob ??= new();
        TankAlign60ByJob[job] = enabled;
        ClearSixtyStandalone(job);
        Save();
    }

    internal XaiverJobCombatOption CombatOptionsFor(uint job) =>
        XaiverJobCombatOptions.Selected(job, CombatOptionsByJob);

    internal void MergeLegacy120Switches()
    {
        var touched = false;
        // These old buttons independently disabled the same automatic burst lane.
        // Preserve a previously disabled lane without overwriting interrupt or heal preferences.
        foreach (var job in new uint[] { 20, 22, 30, 39 })
        {
            if (MeleeQuickOptionsByJob is null || !MeleeQuickOptionsByJob.TryGetValue(job, out var saved) ||
                !saved.Has(XaiverMeleeQuickOption.No120)) continue;
            MeleeQuickOptionsByJob[job] = saved & ~XaiverMeleeQuickOption.No120;
            CombatOptionsByJob ??= new();
            CombatOptionsByJob[job] = CombatOptionsByJob.GetValueOrDefault(job) | XaiverJobCombatOption.HoldBurst;
            touched = true;
        }
        if (SamuraiQuickOptions.Has(XaiverSamuraiQuickOption.No120))
        {
            SamuraiQuickOptions &= ~XaiverSamuraiQuickOption.No120;
            CombatOptionsByJob ??= new();
            CombatOptionsByJob[34] = CombatOptionsByJob.GetValueOrDefault(34u) | XaiverJobCombatOption.HoldBurst;
            touched = true;
        }
        if (touched) Save();
    }

    internal void SetCombatOptionsFor(uint job, XaiverJobCombatOption options)
    {
        var enabled = options & XaiverJobCombatOptions.Supported(job);
        CombatOptionsByJob ??= new();
        if (enabled == XaiverJobCombatOption.None) CombatOptionsByJob.Remove(job);
        else CombatOptionsByJob[job] = enabled;
        Save();
    }

    internal XaiverAutoTargetOptions TargetOptionsFor(uint job) =>
        job != 0 && AutoTargetOptionsByJob is not null && AutoTargetOptionsByJob.TryGetValue(job, out var stored)
            ? XaiverAutoTargetPolicy.Normalize(stored) : XaiverAutoTargetOptions.All;

    internal XaiverTargetPriority TargetPriorityFor(uint job) =>
        XaiverAutoTargetPolicy.Effective(TargetOptionsFor(job),
            XaiverJobOptions.TargetPriority(job, AutomaticTargetPriority, TargetPriorityByJob));

    internal bool TrySetTargetOptionFor(uint job, XaiverTargetPriority priority, bool enabled)
    {
        var before = TargetPriorityFor(job);
        if (job == 0 || !XaiverAutoTargetPolicy.TryChange(TargetOptionsFor(job), priority, enabled, out var updated))
            return false;
        AutoTargetOptionsByJob ??= new();
        if (updated == XaiverAutoTargetOptions.All) AutoTargetOptionsByJob.Remove(job);
        else AutoTargetOptionsByJob[job] = updated;
        // Preserve a working choice after disabling the active item, including
        // when the former choice was inherited from the global default.
        if (!XaiverAutoTargetPolicy.Allows(updated, before))
        {
            TargetPriorityByJob ??= new();
            TargetPriorityByJob[job] = XaiverAutoTargetPolicy.Next(updated, before);
        }
        Save();
        return true;
    }

    internal void SetTargetPriorityFor(uint job, XaiverTargetPriority priority)
    {
        TargetPriorityByJob ??= new();
        TargetPriorityByJob[job] = priority;
        Save();
    }

    internal bool TrueNorthFor(uint job) =>
        XaiverJobOptions.TrueNorth(job, UseTrueNorthForPositionals, TrueNorthByJob) &&
        XaiverSkillSwitches.Allows(DisabledSkillsByJob, job, XaiverPositional.TrueNorthAction);

    internal void SetTrueNorthFor(uint job, bool enabled)
    {
        TrueNorthByJob ??= new();
        TrueNorthByJob[job] = enabled;
        DisabledSkillsByJob ??= new();
        XaiverSkillSwitches.Set(DisabledSkillsByJob, job, XaiverPositional.TrueNorthAction, enabled);
        Save();
    }

    public bool FloatingFollowTheme { get; set; } = true;
    public int FloatingControlDensity { get; set; } = XaiverFloatingGlass.DefaultDensityPercent;
    public bool FloatingControlDensityV363Migrated { get; set; }
    public bool FloatingControlVisible { get; set; } = true;
    public bool JobCombatOptionsVisible { get; set; } = true;
    public bool FloatingControlCollapsed { get; set; }
    public bool FloatingControlLocked { get; set; }
    public float FloatingExpandedWidth { get; set; }
    public float FloatingExpandedHeight { get; set; }
    public bool QuickShowCooldown { get; set; } = true;
    public bool QuickShowTrace { get; set; } = true;
    public bool ShowSkillPressFeedback { get; set; } = true;

    public bool ShowAdvancedDiagnostics { get; set; } = true;
    public bool StopRotationOnDeath { get; set; }
    public bool StopRotationOnDutyCompleted { get; set; } = true;
    public bool StopAfterCombat { get; set; }
    public int PostCombatStopDelaySeconds { get; set; } = XaiverPostCombatStop.DefaultDelaySeconds;
    public bool HudShowNextAction { get; set; } = true;
    public XaiverBundledUcobConsent SavedUcobStConsent { get; set; }
    public bool RetryOpenerAfterWipe { get; set; } = true;
    public int AutoTargetRefreshMilliseconds { get; set; } = XaiverSystemOptions.DefaultTargetRefresh;
    private float gcdQueueAheadSeconds = XaiverGcdQueueTiming.DefaultSeconds;
    public float GcdQueueAheadSeconds
    {
        get => gcdQueueAheadSeconds;
        set => gcdQueueAheadSeconds = XaiverGcdQueueTiming.Normalize(value);
    }
    public bool ShowStatusOnServerBar { get; set; }
    // Legacy bool remains readable for old configurations. An explicit new mode wins
    // regardless of JSON property order; the effective mode is persisted on the next save.
    public bool HudCombatOnly { get; set; }
    private XaiverOverlayVisibilityMode? hudVisibility;
    public XaiverOverlayVisibilityMode HudVisibility
    {
        get => XaiverOverlayVisibility.ResolveHud(hudVisibility, HudCombatOnly);
        set => hudVisibility = XaiverOverlayVisibility.Normalize(value);
    }
    public XaiverOverlayVisibilityMode ControlVisibility { get; set; }
    public XaiverOverlayVisibilityMode FloatingVisibility { get; set; }
    public XaiverOverlayVisibilityMode JobCombatVisibility { get; set; }
    public bool HudLocked { get; set; }
    public bool HudClickThrough { get; set; }
    public bool ControlLocked { get; set; }
    public int GcdBarHeight { get; set; }
    public int UiTextScale { get; set; } = XaiverPresentationOptions.DefaultTextScale;
    public int UiControlScale { get; set; } = XaiverPresentationOptions.DefaultScale;
    public int UiSpacingScale { get; set; } = XaiverPresentationOptions.DefaultScale;
    public bool UiCompactLayout { get; set; }
    public bool ModeChangeNotifications { get; set; }
    public bool CompactServerBarStatus { get; set; }
    public bool TimelineLocked { get; set; }
    public Dictionary<uint, string> OpenerDraftsByJob { get; set; } = new();
    public Dictionary<uint, string> AlternateOpenerDraftsByJob { get; set; } = new();
    // Legacy 0.1.236 picker indices (0 = main, 1 = alternate) must not override the new built-in default.
    public Dictionary<uint, int> SelectedOpenerProfileByJob { get; set; } = new();
    public Dictionary<uint, XaiverJobOpenerProfile> PreferredJobOpenerProfileByJob { get; set; } = new();
    public bool TimelineRecordCombatOnly { get; set; }
    public bool TimelineRecordActiveOnly { get; set; }
    public bool TimelineRecordShowAbilities { get; set; } = true;
    public int TimelineRecordRowScale { get; set; } = XaiverPresentationOptions.DefaultScale;

    // New and existing installations use Xaiver's independently implemented provider by default.
    // A provider selection is not a claim that a job profile or live host adapter is available.
    public RotationProvider DefaultRotationProvider { get; set; } = RotationProvider.XaiverBuiltIn;

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}
