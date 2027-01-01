using System;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Interface.Textures.TextureWraps;

namespace DebuffBand.Drawing;

/// <summary>前もって描いておく飾りの画像。</summary>
internal interface IArtSheet
{
    float Scale { get; }

    int Width { get; }

    int Height { get; }

    byte[] Rgba { get; }
}

/// <summary>
/// 飾りの画像を別スレッドで描き、できたら使えるようにする。
/// <see cref="Use"/> は、描画の側だけが呼ぶ。
/// </summary>
internal sealed class ArtStore<T>(Func<float, T> paint, Func<IArtSheet, CancellationToken, Task<IDalamudTextureWrap>> upload, Action<Exception> onError) : IDisposable
    where T : class, IArtSheet
{
    private readonly CancellationTokenSource cancel = new();
    private Task<(T Sheet, IDalamudTextureWrap Texture)>? work;
    private (T Sheet, IDalamudTextureWrap Texture)? ready;
    private float wanted;

    /// <summary>scale の画像を返す。まだできていなければ、作り始めて null を返す。</summary>
    public (T Sheet, IDalamudTextureWrap Texture)? Use(float scale)
    {
        if (work is { IsCompleted: true })
        {
            if (work.IsCompletedSuccessfully)
            {
                ready?.Texture.Dispose();
                ready = work.Result;
            }
            else if (work.Exception?.GetBaseException() is { } reason)
            {
                onError(reason);
            }

            work = null;
        }

        // 失敗したときは、大きさが変わるまでやり直さない。
        if (work is null && wanted != scale)
        {
            wanted = scale;
            work = BuildAsync(scale);
        }

        return ready is { } art && art.Sheet.Scale == scale ? art : null;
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

    private async Task<(T Sheet, IDalamudTextureWrap Texture)> BuildAsync(float scale)
    {
        var sheet = await Task.Run(() => paint(scale), cancel.Token).ConfigureAwait(false);
        return (sheet, await upload(sheet, cancel.Token).ConfigureAwait(false));
    }
}
