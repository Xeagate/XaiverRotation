using System;
using System.Collections.Generic;
using System.Numerics;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Interface.Textures;
using XaiverRotation.Engine;
using GameAction= Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

internal static class XaiverTimelineNoticeOverlay
{
    internal static bool Preview { get; set; }
    private static readonly XaiverTimelineNotice.Row[] Samples =
    [
        new("demo-target","挑釁｜雙塔尼亞","預覽｜請確認指定王及 MT 仇恨交接",XaiverTimelineNotice.Tone.Target,7533,3500),
        new("demo-defense","暗黑布道｜團體減傷","預覽｜覆蓋下一次分攤",XaiverTimelineNotice.Tone.Defense,16471,2200)
    ];

    public static void DrawSettings(Configuration config)
    {
        ImGui.Separator();
        if(!ImGui.TreeNode("戰鬥提示特效｜小夜星月色帶"))return;
        try
        {
            var enabled=config.TimelineNoticeEffects;
            if(ImGui.Checkbox("啟用獨立提示色帶",ref enabled)){config.TimelineNoticeEffects=enabled;config.Save();}
            ImGui.TextWrapped("保留原文字提示。金色秒數是色帶顯示剩餘秒數，不是王的讀條倒數；不會送技或切換目標。");
            var canPreview=XaiverOverlayVisibilityCondition.InGame&&!Plugin.Condition[ConditionFlag.InCombat]&&!Plugin.ViewingCutscene;
            if(!canPreview)Preview=false;
            var preview=Preview;
            if(canPreview&&ImGui.Checkbox("定位預覽（離戰；關閉面板自動關閉）",ref preview))Preview=preview;
            var effect=Math.Clamp(config.TimelineNoticeEffect,0,3);
            var count=Math.Clamp(config.TimelineNoticeRows,1,XaiverTimelineNotice.MaxRows);
            var speed=float.IsFinite(config.TimelineNoticeSpeed)?Math.Clamp(config.TimelineNoticeSpeed,.5f,2):1;
            var number=config.TimelineNoticeCountdown;
            var direction=Math.Clamp(config.TimelineNoticeSlideDirection,0,2);
            var options=ImGui.Combo("特效樣式",ref effect,new[] {"靜月｜細光邊","金環｜金色倒數進度","流星｜星光掠過","星軌｜月相刻度"},4);
            options|=ImGui.SliderInt("最多顯示列數",ref count,1,XaiverTimelineNotice.MaxRows);
            options|=ImGui.SliderFloat("動畫速度",ref speed,.5f,2,"%.2f");
            options|=ImGui.Combo("色帶進出方向",ref direction,new[] {"不移動","左側滑入／滑出","右側滑入／滑出"},3);
            options|=ImGui.Checkbox("顯示剩餘秒數",ref number);
            if(options){config.TimelineNoticeEffect=effect;config.TimelineNoticeRows=count;config.TimelineNoticeSpeed=speed;config.TimelineNoticeCountdown=number;config.TimelineNoticeSlideDirection=direction;config.Save();}
            var normalized=XaiverTimelineNotice.Layout.Normalize(config.TimelineNoticeX,config.TimelineNoticeY,config.TimelineNoticeWidth,config.TimelineNoticeScale);
            var x=normalized.X;var y=normalized.Y;var width=normalized.Width;var scale=normalized.Scale;
            var changed=ImGui.SliderFloat("水平位置",ref x,0,1,"%.2f");
            changed|=ImGui.SliderFloat("垂直位置",ref y,0,1,"%.2f");
            changed|=ImGui.SliderFloat("色帶寬度",ref width,300,860,"%.0f");
            changed|=ImGui.SliderFloat("整體大小",ref scale,.75f,1.4f,"%.2f");
            if(ImGui.Button("還原位置與尺寸")){x=.5f;y=.18f;width=520;scale=1;changed=true;}
            if(changed){config.TimelineNoticeX=x;config.TimelineNoticeY=y;config.TimelineNoticeWidth=width;config.TimelineNoticeScale=scale;config.Save();}
        }
        finally {ImGui.TreePop();}
    }

