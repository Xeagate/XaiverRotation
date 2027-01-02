// Headless upstream Dear ImGui reproduction of StatusWindow's two child regions,
// logo sizing, nine navigation rows, three launcher buttons, and anchored footer.
// The backend/font is synthetic; this tests native child geometry, not game UI.
#include "imgui.h"
#include "imgui_internal.h"
#include <algorithm>
#include <cmath>
#include <iostream>
#include <set>
#include <string>
#include <vector>

static bool stable;
struct Sample { int cardWidth, artWidth, navY, rightWidth, rightScroll; float left, right; };
Sample frame(int width, int height, bool border, int fontPx, bool filter)
{
    auto& io = ImGui::GetIO();
    io.FontGlobalScale = float(fontPx) / 13.f;
    ImGui::NewFrame();
    ImGui::SetNextWindowPos(ImVec2(20, 20), ImGuiCond_Always);
    ImGui::SetNextWindowSize(ImVec2(float(width), float(height)), ImGuiCond_Always);
    auto rootFlags = stable ? ImGuiWindowFlags_NoScrollbar | ImGuiWindowFlags_NoScrollWithMouse : 0;
    ImGui::Begin("Status", nullptr, rootFlags);
    ImGui::PushStyleVar(ImGuiStyleVar_ItemSpacing, ImVec2(9, 7));
    const auto parentRight = ImGui::GetCursorScreenPos().x + ImGui::GetContentRegionAvail().x;
    const float navWidth = 181.f; // fixed outer width; 16px scrollbar feedback observed in real UI
    auto navFlags = stable ? ImGuiWindowFlags_AlwaysVerticalScrollbar : 0;
    ImGui::BeginChild("XaiverNavigation", ImVec2(navWidth, 0), border, navFlags);
    float cardWidth = std::max(1.f, ImGui::GetContentRegionAvail().x);
    ImGui::PushStyleVar(ImGuiStyleVar_WindowPadding, ImVec2(5, 5));
    auto logoFlags = stable ? ImGuiWindowFlags_NoScrollbar | ImGuiWindowFlags_NoScrollWithMouse : 0;
    ImGui::BeginChild("XaiverBrand", ImVec2(0, cardWidth), true, logoFlags);
    auto available = ImGui::GetContentRegionAvail();
    float art = std::floor(std::min(available.x, available.y));
    if (art > 0) {
      auto origin = ImGui::GetCursorPos();
      ImGui::SetCursorPos(ImVec2(origin.x+(available.x-art)*.5f, origin.y+(available.y-art)*.5f));
      ImGui::InvisibleButton("##XaiverBrandHome", ImVec2(art,art));
    }
    ImGui::EndChild(); ImGui::PopStyleVar();
    auto navY = ImGui::GetCursorScreenPos().y;
    static char search[72]{};
    ImGui::SetNextItemWidth(-1); ImGui::InputTextWithHint("##search", "Search", search, sizeof(search));
    ImGui::Separator();
    for(int i=0;i<(filter?2:9);++i){
      std::string id="##Nav"+std::to_string(i);
      ImGui::Selectable(id.c_str(), false, 0, ImVec2(0,std::max(26.f,std::max(ImGui::GetTextLineHeight(),ImGui::GetFontSize()*1.12f)+6.f)));
    }
    ImGui::Separator();
    ImGui::Button("Timeline", ImVec2(-1,0)); ImGui::Button("BMR", ImVec2(-1,0)); ImGui::Button("Update", ImVec2(-1,0));
    auto footerHeight = 2*ImGui::GetTextLineHeightWithSpacing()+ImGui::GetStyle().ItemSpacing.y+2.f;
    auto gap=std::max(0.f,ImGui::GetContentRegionAvail().y-footerHeight);
    if(gap>0) ImGui::SetCursorPosY(ImGui::GetCursorPosY()+gap);
    ImGui::Separator(); ImGui::TextDisabled("v0.1.473"); ImGui::TextDisabled("API 15");
    ImGui::EndChild(); ImGui::SameLine();
    auto pageFlags=stable ? ImGuiWindowFlags_AlwaysVerticalScrollbar | ImGuiWindowFlags_HorizontalScrollbar : 0;
    ImGui::BeginChild("XaiverPage",ImVec2(0,0),border,pageFlags);
    auto left=ImGui::GetWindowPos().x; auto right=left+ImGui::GetWindowSize().x;
    int rightWidth=int(ImGui::GetContentRegionAvail().x), rightScroll=ImGui::GetCurrentWindow()->ScrollbarX ? int(ImGui::GetScrollMaxX()) : 0;
    ImGui::TextUnformatted("Page"); ImGui::Separator();
    // A representative existing fixed-width row has overflow in a 610px root.
    ImGui::Button("Wide row / last setting",ImVec2(650,24));
    for(int i=0;i<30;++i) ImGui::TextUnformatted("Page detail");
    ImGui::EndChild(); ImGui::PopStyleVar(); ImGui::End(); ImGui::Render();
    if(right>parentRight+1 || left<20) { std::cerr<<"child bounds invalid\n"; std::exit(2); }
    return {int(cardWidth),int(art),int(navY),rightWidth,rightScroll,left,right};
}
int main(int argc,char**argv)
{
    stable=argc>1 && std::string(argv[1])=="fixed";
    ImGui::CreateContext(); auto& io=ImGui::GetIO(); io.DisplaySize=ImVec2(1800,1200); io.DeltaTime=1.f/60; io.IniFilename=nullptr;
    unsigned char* pixels; int fw,fh; io.Fonts->GetTexDataAsRGBA32(&pixels,&fw,&fh);
    ImGui::GetStyle().ScrollbarSize=16;
    int unstable=0, scenarios=0, noHorizontal=0; bool printed=false;
    for(bool border:{false,true}) for(bool filter:{false,true}) for(int font:{13,16,20,24}) for(int width:{610,850})
      for(int height=390;height<=760;++height){
        std::vector<Sample> samples;
        for(int n=0;n<10;n++){ auto s=frame(width,height,border,font,filter); if(n>=6)samples.push_back(s); }
        ++scenarios; std::set<int> widths,arts,positions,rightWidths;
        for(auto s:samples){widths.insert(s.cardWidth);arts.insert(s.artWidth);positions.insert(s.navY);rightWidths.insert(s.rightWidth);}
        if(widths.size()>1||arts.size()>1||positions.size()>1||rightWidths.size()>1){
          unstable++;
          if(!printed){ std::cout<<"first oscillation: width="<<width<<" height="<<height<<" font="<<font<<" border="<<border<<" filter="<<filter<<" card/art/rowY:"; for(auto s:samples)std::cout<<" "<<s.cardWidth<<"/"<<s.artWidth<<"/"<<s.navY; std::cout<<'\n'; printed=true; }
        }
        if(width==610 && samples.back().rightScroll<=0)noHorizontal++;
      }
    std::cout<<"scenarios="<<scenarios<<" unstable="<<unstable<<" narrow inaccessible horizontal rows="<<noHorizontal<<'\n';
    ImGui::DestroyContext(); return unstable||noHorizontal?1:0;
}
