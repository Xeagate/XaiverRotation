using System;
using System.Collections.Generic;
using Lumina.Excel;
using StatusSheet = Lumina.Excel.Sheets.Status;

namespace DebuffBand.Reading;

/// <summary>デバフ1種類の、名前や効果。</summary>
internal sealed record DebuffInfo(uint Id, string Name, string Effect, uint Icon, int MaxStacks, bool IsPermanent)
{
    /// <summary>名前がまだ伏せられているか。</summary>
    public bool IsWithheld { get; init; }

    /// <summary>
    /// 名前、効果、アイコンがすべて同じデバフの代表の番号。ゲームには、見分けの付かない同じデバフが
    /// いくつもの番号で入っている(「拘束」は30個)。隠すときは、まとめて1つとして扱う。
    /// </summary>
    public uint Kind { get; init; } = Id;

    /// <summary>スタックするデバフは、数ごとに別のアイコンが順番に並んでいる。</summary>
    public uint IconFor(int stacks) => MaxStacks > 1 && stacks > 1 ? Icon + (uint)Math.Min(stacks, MaxStacks) - 1 : Icon;
}

/// <summary>ゲームに入っているデバフの一覧。名前と効果は、ゲームの表示言語のもの。</summary>
internal sealed class DebuffBook
{
    /// <summary>ステータスの分類のうち、デバフを表す番号。1 はバフ。</summary>
    private const byte DebuffCategory = 2;

    /// <summary>
    /// 新しい高難度コンテンツの名前と効果は、ゲームのデータの中ではこの印で始まる記号に置き換えられている。
    /// そのコンテンツに入ると本当の文字が届き、読み直したときに Dalamud が置き換えてくれる。
    /// </summary>
    private const string WithheldMark = "_rsv_";

    private readonly ExcelSheet<StatusSheet> sheet;
    private readonly Dictionary<uint, DebuffInfo> all = [];

    public DebuffBook(ExcelSheet<StatusSheet> sheet)
    {
        this.sheet = sheet;
        var first = new Dictionary<(string Name, string Effect, uint Icon), uint>();
        foreach (var row in sheet)
        {
            if (row.StatusCategory != DebuffCategory || row.Icon == 0 || row.Name.IsEmpty) continue;
            var info = Read(row);

            // 伏せられているものは、同じかどうかが分からないので、別のものとして扱う。
            var look = (info.Name, info.Effect, info.Icon);
            Keep(info.IsWithheld || first.TryAdd(look, info.Id) ? info : info with { Kind = first[look] });
        }
    }

    public IReadOnlyCollection<DebuffInfo> All => all.Values;

    /// <summary>デバフでなければ null。</summary>
    public DebuffInfo? Find(uint id)
    {
        if (!all.TryGetValue(id, out var info) || !info.IsWithheld) return info;

        // 本当の文字が届いたときと、プラグインの言語が変わったときに、中身が替わる。
        var again = Read(sheet.GetRow(id));
        return again == info ? info : Keep(again);
    }

    /// <summary>見た目の同じデバフの代表の番号。</summary>
    public uint KindOf(uint id) => all.TryGetValue(id, out var info) ? info.Kind : id;

    private DebuffInfo Keep(DebuffInfo info) => all[info.Id] = info;

    private static DebuffInfo Read(StatusSheet row)
    {
        var name = row.Name.ExtractText();
        var effect = row.Description.ExtractText().Trim();
        var withheld = name.StartsWith(WithheldMark, StringComparison.Ordinal) || effect.StartsWith(WithheldMark, StringComparison.Ordinal);
        return new DebuffInfo(
            row.RowId,
            name.StartsWith(WithheldMark, StringComparison.Ordinal) ? Words.UnknownDebuff : name,
            effect.StartsWith(WithheldMark, StringComparison.Ordinal) ? string.Empty : effect,
            row.Icon, row.MaxStacks, row.IsPermanent) { IsWithheld = withheld };
    }
}
