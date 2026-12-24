namespace XaiverRotation.Engine;

/// <summary>Quick mode is strictly passive; advanced plans retain their own controls.</summary>
public static class XaiverTimelineQuickMode
{
    public static bool IsPassive(XaiverTimelinePlan plan) =>
        !plan.ExecutesOpener && !plan.IsUcobPldStMitigation &&
        !plan.HasLiveSkillNodes && !plan.HasJobOptionNodes &&
        plan.Preview.Concat(plan.RaidBindings.Select(b => b.Cue)).All(c =>
            c.SkillMode == XaiverTimelineSkillMode.Hint && !c.SongDurations.HasValue && !c.HudVisible.HasValue);

    public static string? ObservationSource(uint territory) => territory switch
    {
        XaiverUcobRaidPreview.Territory => XaiverTimelinePlan.UcobRaidPreviewSource(),
        XaiverUwuRaidPreview.Territory => XaiverTimelinePlan.UwuRaidPreviewSource(),
        XaiverTeaRaidPreview.Territory => XaiverTimelinePlan.TeaRaidPreviewSource(),
        XaiverDsrRaidPreview.Territory => XaiverTimelinePlan.DsrRaidPreviewSource(),
        XaiverFruRaidObserver.Territory => XaiverTimelinePlan.FruRaidPreviewSource(),
        XaiverTopRaidPreview.Territory => XaiverTimelinePlan.TopRaidPreviewSource(),
        _ => null,
    };
}
