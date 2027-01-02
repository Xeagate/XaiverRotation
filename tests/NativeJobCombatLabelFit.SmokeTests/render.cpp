// Renderer-free upstream ImGui, reproduce full three-column native control layout.
#include "imgui.h"
#include "imgui_internal.h"
#include <algorithm>
#include <cmath>
#include <iostream>
#include <string>
#include <vector>
struct Item { const char* label; ImVec2 min,max,measure; ImGuiID id; bool pressed,disabled,visible; ImU32 ink; };
struct Grid { std::vector<Item> items; bool valid=true; int glyphs=0; float common=1; };
Grid Draw(bool custom,bool disabled,int theme,int em,int windowWidth)
{
    ImGui::SetNextWindowPos(ImVec2(20,20),ImGuiCond_Always);ImGui::SetNextWindowSize(ImVec2(float(windowWidth),170),ImGuiCond_Always);
    ImGui::Begin("Combat",nullptr,ImGuiWindowFlags_NoTitleBar|ImGuiWindowFlags_NoScrollbar);
    ImGui::SetWindowFontScale(float(em)/16); // fixture only, actual production scopes managed font
    ImU32 ink=theme%2?IM_COL32(20,20,20,255):IM_COL32(255,255,255,255);
    Grid grid;
    const char* labels[]={"群體","交劍（保留一次移轉）","武裝解除","AI：只走身位","預留3000MP","自動召喚寶石獸"};
    const char* captions[]={"群體","交劍・留移轉","武裝解除","AI：只走身位","預留3000MP","自動召寶石獸"};
    if(ImGui::BeginTable("Grid",3,ImGuiTableFlags_SizingStretchSame)) {
      for(int i=0;i<6;i++){
        bool column=ImGui::TableNextColumn(), off=disabled || i==4;
        ImGui::BeginDisabled(off);ImGui::PushStyleColor(ImGuiCol_Text,ink);
        auto color=ImGui::GetColorU32(ImGuiCol_Text);
        if(custom)ImGui::PushStyleColor(ImGuiCol_Text,ImU32(0));
        std::string id=std::string(labels[i])+"##Fixture"+std::to_string(i);
        auto pressed=ImGui::Button(id.c_str(),ImVec2(-1,1.7f*ImGui::GetFontSize()));
        if(custom)ImGui::PopStyleColor();
        if(column)grid.items.push_back({labels[i],ImGui::GetItemRectMin(),ImGui::GetItemRectMax(),
          ImGui::CalcTextSize(labels[i]),ImGui::GetItemID(),pressed,off,ImGui::IsItemVisible(),color});
        ImGui::PopStyleColor();ImGui::EndDisabled();
      }
      ImGui::EndTable();
      auto font=ImGui::GetFontSize();
      if(custom){
        grid.common=1.10f;
        float reference=ImGui::CalcTextSize("自動坦克減傷").x;
        reference=std::max(reference,ImGui::CalcTextSize("野戰治療陣＋2").x);
        for(const auto* label: captions)reference=std::max(reference,ImGui::CalcTextSize(label).x);
        for(auto& i:grid.items){
          auto w=i.max.x-i.min.x-2*std::max(2.f,.12f*font),h=i.max.y-i.min.y-2*std::max(1.f,.1f*font);
          grid.common=std::min(grid.common,std::min(w/std::max(reference,i.measure.x),h/i.measure.y));
        }
        auto* draw=ImGui::GetWindowDrawList();
        for(auto& i:grid.items){
          if(!i.visible)continue;
          auto p=ImVec2(i.min.x+(i.max.x-i.min.x-i.measure.x*grid.common)*.5f,
                        i.min.y+(i.max.y-i.min.y-i.measure.y*grid.common)*.5f);
          int before=draw->VtxBuffer.Size;
          draw->PushClipRect(ImVec2(i.min.x+1,i.min.y+1),ImVec2(i.max.x-1,i.max.y-1),true);
          draw->AddText(ImGui::GetFont(),font*grid.common,p,i.ink,i.label);
          draw->PopClipRect();
          auto added=draw->VtxBuffer.Size-before;grid.glyphs+=added;
          if(added<=0)grid.valid=false;
          for(int v=before;v<draw->VtxBuffer.Size;v++){
            auto vert=draw->VtxBuffer[v];grid.valid &= vert.col==i.ink &&
              vert.pos.x>=i.min.x-1 && vert.pos.x<=i.max.x+1 &&
              vert.pos.y>=i.min.y-1 && vert.pos.y<=i.max.y+1;
          }
        }
      }
    }
    ImGui::End();return grid;
}
Grid Run(bool custom,bool disabled,int theme,int em,int windowWidth)
{
    ImGui::GetIO().AddMousePosEvent(40,40);Grid result;
    for(int frame=0;frame<5;++frame){
        if(frame==2)ImGui::GetIO().AddMouseButtonEvent(0,true);
        if(frame==3)ImGui::GetIO().AddMouseButtonEvent(0,false);
        ImGui::NewFrame();result=Draw(custom,disabled,theme,em,windowWidth);ImGui::Render();
        if(frame==3)break;
    }
    return result;
}
int main(int argc,char**argv)
{
    if(argc!=2)return 2;
    ImGui::CreateContext();auto& io=ImGui::GetIO();io.IniFilename=nullptr;io.DisplaySize=ImVec2(660,300);io.DeltaTime=1.f/60;
    ImFontConfig cfg;cfg.FontNo=3;io.Fonts->AddFontFromFileTTF(argv[1],16,&cfg,io.Fonts->GetGlyphRangesChineseFull());
    unsigned char*p;int w,h;io.Fonts->GetTexDataAsRGBA32(&p,&w,&h);io.Fonts->SetTexID((ImTextureID)1);
    int count=0,fail=0,clicks=0,grids=0;
    for(bool disabled:{false,true})for(int theme=0;theme<5;++theme)for(int em:{13,16,20,24})for(int width:{312,376,430}){
      auto old=Run(false,disabled,theme,em,width),now=Run(true,disabled,theme,em,width);grids++;
      if(old.items.size()!=6||now.items.size()!=6||now.glyphs==0||!now.valid||now.common<=0){fail++;continue;}
      for(int j=0;j<6;j++){
        auto& a=old.items[j];auto& b=now.items[j];count++;
        if(b.pressed)clicks++;
        bool valid=a.id==b.id&&a.min.x==b.min.x&&a.min.y==b.min.y&&a.max.x==b.max.x&&a.max.y==b.max.y&&
          a.ink==b.ink&&a.pressed==b.pressed&&(!b.disabled||!b.pressed);
        if(!valid&&fail++<4)std::cout<<"FAIL "<<b.label<<" theme="<<theme<<" em="<<em<<std::endl;
      }
    }
    std::cout<<"native grid frames="<<grids<<", native cells="<<count<<", failures="<<fail<<", simulated clicks="<<clicks<<std::endl;
    ImGui::DestroyContext();return fail||clicks==0?1:0;
}
