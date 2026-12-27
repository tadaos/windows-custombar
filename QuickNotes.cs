using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

partial class Bar {
    string notesDir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Notas");
    readonly DispatcherTimer noteDelay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(750)};
    string currentNote,noteOriginal;
    TextBox noteEditor;
    TextBlock noteState;
    Action updateNotes;
    void QueueSave(object sender,EventArgs args){if(SaveNote()&&updateNotes!=null)updateNotes();}
    bool SaveNote(){
        noteDelay.Stop();
        if(noteEditor==null||noteEditor.Text==noteOriginal)return true;
        try{
            Directory.CreateDirectory(notesDir);
            if(currentNote==null||!File.Exists(currentNote)||File.ReadAllText(currentNote)!=noteOriginal)
                currentNote=Path.Combine(notesDir,"Nota "+DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss-fff")+".md");
            WriteLocal(currentNote,noteEditor.Text);noteOriginal=noteEditor.Text;
            noteState.Text="Salvo   ·   "+Path.GetFileName(currentNote);
            return true;
        }catch(Exception){noteState.Text="Falha ao salvar. Copie o texto antes de sair.";return false;}
    }
    bool LeaveNotes(){
        if(noteEditor==null)return true;
        if(!SaveNote()&&MessageBox.Show(config,"Não foi possível salvar. Sair e perder as últimas alterações?","Quick Notes",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return false;
        updateNotes=null;noteDelay.Tick-=QueueSave;noteEditor=null;noteState=null;return true;
    }
    void RenderNote(Panel preview,string text){
        preview.Children.Clear();
        foreach(string line in text.Replace("\r","").Split('\n').Take(250)){
            int heading=line.StartsWith("### ")?3:line.StartsWith("## ")?2:line.StartsWith("# ")?1:0;
            string value=heading==0?line:line.Substring(heading+1);
            if(value.StartsWith("- [x] ",StringComparison.OrdinalIgnoreCase))value="✓  "+value.Substring(6);
            else if(value.StartsWith("- [ ] "))value="□  "+value.Substring(6);
            else if(value.StartsWith("- "))value="•  "+value.Substring(2);
            var t=Caption(value,heading==0?14:24-2*heading);
            if(heading!=0){t.FontWeight=FontWeights.SemiBold;t.SetResourceReference(TextBlock.ForegroundProperty,"Accent");}
            t.Margin=new Thickness(0,3,0,3);preview.Children.Add(t);
        }
        if(text.Count(c=>c=='\n')>=250)preview.Children.Add(Caption("Prévia limitada a 250 linhas.",12,true));
    }
    void NotesPage(){
        var box=Group("Notas em Markdown");
        noteState=Caption("Nova nota   ·   Salvamento automático local",13,true);noteState.Margin=new Thickness(0,0,0,8);box.Children.Add(noteState);
        noteEditor=Field(box,"Use # para títulos, - para listas e - [ ] para tarefas.","",100000);
        noteEditor.Height=184;noteEditor.AcceptsReturn=true;noteEditor.TextWrapping=TextWrapping.Wrap;
        noteEditor.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;noteEditor.VerticalContentAlignment=VerticalAlignment.Top;
        currentNote=null;noteOriginal="";
        var preview=new StackPanel{Visibility=Visibility.Collapsed};box.Children.Add(preview);
        var files=Group("Notas salvas");
        var query=Field(files,"Buscar pelo nome ou pela primeira linha","",120);
        var rows=new StackPanel();files.Children.Add(rows);
        Action<string> load=path=>{
            if(!SaveNote())return;
            try{
                if(path!=null&&new FileInfo(path).Length>400000){noteState.Text="Abra esta nota grande na pasta.";return;}
                string text=path==null?"":File.ReadAllText(path);
                if(text.Length>noteEditor.MaxLength){noteState.Text="Abra esta nota grande na pasta.";return;}
                currentNote=path;noteEditor.Text=text;noteEditor.IsUndoEnabled=false;noteEditor.IsUndoEnabled=true;noteOriginal=text;noteDelay.Stop();
                noteState.Text=path==null?"Nova nota   ·   Salvamento automático local":Path.GetFileName(path);
                preview.Visibility=Visibility.Collapsed;noteEditor.Visibility=Visibility.Visible;noteEditor.Focus();scroll.ScrollToTop();
            }catch(Exception){noteState.Text="Não foi possível abrir esta nota.";}
        };
        Action refresh=()=>{
            rows.Children.Clear();
            try{
                if(Directory.Exists(notesDir)){
                    foreach(var file in new DirectoryInfo(notesDir).GetFiles("*.md").OrderByDescending(x=>x.LastWriteTimeUtc)){
                        string title=file.Name;
                        if(file.Length<=400000){
                            try{using(var reader=file.OpenText()){string first=(reader.ReadLine()??"").Trim('#',' ');if(first!="")title=first.Substring(0,Math.Min(50,first.Length));}}catch(Exception){}
                        }
                        if((title+" "+file.Name).IndexOf(query.Text,StringComparison.OrdinalIgnoreCase)<0)continue;
                        var b=Flat("",()=>load(file.FullName));b.ToolTip=file.Name;
                        var label=Caption(file.LastWriteTime.ToString("dd/MM HH:mm")+"     "+title);label.TextTrimming=TextTrimming.CharacterEllipsis;label.TextWrapping=TextWrapping.NoWrap;
                        b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Content=label;rows.Children.Add(b);
                        if(rows.Children.Count>=50)break;
                    }
                }
            }catch(Exception){rows.Children.Add(Caption("A pasta de notas não está acessível.",13,true));}
            if(rows.Children.Count==0)rows.Children.Add(Caption("Nenhuma nota encontrada.",13,true));
        };
        var actions=new WrapPanel();box.Children.Add(actions);
        actions.Children.Add(Flat("Nova nota",()=>{load(null);refresh();},true));
        actions.Children.Add(Flat("Salvar",()=>{SaveNote();refresh();}));
        actions.Children.Add(Flat("Prévia / Editar",()=>{
            bool show=preview.Visibility!=Visibility.Visible;
            if(show)RenderNote(preview,noteEditor.Text);
            preview.Visibility=show?Visibility.Visible:Visibility.Collapsed;noteEditor.Visibility=show?Visibility.Collapsed:Visibility.Visible;
        }));
        actions.Children.Add(Flat("Abrir pasta",()=>{if(SaveNote()){Directory.CreateDirectory(notesDir);Launch(notesDir);}}));
        updateNotes=refresh;noteDelay.Tick+=QueueSave;
        noteEditor.TextChanged+=delegate{noteDelay.Stop();noteState.Text="Editando…";noteDelay.Start();};
        noteEditor.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.S&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;SaveNote();refresh();}};
        query.TextChanged+=delegate{refresh();};refresh();
        if(!testing)noteEditor.Dispatcher.BeginInvoke(new Action(()=>{if(noteEditor!=null)noteEditor.Focus();}));
    }
}




