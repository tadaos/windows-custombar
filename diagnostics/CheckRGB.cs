using System;
using System.Windows.Media;
class CheckRGB {
    static void Main(){
        var original=new byte[185];original[0]=82;original[31]=26;original[41]=100;
        var next=CabinetRgb.Frame(original,Colors.HotPink,false);
        for(int i=0;i<185;i++)if((i<31||i>39||i==35)&&next[i]!=original[i])throw new Exception("zone");
        if(next[31]!=1||next[32]!=255||next[39]!=128||original[31]!=26)throw new Exception("color");
        CabinetRgb.Apply(Colors.Black,false,false);
        Console.WriteLine("USB OK");
        using(var c=new LocalRgb()){
            c.Connect();
            foreach(bool ram in new[]{false,true}){
                foreach(bool rainbow in new[]{false,true})c.Apply(ram,Colors.Black,rainbow,false);
                Console.WriteLine((ram?"RAM":"GPU")+" OK");
            }
        }
    }
}
