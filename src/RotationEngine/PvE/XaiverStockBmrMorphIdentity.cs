namespace XaiverRotation.Engine;

/// <summary>Stop-only identity for exact learned classless local job actions during
/// a positively verified stock BMR Pyretic pre-activation hold. Never grants
/// a new action, native queue admission, movement or provider permission.</summary>
public static class XaiverStockBmrMorphIdentity
{
    // xivapi/ffxiv-datamining@5d45773d35a859bf2ea25c20616554cb508bc5ae
    // ClassJobCategory.csv blob 19adb5aef7e5a5d35ae562da0cc3c8770bd63a79.
    // Each category is the exact local combat job; ACN/SMN's 69 is its
    // reviewed shared base-job category. No generic ALL/role category.
    private static bool LocalCategory(uint job, uint category) => job switch
    {
        19 => category==20, 21 => category==22, 32 => category==98, 37 => category==149,
        20 => category==21, 22 => category==23, 30 => category==92, 34 => category==111,
        39 => category==180, 41 => category==196, 23 => category==24, 31 => category==96,
        38 => category==150, 25 => category==26, 27 => category is 28 or 69, 35 => category==112,
        42 => category==197, 24 => category==25, 28 => category==29, 33 => category==99,
        40 => category==181, _ => false,
    };

    public static bool Matches(uint job, uint level, uint row, uint classJob, uint category,
        uint actionCategory, uint requiredLevel, bool isPlayerAction, bool isRole, bool isPvp) =>
        row != 0 && classJob == 0 && !isPlayerAction && !isRole && !isPvp &&
        actionCategory is 2 or 3 or 4 && requiredLevel > 0 && requiredLevel <= level &&
        LocalCategory(job,category) &&
        XaiverPveActionIdentity.Resolve(row,classJob,category,isPvp,isRole) is not null;
}
