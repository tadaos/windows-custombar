using System;
using System.Windows;
using System.Windows.Interop;
using System.Collections.Generic;
using System.Drawing;
partial class Bar{
 string CheckWindows(){
    var area=new Rectangle(48,40,2512,1360);
    for(int count=1;count<=12;count++)for(int m=0;m<4;m++){
        var cells=Zones(area,count,m,12,58);
        if(cells.Count!=count)throw new Exception("count");
        foreach(var c in cells)if(!area.Contains(c)||cells.Exists(other=>c!=other&&c.IntersectsWith(other)))throw new Exception("overlap");
    }
    var list=new List<Window>();
    var before=new Dictionary<IntPtr,RECT>();
    try{
      for(int i=0;i<3;i++){
        var instance=new Window{Opacity=0,ShowInTaskbar=false,ShowActivated=false,Width=440,Height=320,Left=160+i*90,Top=130+i*70,WindowStyle=WindowStyle.None,AllowsTransparency=true};
        list.Add(instance);instance.Show();var h=new WindowInteropHelper(instance).Handle;
        RECT rect;GetWindowRect(h,out rect);before[h]=rect;
      }
      var space=new Space{name="Test"};
      var choices=new List<Running>();
      foreach(var window in list){
        var item=new Running{h=new WindowInteropHelper(window).Handle,exe="Test.exe"};
        space.windows.Add(Snapshot(item,area));choices.Add(item);
      }
      for(int mode=0;mode<4;mode++){
        var cells=Zones(area,3,mode,12,58);
        for(int i=0;i<3;i++){
          var h=new WindowInteropHelper(list[i]).Handle;
          if(!MoveOne(h,cells[i]))throw new Exception("Move failed");
          RECT r;GetWindowRect(h,out r);
          if(Math.Abs(r.left-cells[i].Left)>20||Math.Abs(r.top-cells[i].Top)>20)throw new Exception("Move bounds");
        }
      }
      choices.Reverse();
      if(ArrangeSpace(space,choices,area)!=3)throw new Exception("Workspace coverage");
      foreach(var p in before){
        RECT r;GetWindowRect(p.Key,out r);
        if(Math.Abs(r.left-p.Value.left)>20||Math.Abs(r.top-p.Value.top)>20)throw new Exception("Workspace bounds");
      }
      Undo();
      foreach(var p in before){RECT r;GetWindowRect(p.Key,out r);if(!p.Value.Equals(r))throw new Exception("Restore failed "+p.Value.left+","+p.Value.top+" -> "+r.left+","+r.top);}
    }finally{foreach(var instance in list)instance.Close();}
    return "48 layouts + restore OK";
 }
}

