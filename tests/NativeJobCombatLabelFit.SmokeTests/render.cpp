// Renderer-free native ImGui equivalent of the caption drawing adapter.
// The C# production sizing policy is separately exercised by Program.cs.
#include "imgui.h"
#include "imgui_internal.h"
#include <algorithm>
#include <cmath>
#include <iostream>
#include <string>
#include <vector>
struct Result { ImVec2 min,max; ImGuiID id; bool pressed; ImU32 ink; int glyphs; bool valid; };
Result Draw(bool custom,bool disabled,int theme,const char* label,int em)
{
    ImGui::SetNextWindowPos(ImVec2(20,20),ImGuiCond_Always);ImGui::SetNextWindowSize(ImVec2(288,120),ImGuiCond_Always);
    ImGui::Begin("Combat",nullptr,ImGuiWindowFlags_NoTitleBar|ImGuiWindowFlags_NoScrollbar);
    ImGui::SetWindowFontScale(float(em)/16); // fixture only, production scopes actual font handle
    auto* draw=ImGui::GetWindowDrawList();
    ImU32 themeColor=theme%2?IM_COL32(20,20,20,255):IM_COL32(255,255,255,255);
    ImGui::BeginDisabled(disabled); ImGui::PushStyleColor(ImGuiCol_Text,themeColor);
    auto expected=ImGui::GetColorU32(ImGuiCol_Text);
    if(custom)ImGui::PushStyleColor(ImGuiCol_Text,ImU32(0));
    std::string nativeLabel=std::string(label)+"##JobCombatFixture";
    bool pressed=ImGui::Button(nativeLabel.c_str(),ImVec2(100,1.7f*ImGui::GetFontSize()));
    if(custom)ImGui::PopStyleColor();
    auto min=ImGui::GetItemRectMin(),max=ImGui::GetItemRectMax();
    auto id=ImGui::GetItemID();int begin=draw->VtxBuffer.Size;
    bool valid=true;
    if(custom){
      auto measure=ImGui::CalcTextSize(label),size=ImVec2(max.x-min.x,max.y-min.y);
      auto font=ImGui::GetFontSize(),innerW=size.x-2*std::max(2.f,.12f*font),innerH=size.y-2*std::max(1.f,.10f*font);
      auto scale=std::min(std::max(1.f,.78f*size.x/measure.x),std::min(innerW/measure.x,innerH/measure.y));
      auto pos=ImVec2(min.x+(size.x-measure.x*scale)*.5f,min.y+(size.y-measure.y*scale)*.5f);
      draw->PushClipRect(ImVec2(min.x+1,min.y+1),ImVec2(max.x-1,max.y-1),true);
      const auto clip=draw->_CmdHeader.ClipRect;
      valid &= clip.x>=min.x && clip.y>=min.y && clip.z<=max.x && clip.w<=max.y;
      draw->AddText(ImGui::GetFont(),font*scale,pos,expected,label);
      draw->PopClipRect();
      for(int i=begin;i<draw->VtxBuffer.Size;++i){auto v=draw->VtxBuffer[i];valid &= v.col==expected && v.pos.x>=min.x-1 && v.pos.x<=max.x+1 && v.pos.y>=min.y-1 && v.pos.y<=max.y+1;}
    }
    int glyphs=draw->VtxBuffer.Size-begin;
    ImGui::PopStyleColor(); ImGui::EndDisabled(); ImGui::End();
    return {min,max,id,pressed,expected,glyphs,valid};
}
Result Run(bool custom,bool disabled,int theme,const char* label,int em)
{
    ImGui::GetIO().AddMousePosEvent(40,40);
    Result result{};
    for(int frame=0;frame<5;++frame){
        if(frame==2)ImGui::GetIO().AddMouseButtonEvent(0,true);
        if(frame==3)ImGui::GetIO().AddMouseButtonEvent(0,false);
        ImGui::NewFrame();auto r=Draw(custom,disabled,theme,label,em);ImGui::Render();
        result=r; if(frame==3)break;
    }
    return result;
}
int main(int argc,char**argv)
{
    if(argc!=2)return 2;
    ImGui::CreateContext();auto& io=ImGui::GetIO();io.IniFilename=nullptr;io.DisplaySize=ImVec2(600,300);io.DeltaTime=1.f/60;
    ImFontConfig cfg;cfg.FontNo=3;
    io.Fonts->AddFontFromFileTTF(argv[1],16,&cfg,io.Fonts->GetGlyphRangesChineseFull());
    unsigned char*p;int w,h;io.Fonts->GetTexDataAsRGBA32(&p,&w,&h);io.Fonts->SetTexID((ImTextureID)1);
    int count=0,fail=0, clicks=0;
    for(bool disabled:{false,true})for(int theme=0;theme<5;++theme)for(int em:{13,16,20,24})for(const char* label:{"群體","明鏡止水","武裝解除","AI身位：只走身位","預留3000MP"}){
      auto old=Run(false,disabled,theme,label,em),now=Run(true,disabled,theme,label,em);
      ++count;if(now.pressed)clicks++;
      if(old.id!=now.id||old.min.x!=now.min.x||old.min.y!=now.min.y||old.max.x!=now.max.x||old.max.y!=now.max.y||old.ink!=now.ink||old.pressed!=now.pressed||now.glyphs==0||!now.valid||disabled&&now.pressed){
        if(fail++<5)std::cout<<"FAIL "<<label<<" theme="<<theme<<" em="<<em<<" disabled="<<disabled<<" old/new click="<<old.pressed<<"/"<<now.pressed<<" glyphs="<<now.glyphs<<" geometry="<<now.valid<<'\n';
      }
    }
    std::cout<<"native draw cases="<<count<<", failures="<<fail<<", simulated clicks="<<clicks<<'\n';
    ImGui::DestroyContext();return fail||clicks==0?1:0;
}