    public static bool ShouldDraw(Configuration config,bool timelineOpen)
    {
        if(!timelineOpen || !XaiverOverlayVisibilityCondition.InGame || Plugin.Condition[ConditionFlag.InCombat] || Plugin.ViewingCutscene)Preview=false;
        return XaiverOverlayVisibilityCondition.InGame&&!Plugin.ClientState.IsPvP&&!Plugin.ViewingCutscene&&
            (config.TimelineNoticeEffects || Preview);
    }

    public static void Draw(Configuration config,XaiverTimelinePlayback playback,bool timelineOpen)
    {
        if(!ShouldDraw(config,timelineOpen))return;
        var maxRows=Math.Clamp(config.TimelineNoticeRows,1,XaiverTimelineNotice.MaxRows);
        var tick=Environment.TickCount64;
        IReadOnlyList<XaiverTimelineNotice.Row> rows=Preview?Samples.Take(maxRows).Select((r,i)=>r with
            {RemainingMs=XaiverTimelineNotice.LifetimeMs-((tick+i*700)%XaiverTimelineNotice.LifetimeMs)}).ToArray():
            Plugin.Condition[ConditionFlag.InCombat]&&Plugin.ObjectTable.LocalPlayer is {CurrentHp:>0}?
                playback.ActiveNotices(tick,maxRows):[];
        if(rows.Count==0)return;
        var view=ImGui.GetMainViewport();
        var cfg=XaiverTimelineNotice.Layout.Normalize(config.TimelineNoticeX,config.TimelineNoticeY,config.TimelineNoticeWidth,config.TimelineNoticeScale);
        var font=ImGui.GetFontSize();
        var scale=cfg.Scale*MathF.Max(.75f,font/16);
        var width=MathF.Min(cfg.Width*scale,view.WorkSize.X-24);
        var height=MathF.Max(60*scale,3.8f*font);var gap=7*scale;
        var count=Math.Min(rows.Count,(int)MathF.Floor((view.WorkSize.Y-24+gap)/(height+gap)));
        if(width<200||count<=0)return;
        var position=view.WorkPos+new Vector2(12+(view.WorkSize.X-24-width)*cfg.X,
            12+(view.WorkSize.Y-24-count*height-(count-1)*gap)*cfg.Y);
        var draw=ImGui.GetForegroundDrawList(); // Pure draw list: no window, focus, input or clicks.
        for(var i=0;i<count;i++)
        {
            var row=rows[i];
            var rowPos=position+new Vector2(0,i*(height+gap));
            var motion=XaiverTimelineNotice.Motion.At(row.RemainingMs,config.TimelineNoticeSpeed);
            var direction=Math.Clamp(config.TimelineNoticeSlideDirection,0,2);
            if(direction!=0)
            {
                var offset=(1-MathF.Min(motion.Entry,motion.Exit))*18*scale*(direction==1?-1:1);
                rowPos.X=Math.Clamp(rowPos.X+offset,view.WorkPos.X+3,view.WorkPos.X+view.WorkSize.X-width-3);
            }
            DrawRow(draw,row,rowPos,width,height,scale,font,config);
        }
    }

