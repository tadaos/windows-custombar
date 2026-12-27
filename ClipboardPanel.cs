using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

partial class Bar {
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] static extern IntPtr GetClipboardOwner();
    [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr h);
    [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr h);
    bool clipListener;
    void ToggleHistory(bool on){
        var h=new System.Windows.Interop.WindowInteropHelper(w).Handle;
        if(clipListener)RemoveClipboardFormatListener(h);
        clipListener=false;rememberText=on;
        if(on){
            clipSequence=GetClipboardSequenceNumber();
            clipListener=AddClipboardFormatListener(h);
        }else entries.Clear();
        PaintClips();
    }
    uint clipSequence;
    bool rememberText;
    StackPanel clipList;
    TextBox clipSearch;
    class ClipEntry{public string value;public bool pinned;}
    readonly List<ClipEntry> entries=new List<ClipEntry>();
    static bool KeepText(string s){
        return !string.IsNullOrWhiteSpace(s)&&s.Length<=8192&&!Regex.IsMatch(s.Trim(),
            @"(?i)(password|senha|secret|token|api[-_ ]?key|private key|bearer\s|gh[pousr]_|sk-|eyJ\w+\.|^\d{4,8}$|^\S{24,}$|://[^/\s]+:[^/\s]+@)");
    }
    void Remember(string s){
        if(!KeepText(s))return;
        var item=entries.Find(x=>x.value==s)??new ClipEntry{value=s};
        entries.Remove(item);entries.Insert(0,item);
        if(entries.Count>30)entries.Remove(entries.Last(x=>!x.pinned));
        PaintClips();
    }
    void PollClipboard(){
        if(!rememberText)return;
        uint seq=GetClipboardSequenceNumber();
        if(seq==0||seq==clipSequence)return;
        clipSequence=seq;
        try{
            int pid;GetWindowThreadProcessId(GetClipboardOwner(),out pid);
            if(pid==thisPid||pid<=0)return;
            using(var p=System.Diagnostics.Process.GetProcessById(pid)){
                if(Regex.IsMatch(p.ProcessName,"(?i)keepass|bitwarden|1password|dashlane|lastpass|protonpass|enpass"))return;
            }
            var data=Clipboard.GetDataObject();
            if(data==null||!data.GetDataPresent(DataFormats.UnicodeText,false))return;
            foreach(var name in new[]{"ExcludeClipboardContentFromMonitorProcessing","CanIncludeInClipboardHistory","CanUploadToCloudClipboard","Clipboard Viewer Ignore","KeePassFormats.Password"})
                if(data.GetDataPresent(name,false))return;
            string s=data.GetData(DataFormats.UnicodeText,false) as string;
            if(GetClipboardSequenceNumber()==seq)Remember(s);
        }catch(Exception){}
    }
    void ClipPage(){
        var box=Group("Histórico desta sessão");
        Switch(box,"Guardar novos textos copiados",rememberText,ToggleHistory);
        box.Children.Add(Caption("Até 30 textos de 8.192 caracteres em memória. Desativar ou fechar a barra apaga tudo, inclusive os fixados. Os filtros podem deixar passar dados sensíveis.",13,true));
        box.Children.Add(Strip(Flat("Limpar histórico",()=>{entries.Clear();clipSequence=GetClipboardSequenceNumber();PaintClips();}),Flat("Histórico do Windows",ClipboardHistory)));
        var history=Group("Textos");
        clipSearch=Field(history,"Pesquisar no histórico","",120);
        clipSearch.TextChanged+=delegate{PaintClips();};
        clipList=new StackPanel();history.Children.Add(clipList);PaintClips();
    }
    void PaintClips(){
        if(clipList==null)return;
        clipList.Children.Clear();
        foreach(var item in entries.OrderByDescending(x=>x.pinned).Where(x=>x.value.IndexOf(clipSearch.Text,StringComparison.CurrentCultureIgnoreCase)>=0)){
            var row=new DockPanel{Margin=new Thickness(0,4,0,4)};
            var copy=Flat("Copiar",()=>{
                try{Clipboard.SetText(item.value);clipSequence=GetClipboardSequenceNumber();if(config!=null)config.Hide();}
                catch(Exception){MessageBox.Show("Área de transferência ocupada. Tente de novo.");}
            },true);
            var pin=Flat(item.pinned?"Soltar":"Fixar",()=>{item.pinned=!item.pinned;PaintClips();});
            pin.IsEnabled=item.pinned||entries.Count(x=>x.pinned)<10;
            var remove=Flat("Excluir",()=>{entries.Remove(item);PaintClips();});
            var actions=Strip(pin,remove,copy);DockPanel.SetDock(actions,Dock.Right);row.Children.Add(actions);
            var label=Caption(item.value.Replace('\n',' ').Replace('\r',' '));label.TextWrapping=TextWrapping.NoWrap;
            label.TextTrimming=TextTrimming.CharacterEllipsis;row.Children.Add(label);clipList.Children.Add(row);
        }
        if(clipList.Children.Count==0)clipList.Children.Add(Caption(!rememberText?"Histórico desativado.":entries.Count==0?"Copie um texto para começar.":"Nenhum resultado.",13,true));
    }
}
