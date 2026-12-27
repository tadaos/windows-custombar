using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Web.Script.Serialization;
using RectD=System.Drawing.Rectangle;

partial class Bar {
    class SpaceWindow {
        public string app,exe;
        public double x,y,width,height;
        public bool maximized;
        [ScriptIgnore] public IntPtr handle;
    }
    class Space {
        public string name;
        public List<SpaceWindow> windows=new List<SpaceWindow>();
    }
    string spacesFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"workspaces.json");
    List<Space> spaces;
    string spaceMessage="";
    static SpaceWindow Snapshot(Running item,RectD area){
        RECT r;if(!GetWindowRect(item.h,out r))return null;
        RECT frame;if(DwmBounds(item.h,9,out frame,16)==0)r=frame;
        if(r.right<=r.left||r.bottom<=r.top)return null;
        return new SpaceWindow{app=AppName(item),exe=item.exe,handle=item.h,maximized=IsZoomed(item.h),
            x=(r.left-area.Left)/(double)area.Width,y=(r.top-area.Top)/(double)area.Height,
            width=(r.right-r.left)/(double)area.Width,height=(r.bottom-r.top)/(double)area.Height};
    }
    static RectD SpaceBounds(SpaceWindow slot,RectD area){
        int width=Clamp((int)Math.Round(slot.width*area.Width),Math.Min(120,area.Width),area.Width);
        int height=Clamp((int)Math.Round(slot.height*area.Height),Math.Min(80,area.Height),area.Height);
        return new RectD(area.Left+Clamp((int)Math.Round(slot.x*area.Width),0,area.Width-width),
            area.Top+Clamp((int)Math.Round(slot.y*area.Height),0,area.Height-height),width,height);
    }
    static Running MatchSlot(SpaceWindow slot,List<Running> choices){
        var matches=choices.Where(item=>!String.IsNullOrEmpty(slot.exe)?
            String.Equals(slot.exe,item.exe,StringComparison.OrdinalIgnoreCase):
            String.Equals(slot.app,AppName(item),StringComparison.OrdinalIgnoreCase)).ToList();
        var hit=matches.FirstOrDefault(i=>i.h==slot.handle)??matches.FirstOrDefault();
        if(hit!=null)choices.Remove(hit);
        return hit;
    }
    void SaveSpaces(List<Space> next){
        if(!testing)WriteLocal(spacesFile,new JavaScriptSerializer().Serialize(next));
        spaces=next;Navigate(productivityPage);
    }
    void CaptureSpace(string label,Space previous){
        label=label.Trim();
        if(label==""||spaces.Any(s=>s!=previous&&String.Equals(s.name,label,StringComparison.OrdinalIgnoreCase))){
            MessageBox.Show(config,"Escolha um nome único para o workspace.");return;
        }
        var area=Display(cfg.monitor).WorkingArea;
        var snapshot=new Space{name=label};
        foreach(var item in Eligible()){
            var slot=Snapshot(item,area);
            if(slot!=null&&!String.IsNullOrWhiteSpace(slot.app))snapshot.windows.Add(slot);
        }
        if(snapshot.windows.Count==0){MessageBox.Show(config,"Nenhuma janela compatível neste monitor.");return;}
        var next=spaces.Where(s=>s!=previous).ToList();next.Insert(0,snapshot);
        spaceMessage="Salvo   ·   "+snapshot.name;SaveSpaces(next);
    }
    int ArrangeSpace(Space space,List<Running> choices,RectD area){
        int n=0;
        foreach(var slot in space.windows){
            var item=MatchSlot(slot,choices);if(item==null)continue;
            if(MoveOne(item.h,SpaceBounds(slot,area))){
                if(slot.maximized)ShowWindowAsync(item.h,3);
                slot.handle=item.h;n++;
            }
        }
        return n;
    }
    void RestoreSpace(Space space){
        if(testing)return;
        automatic=false;modeTiled=false;
        int n=ArrangeSpace(space,Eligible(),Display(cfg.monitor).WorkingArea);
        spaceMessage=space.name+"   ·   "+n+" de "+space.windows.Count+" janelas organizadas."+(n<space.windows.Count?" Confira os apps fechados, minimizados ou em outro monitor.":"");
        Borders();Navigate(productivityPage);
    }
    static bool LocalApp(string file){
        return CanOpenFolder(file)&&file.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)&&File.Exists(file)&&
            String.Equals(Path.GetFullPath(file),file,StringComparison.OrdinalIgnoreCase);
    }
    void OpenMissing(Space space){
        if(testing)return;
        var active=RunningWindows();
        var files=space.windows.Select(x=>x.exe).Where(LocalApp).Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(file=>!active.Any(x=>String.Equals(x.exe,file,StringComparison.OrdinalIgnoreCase))).ToList();
        if(files.Count==0){MessageBox.Show(config,"Não há aplicativos locais ausentes que possam ser abertos.");return;}
        if(MessageBox.Show(config,"Abrir estes aplicativos sem argumentos? Confira os caminhos antes de continuar.\n\n"+String.Join("\n",files),
           "Workspaces",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        foreach(string file in files)Launch(file);
        spaceMessage="Quando os aplicativos abrirem, clique em Organizar.";Navigate(productivityPage);
    }
    void SpacesPage(){
        var top=Group("Salvar disposição   ·   Monitor "+(cfg.monitor+1));
        top.Children.Add(Caption("Usa as janelas visíveis e redimensionáveis do monitor escolhido em Janelas. Não salva documentos nem abas. Organizar desliga o mosaico automático.",13,true));
        if(spaces==null){
            try{
                var data=testing||!File.Exists(spacesFile)?"[]":File.ReadAllText(spacesFile);
                var saved=new JavaScriptSerializer().Deserialize<List<Space>>(data);
                if(saved==null||saved.Any(s=>s==null||String.IsNullOrWhiteSpace(s.name)||s.windows==null||s.windows.Any(x=>x==null||String.IsNullOrWhiteSpace(x.app))))throw new IOException();
                spaces=saved;
            }catch(Exception){top.Children.Add(Caption("Não foi possível ler workspaces.json. O arquivo foi preservado."));return;}
        }
        top.Children.Add(new Border{Height=10});
        var name=Field(top,"Nome do workspace","",48);
        top.Children.Add(Strip(Flat("Salvar janelas atuais",()=>CaptureSpace(name.Text,null),true),
            Flat("Restaurar posições originais",()=>{Undo();spaceMessage=tileMessage;Navigate(productivityPage);})));
        if(spaceMessage!="")top.Children.Add(Caption(spaceMessage,13,true));
        if(spaces.Count==0)pane.Children.Add(Caption("Organize suas janelas e salve a primeira disposição.",13,true));
        foreach(var item in spaces){
            var box=Group(item.name);
            box.Children.Add(Caption(String.Join("    ·    ",item.windows.GroupBy(x=>x.app).Select(g=>g.Key+(g.Count()>1?" × "+g.Count():""))),13,true));
            var row=new WrapPanel{Margin=new Thickness(0,8,0,0)};box.Children.Add(row);
            row.Children.Add(Flat("Organizar",()=>RestoreSpace(item),true));
            row.Children.Add(Flat("Abrir ausentes",()=>OpenMissing(item)));
            row.Children.Add(Flat("Atualizar",()=>{
                if(MessageBox.Show(config,"Substituir a disposição de "+item.name+" pelas janelas atuais?","Workspaces",MessageBoxButton.YesNo)==MessageBoxResult.Yes)CaptureSpace(item.name,item);
            }));
            row.Children.Add(Flat("Excluir",()=>{
                if(MessageBox.Show(config,"Excluir o workspace "+item.name+"?","Workspaces",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                spaceMessage="";SaveSpaces(spaces.Where(s=>s!=item).ToList());
            }));
        }
    }
}

