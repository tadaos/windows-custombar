using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

partial class Bar {
    const int productivityPage=12;
    int productivityTab;
    void OpenProductivity(int tab){productivityTab=tab;OpenConfig(productivityPage);}
    void ProductivityPage(){
        var tabs=new WrapPanel{Margin=new Thickness(0,0,0,12)};
        string[] titles={"Workspaces","File Shelf","Quick Notes"};
        for(int i=0;i<titles.Length;i++){
            int n=i;tabs.Children.Add(Flat(titles[i],()=>OpenProductivity(n),n==productivityTab));
        }
        pane.Children.Add(tabs);
        if(productivityTab==0)SpacesPage();
        if(productivityTab==1)FilesPage();
        if(productivityTab==2)NotesPage();
    }
    static void WriteLocal(string file,string text){
        string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllText(tmp,text,new System.Text.UTF8Encoding(false));
            if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    readonly List<string> shelfFiles=new List<string>();
    bool draggingFile;
    static bool ExistsHere(string path){return File.Exists(path)||Directory.Exists(path);}
    int AddFiles(IEnumerable<string> files){
        int before=shelfFiles.Count;
        foreach(string f in files){
            if(shelfFiles.Count==50)break;
            if(!string.IsNullOrWhiteSpace(f)&&!shelfFiles.Contains(f,StringComparer.OrdinalIgnoreCase)&&ExistsHere(f))shelfFiles.Add(f);
        }
        return shelfFiles.Count-before;
    }
    void DragFiles(UIElement source,string[] files){
        if(draggingFile||files.Length==0||files.Any(f=>!ExistsHere(f)))return;
        draggingFile=true;
        try{
            var data=new DataObject(DataFormats.FileDrop,files);
            DragDrop.DoDragDrop(source,data,DragDropEffects.Copy);
        }catch(Exception){MessageBox.Show("O destino não aceitou os arquivos.");}
        finally{draggingFile=false;}
    }
    void DragHandle(FrameworkElement element,Func<string[]> files){
        Point? start=null;
        element.PreviewMouseLeftButtonDown+=(s,e)=>{start=e.GetPosition(element);};
        element.PreviewMouseLeftButtonUp+=delegate{start=null;};
        element.PreviewMouseMove+=(s,e)=>{
            if(!start.HasValue||e.LeftButton!=MouseButtonState.Pressed)return;
            Vector d=e.GetPosition(element)-start.Value;
            if(Math.Abs(d.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(d.Y)<SystemParameters.MinimumVerticalDragDistance)return;
            start=null;e.Handled=true;DragFiles(element,files());
        };
    }
    void FilesPage(){
        var box=Group("Arraste arquivos e pastas para cá");
        box.Children.Add(Caption("Até 50 itens nesta sessão. Arraste pelo nome para copiar a outro aplicativo. Limpar a lista preserva os originais.",13,true));
        var list=Group("Na prateleira");
        var note=Caption("",13,true);note.Margin=new Thickness(0,8,0,0);box.Children.Add(note);
        var rows=new StackPanel();list.Children.Add(rows);
        Action draw=null;draw=()=>{
            rows.Children.Clear();note.Text=shelfFiles.Count+" / 50 itens";
            if(shelfFiles.Count==0)rows.Children.Add(Caption("A prateleira está vazia.",13,true));
            foreach(var file in shelfFiles){
                var line=new DockPanel{Margin=new Thickness(0,4,0,4)};
                var remove=Flat("Remover",()=>{shelfFiles.Remove(file);draw();});
                DockPanel.SetDock(remove,Dock.Right);line.Children.Add(remove);
                var text=Caption(Path.GetFileName(file.TrimEnd('\\'))+(ExistsHere(file)?"":"   ·   Indisponível"),14);
                text.ToolTip=file;text.TextTrimming=TextTrimming.CharacterEllipsis;text.TextWrapping=TextWrapping.NoWrap;
                var hit=Frame(text);hit.Padding=new Thickness(12,10,12,10);hit.Cursor=Cursors.Hand;hit.Margin=new Thickness(0,0,10,0);
                DragHandle(hit,()=>new[]{file});line.Children.Add(hit);rows.Children.Add(line);
            }
        };
        Action<string[]> add=files=>{
            int n=AddFiles(files);draw();
            if(n<files.Length)note.Text+="   ·   "+(files.Length-n)+" repetido(s), indisponível(is) ou acima do limite";
        };
        var actions=new WrapPanel{Margin=new Thickness(0,9,0,2)};
        actions.Children.Add(Flat("Adicionar arquivos",()=>{
            var pick=new OpenFileDialog{Multiselect=true};
            if(pick.ShowDialog(config)==true)add(pick.FileNames);
        },true));
        var all=Frame(Caption("Arrastar todos",13));all.Padding=new Thickness(13,9,13,9);all.Cursor=Cursors.Hand;
        all.SetResourceReference(Border.BackgroundProperty,"Hover");all.Margin=new Thickness(0,2,7,2);
        DragHandle(all,()=>shelfFiles.Where(ExistsHere).ToArray());actions.Children.Add(all);
        actions.Children.Add(Flat("Limpar lista",()=>{shelfFiles.Clear();draw();}));box.Children.Add(actions);
        Switch(box,"Manter a janela no topo nesta aba",config.Topmost,on=>config.Topmost=on);
        foreach(var target in new[]{box,list}){
            target.Background=Brushes.Transparent;target.AllowDrop=true;
            target.PreviewDragOver+=(s,e)=>{
                e.Effects=!draggingFile&&e.Data.GetDataPresent(DataFormats.FileDrop)&&(e.AllowedEffects&DragDropEffects.Copy)!=0?DragDropEffects.Copy:DragDropEffects.None;
                e.Handled=true;
            };
            target.PreviewDrop+=(s,e)=>{
                e.Handled=true;e.Effects=DragDropEffects.None;
                if(draggingFile||(e.AllowedEffects&DragDropEffects.Copy)==0)return;
                var files=e.Data.GetData(DataFormats.FileDrop) as string[];
                if(files!=null){add(files);e.Effects=DragDropEffects.Copy;}
            };
        }
        draw();
    }
}


