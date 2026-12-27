using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

[ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface MixerDevice {
    void Activate(ref Guid id,int context,IntPtr args,[MarshalAs(UnmanagedType.Interface)]out SessionManager manager);
}
[ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface SessionManager {
    void Control();void Volume();void Enumerate(out SessionList list);
}
[ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface SessionList {
    void Count(out int n);void Get(int i,[MarshalAs(UnmanagedType.IUnknown)]out object session);
}
[ComImport,Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface AppSession {
    void State(out int state);void Name();void Rename();void Icon();void SetIcon();void Group();void SetGroup();void Register();void Unregister();
    void Id();void Instance();void Pid(out uint id);
}
[ComImport,Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface AppVolume {
    void Write(float level,ref Guid context);
    void Read(out float level);
}

partial class Bar {
    void Mixer(){
        BeginPanel(Btn("Center"),"Mixer de volume");
        body.Width=350;
        bool failed=false;
        var rows=new StackPanel();
        var scroll=new ScrollViewer{Content=rows,MaxHeight=350,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        body.Children.Add(scroll);
        try{
            var devices=(Devices)new DeviceEnumerator();
            Device device;devices.GetDefaultAudioEndpoint(0,1,out device);
            var id=typeof(SessionManager).GUID;
            SessionManager manager;
            ((MixerDevice)device).Activate(ref id,23,IntPtr.Zero,out manager);
            SessionList sessions;manager.Enumerate(out sessions);
            int count;sessions.Count(out count);
            for(int i=0;i<count;i++){
                try{
                    object item;sessions.Get(i,out item);
                    var audio=(AppVolume)item;
                    var session=(AppSession)item;
                    int state;session.State(out state);if(state==2)continue;
                    uint pid;session.Pid(out pid);
                    string name="Sons do sistema";
                    if(pid!=0)using(var proc=Process.GetProcessById((int)pid))name=proc.ProcessName;
                    float start;audio.Read(out start);
                    var row=new DockPanel{Margin=new Thickness(0,6,0,6)};
                    var text=new TextBlock{Text=name,Width=125,TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=name,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center};
                    row.Children.Add(text);
                    var label=new TextBlock{Text=Math.Round(start*100)+"%",Width=46,Foreground=Brushes.White,TextAlignment=TextAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
                    DockPanel.SetDock(label,Dock.Right);row.Children.Add(label);
                    var slider=new Slider{Style=volume.Style,Maximum=100,Value=Math.Round(start*100),IsMoveToPointEnabled=true,IsSnapToTickEnabled=true};
                    slider.ValueChanged+=delegate{
                        try{Guid tag=Guid.Empty;audio.Write((float)slider.Value/100,ref tag);label.Text=slider.Value+"%";}
                        catch(COMException){slider.IsEnabled=false;label.Text="—";}
                    };
                    row.Children.Add(slider);rows.Children.Add(row);
                }catch(Exception){continue;}
            }
        }catch(Exception ex){failed=true;Log("Mixer: "+ex.Message);}
        if(rows.Children.Count==0)Line(failed?"Não foi possível ler as sessões. Abra o mixer do Windows.":"Nenhum aplicativo de áudio disponível nesta saída.",13,"#C7C2BF");
        var buttons=Row(2);
        buttons.Children.Add(ActionButton("\uEC9D","Central",Center));
        buttons.Children.Add(ActionButton("\uF0E6","Mixer do Windows",()=>Launch("ms-settings:apps-volume")));
        panel.IsOpen=true;
    }
}

