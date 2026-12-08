using System;
using System.Numerics;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed partial class XaiverTimelineEditorPanel
{
    private const string FfApiPopup = "FFLogs API 設定##XaiverFfLogsApi";
    private string ffApiId = "", ffApiSecret = "", ffApiStatus = "";
    private bool ffApiSaved, ffApiOk, ffApiForgetConfirm, ffApiSaving, ffApiPopupWasOpen;
    private Task<XaiverFfLogsPublicClient.Quota>? ffApiTest;
    private XaiverFfLogsPublicClient.Quota? ffApiQuota;
    private DateTimeOffset ffApiChecked;

    private static async Task<XaiverFfLogsTimelineImport.Report> ReadFfLogsConfigured(string url)
    {
        var credential = XaiverFfLogsCredentialStore.Read();
        if (credential is not { } saved)
            return await XaiverFfLogsPublicClient.ReadAsync(url);
        using var http = XaiverFfLogsPublicClient.NewHttpClient();
        return await XaiverFfLogsPublicClient.ReadAsync(url, saved.Id, saved.Secret, http);
    }

    private void OpenFfLogsApi()
    {
        // A non-modal popup can be dismissed while the network test is running.
        // Reopen it without resetting the running operation or its status.
        if (ffApiTest is not null)
        {
            ImGui.OpenPopup(FfApiPopup);
            return;
        }
        ffApiId = ffApiSecret = ffApiStatus = "";
        ffApiForgetConfirm = ffApiOk = false;
        ffApiQuota = null;
        ffApiSaved = false;
        try
        {
            if (XaiverFfLogsCredentialStore.Read() is { } stored)
            {
                ffApiId = stored.Id;
                ffApiSecret = stored.Secret;
                ffApiSaved = true;
                ffApiStatus = "已儲存於本機 Windows 認證管理員。";
            }
            else
            {
                ffApiId = Environment.GetEnvironmentVariable("XAIVER_FFLOGS_CLIENT_ID") ?? "";
                ffApiSecret = Environment.GetEnvironmentVariable("XAIVER_FFLOGS_CLIENT_SECRET") ?? "";
            }
        }
        catch (Exception) { ffApiStatus = "無法讀取本機 API 設定，請重新輸入。"; }
        ImGui.OpenPopup(FfApiPopup);
    }

    private void DrawFfLogsApi()
    {
        ImGui.SetNextWindowSize(new Vector2(510, 0), ImGuiCond.Appearing);
        // Do not dim the whole game viewport. ImGui modal dimming inherits the
        // host theme's overlay color, which can be a bright wash.
        if (!ImGui.BeginPopup(FfApiPopup, ImGuiWindowFlags.AlwaysAutoResize))
        {
            if (ffApiPopupWasOpen)
            {
                ffApiId = ffApiSecret = "";
                ffApiForgetConfirm = false;
                ffApiPopupWasOpen = false;
            }
            return;
        }
        ffApiPopupWasOpen = true;
        ImGui.TextUnformatted("FFLogs API 設定");
        ImGui.Separator();
        try
        {
            if (ffApiTest is { IsCompleted: true } finished)
            {
                ffApiTest = null;
                try
                {
                    ffApiQuota = finished.GetAwaiter().GetResult();
                    ffApiChecked = DateTimeOffset.Now;
                    ffApiOk = true;
                    ffApiSaved = true;
                    ffApiStatus = ffApiSaving ? "API 授權驗證成功，本機設定已儲存。" : "已儲存的 API 憑證有效，額度已刷新。";
                }
                catch (FormatException ex) { ffApiOk = false; ffApiQuota = null; ffApiStatus = ex.Message; }
                catch (Exception) { ffApiOk = false; ffApiQuota = null; ffApiStatus = "驗證或儲存失敗，請檢查網路與本機認證管理員。原設定未變更。"; }
            }

            ImGui.TextWrapped("使用個人 FFLogs 公開 API 憑證，僅用於讀取公開戰報。");
            ImGui.BeginDisabled(ffApiTest is not null);
            if (ImGui.InputText("Client ID", ref ffApiId, 512) |
                ImGui.InputText("Client Secret", ref ffApiSecret, 512, ImGuiInputTextFlags.Password))
            {
                ffApiOk = false;
                ffApiQuota = null;
                ffApiStatus = "尚未驗證此組設定。";
            }
            bool invalid = string.IsNullOrWhiteSpace(ffApiId) || string.IsNullOrWhiteSpace(ffApiSecret);
            ImGui.BeginDisabled(invalid);
            if (ImGui.Button("儲存並測試可用性"))
            {
                var id = ffApiId.Trim();
                var secret = ffApiSecret.Trim();
                ffApiQuota = null;
                ffApiOk = false;
                ffApiStatus = "正在驗證…";
                ffApiSaving = true;
                ffApiTest = Task.Run(async () =>
                {
                    var quota = await XaiverFfLogsPublicClient.TestAsync(id, secret);
                    XaiverFfLogsCredentialStore.Write(id, secret);
                    return quota;
                });
            }
            ImGui.EndDisabled();
            ImGui.EndDisabled();

            if (ffApiStatus.Length > 0)
            {
                if (ffApiOk) ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(.4f, .9f, .55f, 1f));
                try { ActionTimelineWindow.DrawCueText(ffApiStatus); }
                finally { if (ffApiOk) ImGui.PopStyleColor(); }
            }
            ImGui.Separator();
            ImGui.TextUnformatted("本小時 API 額度");
            ImGui.SameLine();
            ImGui.BeginDisabled(ffApiTest is not null || !ffApiSaved);
            if (ImGui.Button("刷新額度"))
            {
                ffApiStatus = "正在查詢已儲存設定的額度…";
                ffApiSaving = false;
                ffApiOk = false;
                ffApiTest = Task.Run(async () =>
                {
                    var saved = XaiverFfLogsCredentialStore.Read() ?? throw new FormatException("尚未儲存 API 設定。");
                    return await XaiverFfLogsPublicClient.TestAsync(saved.Id, saved.Secret);
                });
            }
            ImGui.EndDisabled();
            if (ffApiQuota is { } quotaInfo)
            {
                var remaining = Math.Max(0, quotaInfo.ResetSeconds - (DateTimeOffset.Now - ffApiChecked).TotalSeconds);
                ImGui.TextUnformatted($"已使用 {quotaInfo.Spent:0.##} / {quotaInfo.Limit} 點（剩餘 {Math.Max(0, quotaInfo.Limit - quotaInfo.Spent):0.##}）");
                ImGui.ProgressBar(quotaInfo.Limit <= 0 ? 0 : (float)Math.Clamp(quotaInfo.Spent / quotaInfo.Limit, 0, 1));
                ImGui.TextUnformatted(remaining > 0 ? $"額度重置：{TimeSpan.FromSeconds(remaining):mm\\:ss}" : "即將重置，請刷新額度。");
                ImGui.TextDisabled($"上次更新：{ffApiChecked:yyyy/MM/dd HH:mm:ss}");
            }
            else ImGui.TextDisabled("尚未取得 API 額度。");

            if (ImGui.CollapsingHeader("如何取得 Client ID 與 Client Secret？"))
            {
                ImGui.TextWrapped("登入 FFLogs，開啟 API Clients 建立個人 Client；將 ID 與 Secret 貼入上方，再儲存並測試。請勿分享或截圖公開 Secret。");
                if (ImGui.Button("複製 FFLogs API 說明網址"))
                    ImGui.SetClipboardText("https://www.fflogs.com/api/docs");
            }
            ImGui.BeginDisabled(ffApiTest is not null);
            if (ImGui.Button("關閉"))
            {
                ffApiId = ffApiSecret = "";
                ImGui.CloseCurrentPopup();
            }
            ImGui.SameLine();
            ImGui.BeginDisabled(!ffApiSaved);
            if (ImGui.Button("移除本機設定")) ffApiForgetConfirm = true;
            ImGui.EndDisabled();
            if (ffApiForgetConfirm)
            {
                ImGui.TextWrapped("只移除 Xaiver 的本機認證，不刪除 FFLogs 帳號或戰報。");
                if (ImGui.Button("確認移除"))
                {
                    try
                    {
                        XaiverFfLogsCredentialStore.Forget();
                        ffApiSaved = ffApiOk = false;
                        ffApiId = ffApiSecret = "";
                        ffApiQuota = null;
                        ffApiStatus = "已移除本機 API 設定。";
                    }
                    catch (Exception) { ffApiStatus = "無法移除本機 API 設定。"; }
                    ffApiForgetConfirm = false;
                }
                ImGui.SameLine();
                if (ImGui.Button("取消移除")) ffApiForgetConfirm = false;
            }
            ImGui.EndDisabled();
        }
        finally { ImGui.EndPopup(); }
    }
}
