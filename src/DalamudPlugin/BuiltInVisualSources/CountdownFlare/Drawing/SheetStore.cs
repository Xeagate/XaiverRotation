using System;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Interface.Textures.TextureWraps;

namespace CountdownFlare.Drawing;

/// <summary>
/// 数字の画像を別スレッドで作り、できたら差し替える。できるまでは、前の画像を使い続ける。
/// <see cref="Use"/> は、描画の側だけが呼ぶ。
/// </summary>
internal sealed class SheetStore(Func<SheetOrder, GlyphSheet> paint, Func<GlyphSheet, CancellationToken, Task<IDalamudTextureWrap>> upload, Action<Exception> onError) : IDisposable
{
    /// <summary>設定画面を開くと、たくさんの画像を一度に頼む。ゲームの動きに響かないよう、順番に1枚ずつ作る。</summary>
    private static readonly SemaphoreSlim Turn = new(1);

    private readonly CancellationTokenSource cancel = new();
    private Task<(GlyphSheet Sheet, IDalamudTextureWrap Texture)>? work;
    private (GlyphSheet Sheet, IDalamudTextureWrap Texture)? ready;
    private SheetOrder? wanted;

    /// <summary>画像の準備に失敗した理由。</summary>
    public Exception? Failure { get; private set; }

    /// <summary>頼まれた画像を作っている途中か。</summary>
    public bool Working => work is { IsCompleted: false };

    /// <summary>order の画像を頼み、今使える画像を返す。まだ1枚もなければ null。</summary>
    public (GlyphSheet Sheet, IDalamudTextureWrap Texture)? Use(in SheetOrder order)
    {
        if (work is { IsCompleted: true })
        {
            if (work.IsCompletedSuccessfully)
            {
                ready?.Texture.Dispose();
                (ready, Failure) = (work.Result, null);
            }
            else if (work.Exception?.GetBaseException() is { } reason)
            {
                Failure = reason;
                onError(reason);
            }

            work = null;
        }

        // 失敗したときは、頼むものが変わるまでやり直さない。
        if (work is null && wanted != order)
        {
            wanted = order;
            work = BuildAsync(order);
        }

        return ready;
    }

    public void Dispose()
    {
        cancel.Cancel();
        ready?.Texture.Dispose();
        ready = null;

        // 途中のものは、できあがったところで捨てる。
        work?.ContinueWith(done => done.Result.Texture.Dispose(), TaskContinuationOptions.OnlyOnRanToCompletion);
        work = null;
    }

    private async Task<(GlyphSheet Sheet, IDalamudTextureWrap Texture)> BuildAsync(SheetOrder order)
    {
        GlyphSheet sheet;
        await Turn.WaitAsync(cancel.Token).ConfigureAwait(false);
        try
        {
            sheet = await Task.Run(() => paint(order), cancel.Token).ConfigureAwait(false);
        }
        finally
        {
            Turn.Release();
        }

        return (sheet, await upload(sheet, cancel.Token).ConfigureAwait(false));
    }
}