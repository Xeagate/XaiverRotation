using FFXIVClientStructs.FFXIV.Client.UI.Agent;

namespace CountdownFlare.Reading;

/// <summary>ある瞬間の、ゲームの戦闘開始カウント。Left は残り秒数。</summary>
internal readonly record struct SeenCount(bool Active, float Left, float Before, bool Showing);

/// <summary>ゲームの中の戦闘開始カウントを読む。読むだけで、書き換えも割り込みもしない。</summary>
internal static unsafe class CountReader
{
    public static SeenCount Read()
    {
        var agent = AgentCountDownSettingDialog.Instance();
        return agent == null ? default : new SeenCount(agent->Active, agent->TimeRemaining, agent->PrevTimeRemaining, agent->ShowingCountdown);
    }
}