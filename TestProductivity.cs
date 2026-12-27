using System;
using System.IO;
using System.Windows.Controls;
using System.Web.Script.Serialization;

partial class Bar {
    string CheckProductivity(){
        var dir=Path.Combine(Path.GetTempPath(),"WindowsCustom-"+Guid.NewGuid().ToString("N"));
        var oldDir=notesDir;
        notesDir=dir;string testFile=null;
        try{
            OpenProductivity(2);
            noteEditor.Text="# Projeto\n- [ ] Revisar alterações";
            QueueSave(null,null);testFile=currentNote;
            if(testFile==null||!File.Exists(testFile))throw new Exception("Note save");
            noteEditor.AppendText("\n- [x] Compilar");
            string expected=noteEditor.Text;
            var rendered=new StackPanel();RenderNote(rendered,expected);
            if(rendered.Children.Count!=3||!((TextBlock)rendered.Children[2]).Text.StartsWith("✓"))throw new Exception("Markdown");
            config.UpdateLayout();
            OpenProductivity(1);
            if(File.ReadAllText(testFile)!=expected)throw new Exception("Save on navigation");
            if(AddFiles(new[]{testFile,testFile,Path.Combine(dir,"missing")})!=1)throw new Exception("Duplicate");
            Navigate(productivityPage);config.UpdateLayout();shelfFiles.Clear();
            if(!File.Exists(testFile))throw new Exception("Shelf changed source");
            var space=new Space{name="Foco"};
            space.windows.Add(new SpaceWindow{app="Editor",exe="Editor.exe",width=.5,height=1,x=.5,y=0,handle=new IntPtr(25)});
            var json=new JavaScriptSerializer();
            var copy=json.Deserialize<Space>(json.Serialize(space));
            var bounds=SpaceBounds(copy.windows[0],new System.Drawing.Rectangle(-1920,40,1920,1040));
            if(bounds.Left!=-960||bounds.Width!=960||copy.windows[0].handle!=IntPtr.Zero)throw new Exception("Workspace serialization");
            spaces.Add(copy);OpenProductivity(0);config.UpdateLayout();spaces.Clear();
            return "notes+files+workspaces OK";
        }finally{
            noteDelay.Stop();notesDir=oldDir;
            if(testFile!=null&&Path.GetDirectoryName(testFile)==dir&&File.Exists(testFile))File.Delete(testFile);
            if(Directory.Exists(dir))Directory.Delete(dir,false);
        }
    }
}