    private static uint C(byte r,byte g,byte b,byte a=255)=>((uint)a<<24)|((uint)b<<16)|((uint)g<<8)|r;
    private static void DrawRow(ImDrawListPtr draw,XaiverTimelineNotice.Row row,Vector2 p,float w,float h,float s,float font,Configuration config)
    {
        var effect=(XaiverTimelineNotice.Effect)Math.Clamp(config.TimelineNoticeEffect,0,3);
        var motion=XaiverTimelineNotice.Motion.At(row.RemainingMs,config.TimelineNoticeSpeed);
        var q=p+new Vector2(w,h);
        var blue=row.Style==XaiverTimelineNotice.Tone.Defense;
        var rim=blue?C(90,191,255):C(255,106,154);
        var left=blue?C(17,61,109,231):C(99,25,56,231);
        var right=blue?C(8,20,49,200):C(44,12,40,200);
        var dark=C(11,13,28,215);
        draw.AddRectFilled(p-new Vector2(2*s),q+new Vector2(2*s),C(10,12,29,128),6*s);
        draw.AddRectFilledMultiColor(p,q,left,right,dark,left);
        draw.AddLine(p+new Vector2(0,1),new Vector2(q.X,p.Y+1),rim,1.6f*s);
        draw.AddLine(new Vector2(p.X,q.Y-1),q-new Vector2(0,1),rim,1.6f*s);
        draw.AddRect(p,q,rim,4*s,ImDrawFlags.None,.75f*s);
        // Three fixed glints (no full-screen pulses or flashing).
        for(var k=0;k<3;k++)
        {
            var center=p+new Vector2(w-(12+11*k)*s,(5+(k%2)*3)*s);
            draw.AddCircleFilled(center,(k==1?1.5f:1)*s,C(245,223,255,150));
        }
        if(effect==XaiverTimelineNotice.Effect.Gold)
        {
            var gold=C(255,211,113,225);
            draw.AddLine(new Vector2(p.X+3*s,q.Y-4*s),new Vector2(p.X+3*s+(w-6*s)*motion.Progress,q.Y-4*s),gold,2*s);
        }
        else if(effect==XaiverTimelineNotice.Effect.Stardust)
        {
            // A restrained moving highlight entirely within this band's footprint.
            var sweep=w*(1-motion.Progress);
            var glow=C(245,220,255,(byte)(190*MathF.Min(motion.Entry,motion.Exit)));
            for(var n=0;n<5;n++)
            {
                var x=Math.Clamp(sweep-n*9*s,5*s,w-5*s);
                var y=p.Y+3*s+(n%2)*4*s;
                draw.AddCircleFilled(new Vector2(p.X+x,y),(5-n)*.65f*s,glow);
            }
        }
        var iconMin=p+new Vector2(9*s,9*s);var iconMax=iconMin+new Vector2(42*s);
        draw.AddRectFilled(iconMin,iconMax,C(13,17,39,240),5*s);
        if(row.IconAction!=0&&Plugin.DataManager.GetExcelSheet<GameAction>().TryGetRow(row.IconAction,out var action)&&
            !action.IsPvP&&Plugin.Textures.TryGetFromGameIcon(new GameIconLookup((uint)action.Icon),out var texture)&&
            texture.GetWrapOrDefault() is {} wrap)
            draw.AddImage(wrap.Handle,iconMin,iconMax);
        else
        {
            var center=(iconMin+iconMax)*.5f;
            draw.AddCircleFilled(center,12*s,rim);
            draw.AddCircleFilled(center+new Vector2(5*s,-4*s),12*s,C(13,17,39,240));
        }
        draw.AddRect(iconMin,iconMax,rim,4*s,ImDrawFlags.None,s);
        if(effect==XaiverTimelineNotice.Effect.Clock)
        {
            // Four moon-orbit marks; advance each actual second, no flicker.
            var c=(iconMin+iconMax)*.5f;
            for(var n=0;n<4;n++)
            {
                var angle=motion.Orbit+n*MathF.PI/2;
                var direction=new Vector2(MathF.Cos(angle),MathF.Sin(angle));
                draw.AddLine(c+direction*23*s,c+direction*26*s,n==0?C(255,218,123):rim,1.5f*s);
            }
        }
        var text=p+new Vector2(61*s,8*s);
        var remaining=$"{row.RemainingMs/1000f:0.0}s";
        var sub="提示剩餘";
        var tx=!config.TimelineNoticeCountdown?q.X-10*s:q.X-10*s-MathF.Max(ImGui.CalcTextSize(remaining).X,ImGui.CalcTextSize(sub).X);
        // Text never spills over into countdown or over other UI.
        draw.PushClipRect(text,new Vector2(tx-5*s,q.Y-4*s),true);
        var available = MathF.Max(0, tx - 5*s - text.X);
        string Fit(string label) => XaiverReadableText.FitWithEllipsis(label.ReplaceLineEndings(" "), available,
            value => ImGui.CalcTextSize(value).X);
        draw.AddText(text,C(250,246,255),Fit(row.Title));
        draw.AddText(p+new Vector2(61*s,MathF.Max(32*s,8*s+font+5)),C(223,226,245),Fit(row.Detail));
        draw.PopClipRect();
        if(config.TimelineNoticeCountdown)
        {
            draw.AddText(new Vector2(tx,p.Y+8*s),C(255,218,123),remaining);
            draw.AddText(new Vector2(q.X-10*s-ImGui.CalcTextSize(sub).X,p.Y+MathF.Max(32*s,8*s+font+5)),C(231,214,180),sub);
        }
    }
}
