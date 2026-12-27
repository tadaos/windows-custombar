using System;
partial class Bar {
    string CheckTools(){
        var b=ParseBranch("# branch.head main\0# branch.upstream origin/main\0# branch.ab +2 -3\02 R. rename\0? old\0? new\0u UU conflict\0");
        if(b.branch!="main"||b.changes!=3||b.conflicts!=1||b.untracked!=1||b.tracking!="origin/main   ↑ 2 ↓ 3")throw new Exception("Git "+b.Summary());
        Remember("texto fixado");entries[0].pinned=true;
        for(int i=0;i<34;i++)Remember("texto "+i);
        Remember("texto 33");Remember("123456");Remember("token=teste");
        if(entries.Count!=30||!entries[29].pinned||entries[0].value!="texto 33"||entries[1].value!="texto 32")throw new Exception("Clipboard");
        entries.Clear();
        using(var img=new System.Drawing.Bitmap(72,48)){
            using(var g=System.Drawing.Graphics.FromImage(img))g.Clear(System.Drawing.Color.Red);
            var c=Reduce(img);if(!c.HasValue||c.Value.R<=c.Value.B)throw new Exception("Tema");
        }
        return "git+clipboard+theme OK";
    }
}
