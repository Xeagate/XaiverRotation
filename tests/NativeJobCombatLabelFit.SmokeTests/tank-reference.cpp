#include "imgui.h"
#include "imgui_internal.h"
#include <algorithm>
#include <cmath>
#include <iostream>
#include <string>
#include <vector>
int main(int argc,char**argv){
 ImGui::CreateContext();auto& io=ImGui::GetIO();io.IniFilename=nullptr;io.DisplaySize=ImVec2(2000,1800);io.DeltaTime=1.f/60;
 ImFontConfig cfg;cfg.FontNo=3;auto* font=io.Fonts->AddFontFromFileTTF(argv[1],16,&cfg,io.Fonts->GetGlyphRangesChineseFull());
 unsigned char*p;int w,h;io.Fonts->GetTexDataAsRGBA32(&p,&w,&h);io.Fonts->SetTexID((ImTextureID)1);
 std::cerr<<"font="<<font->FontSize<<" glyphs="<<font->Glyphs.Size<<" advance="<<font->FindGlyph(0x81EA)->AdvanceX<<" real="<<(font->FindGlyphNoFallback(0x81EA)!=nullptr)<<" measure="<<font->CalcTextSizeA(16,FLT_MAX,0,"自動坦克減傷").x<<std::endl;
 const char* names[]={"PVE戰技懸浮窗 騎士(PLD)","PVE戰技懸浮窗 戰士(WAR)","PVE戰技懸浮窗 暗黑騎士(DRK)","PVE戰技懸浮窗 絕槍戰士(GNB)"};
 const char* range[]={"遠離聖靈","遠離飛斧","遠離傷殘","遠離閃雷彈"};
 const char* defense[]={"聖光幕簾","擺脫","暗黑佈道","光之心"};
 std::vector<std::vector<const char*>> extra={{"戰逃反應","絕對統治"},{"動亂","盡毀","裂石飛環","解放","戰嚎"},{"預留3000MP","傾瀉資源","血濺","吸血深淵","寂滅","掠影示現","掠影的蔑視","嗜血／血亂","暗黑波動","暗黑鋒","暗影使者","精雕怒斬","腐穢大地","腐穢黑暗"},{"先打血壤連","延後血壤","傾瀉資源"}};
 for(float em:{13.f,16.f,17.f,20.f,24.f,28.f})for(float spacing:{.75f,1.f})for(int k=0;k<4;++k){
  std::vector<const char*> labels={"120爆發","打斷","群體","60爆發","自動坦姿",range[k],"自動坦克減傷","自動雪仇",defense[k],"爆發藥","自動無敵"};
  labels.insert(labels.end(),extra[k].begin(),extra[k].end());
  auto& style=ImGui::GetStyle();auto measure=[&](const char* t){return std::ceil(font->CalcTextSizeA(em,FLT_MAX,0,t).x);};
  float widest=0;for(auto s:labels)widest=std::max(widest,measure(s));
  auto wp=style.WindowPadding.x*.74f*spacing,cp=style.CellPadding.x*.7f,fp=style.FramePadding.x*.85f;
  auto width=std::ceil(std::max({312.f,measure(names[k])+5*em,3*(widest+.4f*em+2*(cp+fp))+2*wp+style.ScrollbarSize}));
  float common=0,cell=0;
  for(int frame=0;frame<3;frame++){
   ImGui::NewFrame();ImGui::PushStyleVar(ImGuiStyleVar_WindowPadding,ImVec2(wp,style.WindowPadding.y*.74f*spacing));ImGui::PushStyleVar(ImGuiStyleVar_CellPadding,ImVec2(cp,style.CellPadding.y*.7f));ImGui::PushStyleVar(ImGuiStyleVar_FramePadding,ImVec2(fp,style.FramePadding.y*.85f));
   ImGui::SetNextWindowPos(ImVec2(20,20),ImGuiCond_Always);ImGui::SetNextWindowSize(ImVec2(width,1000),ImGuiCond_Always);ImGui::Begin(names[k]);ImGui::SetWindowFontScale(em/16.f);
   common=1.35;
   if(ImGui::BeginTable("Grid",3,ImGuiTableFlags_SizingStretchSame)){
    for(auto label:labels){
     ImGui::TableNextColumn();ImGui::Button(label,ImVec2(-1,1.7f*ImGui::GetFontSize()));auto min=ImGui::GetItemRectMin(),max=ImGui::GetItemRectMax(),m=ImGui::CalcTextSize(label);cell=max.x-min.x;
     common=std::min(common,std::min((cell-2*std::max(2.f,.12f*em))/m.x,(max.y-min.y-2*std::max(1.f,.1f*em))/m.y));
    }ImGui::EndTable();
   }ImGui::End();ImGui::PopStyleVar(3);ImGui::Render();
  }
  std::cout<<em<<" "<<spacing<<" "<<k<<" "<<width<<" "<<cell<<" "<<widest<<" "<<common<<" "<<em*common<<std::endl;
 }ImGui::DestroyContext();
}
