using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Web.Script.Serialization;
using System.Collections.Generic;

partial class Bar {
    void CurrentMode(StackPanel target){
        flowStatus=Caption(ModeStatus(),15);
        flowStatus.SetResourceReference(TextBlock.ForegroundProperty,"Accent");
        target.Children.Add(flowStatus);
        var row=new WrapPanel{Margin=new Thickness(0,8,0,4)};
        row.Children.Add(Flat("Automático",()=>SetManual(-1),manualMode<0));
        row.Children.Add(Flat("Voltar ao padrão",()=>SetManual(0),manualMode==0));
        target.Children.Add(row);
    }
    void EnvironmentPanel(){
        var info=Group("Ambiente ativo");
        CurrentMode(info);
        info.Children.Add(Caption("A escolha manual dura até você voltar ao automático ou fechar a barra. As configurações originais ficam preservadas.",13,true));
        var profiles=Group("Perfis de ambiente");
        var grid=new UniformGrid{Columns=2};
        for(int i=1;i<environments.Length;i++){
            int n=i;
            var card=Flat("",()=>SetManual(n),environment==n);
            card.Margin=new Thickness(3);card.Padding=new Thickness(13,10,13,10);
            card.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            var stack=new StackPanel();
            var name=Caption(environments[i],15);name.FontWeight=FontWeights.SemiBold;
            var detail=Caption(descriptions[i],12,i!=environment);detail.Margin=new Thickness(0,5,0,0);
            stack.Children.Add(name);stack.Children.Add(detail);card.Content=stack;
            grid.Children.Add(card);
        }
        profiles.Children.Add(grid);
        profiles.Children.Add(Caption("Para sair do Cinema, clique no ícone na bandeja do Windows ou busque “Perfil Padrão” no launcher.",12,true));
        profiles.Children.Add(Strip(Flat("Configurar automações",()=>Navigate(8),true)));
    }
    string Summary(Flow f){
        string condition=triggers[f.trigger];
        if(f.trigger==3)condition+=" · "+f.start+" – "+f.end;
        else if(!String.IsNullOrWhiteSpace(f.app))condition+=" · "+f.app;
        var effects=new List<string>();
        if(f.trigger!=5)effects.Add(environments[f.mode]);
        if(f.tile&&f.trigger!=5)effects.Add("mosaico");
        if(f.alert)effects.Add("ilha");
        if(f.chime)effects.Add("som");
        if(f.highlight&&f.trigger==5)effects.Add("destaque");
        return condition+"   →   "+String.Join(" + ",effects);
    }
    void AutomationPage(){
        var group=Group("Execução");
        CurrentMode(group);
        Switch(group,"Pausar todas as regras",flows.paused,v=>{flows.paused=v;SaveFlows();EvaluateRules();Navigate(8);});
        group.Children.Add(Caption("A primeira regra de ambiente compatível tem prioridade. Avisos de conclusão funcionam também no modo manual.",13,true));
        var rules=Group("Regras   ·   "+flows.rules.Count(r=>r.enabled)+" ativas");
        rules.Children.Add(Strip(Flat("+ Nova regra",()=>EditFlow(-1),true),Flat("Ver perfis",()=>Navigate(6))));
        for(int i=0;i<flows.rules.Count;i++){
            int index=i;
            var f=flows.rules[i];
            var row=new DockPanel{Margin=new Thickness(0,9,0,0)};
            var up=Flat("↑",()=>{
                flows.rules.RemoveAt(index);flows.rules.Insert(index-1,f);
                SaveFlows();EvaluateRules();Navigate(8);
            });
            up.IsEnabled=i!=0;up.ToolTip="Aumentar prioridade";
            var edit=Flat("Editar",()=>EditFlow(index));
            DockPanel.SetDock(edit,Dock.Right);DockPanel.SetDock(up,Dock.Right);
            row.Children.Add(edit);row.Children.Add(up);
            var toggle=Switch(row,f.label,f.enabled,on=>{f.enabled=on;SaveFlows();EvaluateRules();Navigate(8);});
            toggle.Margin=new Thickness(0,6,14,6);
            rules.Children.Add(row);
            rules.Children.Add(Caption(Summary(f),12,true));
            rules.Children.Add(new Border{Height=1,Margin=new Thickness(0,10,0,0),Background=(Brush)Theme["Edge"]});
        }
        rules.Children.Add(Caption(lastAction,12,true));
    }
    TextBox Field(Panel destination,string label,string value,int size=64){
        destination.Children.Add(Caption(label,13,true));
        var field=new TextBox{Text=value,MaxLength=size,Foreground=Brushes.White,CaretBrush=Brushes.White,FontFamily=w.FontFamily,FontSize=14,Padding=new Thickness(9,6,9,6),Margin=new Thickness(0,5,0,9)};
        field.SetResourceReference(TextBox.BackgroundProperty,"Surface");field.SetResourceReference(TextBox.BorderBrushProperty,"Edge");
        destination.Children.Add(field);return field;
    }
    void EditFlow(int index){
        var json=new JavaScriptSerializer();
        var f=index<0?new Flow():json.Deserialize<Flow>(json.Serialize(flows.rules[index]));
        pane.Children.Clear();scroll.ScrollToTop();
        var title=Caption(index<0?"Nova regra":"Editar regra",23);title.Margin=new Thickness(0,0,0,14);pane.Children.Add(title);
        var identity=Group("Regra");
        var name=Field(identity,"Nome",f.label,42);
        name.TextChanged+=delegate{f.label=name.Text.Trim();};
        Switch(identity,"Ativar ao salvar",f.enabled,v=>f.enabled=v);
        var gate=Group("Quando");
        var action=Group("Então");
        var controls=Group("Resumo");
        var summary=Caption("",14);summary.SetResourceReference(TextBlock.ForegroundProperty,"Accent");
        controls.Children.Add(summary);
        var problem=Caption("",13);problem.Foreground=ColorOf("#FFBC8D");controls.Children.Add(problem);
        Action update=()=>{summary.Text=Summary(f);problem.Text="";};
        Action rebuild=null;
        rebuild=()=>{
            while(gate.Children.Count>1)gate.Children.RemoveAt(1);
            while(action.Children.Count>1)action.Children.RemoveAt(1);
            var choices=new WrapPanel();
            for(int j=0;j<triggers.Length;j++){
                int n=j;
                choices.Children.Add(Flat(triggers[j],()=>{
                    if((f.trigger<3)!=(n<3))f.app="";
                    if(f.trigger==5||n==5){f.tile=false;f.highlight=false;f.alert=n==5;}
                    f.trigger=n;rebuild();
                },f.trigger==j));
            }
            gate.Children.Add(choices);
            if(f.trigger<=2){
                var exe=Field(gate,f.trigger==2?"Executável opcional · vazio vale para qualquer app":"Executável · por exemplo Code.exe",f.app,96);
                exe.TextChanged+=delegate{f.app=exe.Text.Trim();update();};
                var list=new WrapPanel();
                foreach(string app in RunningWindows().Select(AppName).Where(a=>!String.IsNullOrWhiteSpace(a)).Distinct().Take(8)){
                    string choice=app;list.Children.Add(Flat(app,()=>exe.Text=choice+".exe"));
                }
                gate.Children.Add(list);
            }else if(f.trigger==3){
                var start=Field(gate,"Início · HH:mm",f.start,5);var end=Field(gate,"Fim · HH:mm",f.end,5);
                start.TextChanged+=delegate{f.start=start.Text;update();};end.TextChanged+=delegate{f.end=end.Text;update();};
            }else{
                var agents=new WrapPanel();
                foreach(string target in new[]{"","Codex","OpenCode"}){
                    string value=target;
                    agents.Children.Add(Flat(target==""?"Todos":target,()=>{f.app=value;rebuild();},target==f.app));
                }
                gate.Children.Add(agents);
                gate.Children.Add(Caption("Requer monitoramento ativo e dados de atividade ao vivo.",12,true));
            }
            if(f.trigger!=5){
                var profiles=new WrapPanel();
                for(int i=0;i<environments.Length;i++){
                    int n=i;profiles.Children.Add(Flat(environments[i],()=>{f.mode=n;rebuild();},f.mode==n));
                }
                action.Children.Add(profiles);action.Children.Add(Caption(descriptions[f.mode],13,true));
                if(f.trigger!=2&&f.mode!=3)Switch(action,"Aplicar o layout de janelas atual ao entrar",f.tile,on=>{f.tile=on;update();});
                else f.tile=false;
                if(f.tile)action.Children.Add(Caption("Só organiza se não houver mosaico em uso. Restaura ao sair.",12,true));
            }
            if(f.trigger!=5&&(f.trigger==2||new[]{2,3,5,6}.Contains(f.mode))){
                f.alert=false;f.chime=false;
                action.Children.Add(Caption("Este ambiente mantém os avisos silenciosos.",12,true));
            }else{
                Switch(action,"Avisar na Dynamic Island",f.alert,on=>{f.alert=on;update();});
                Switch(action,"Tocar som do Windows",f.chime,on=>{f.chime=on;update();});
                if(f.trigger==5)Switch(action,"Piscar o ícone do agente na barra do Windows",f.highlight,on=>{f.highlight=on;update();});
            }
            update();
        };
        rebuild();
        var buttons=Strip(Flat("Salvar regra",()=>{
            if(String.IsNullOrWhiteSpace(f.label)){problem.Text="Informe o nome da regra.";return;}
            if(f.trigger<=1&&Canonical(f.app)==""){problem.Text="Informe o executável.";return;}
            if(f.trigger<=2&&(f.app??"").IndexOfAny(System.IO.Path.GetInvalidFileNameChars())>=0){problem.Text="Use somente o nome do executável, sem caminho.";return;}
            TimeSpan varStart;
            if(f.trigger==3&&(!TimeSpan.TryParseExact(f.start,@"hh\:mm",null,out varStart)||!TimeRange(f.start,f.end,varStart))){problem.Text="Use horários distintos entre 00:00 e 23:59.";return;}
            if(f.trigger==5&&!f.alert&&!f.highlight&&!f.chime){problem.Text="Escolha pelo menos uma ação.";return;}
            if(index<0)flows.rules.Add(f);else flows.rules[index]=f;
            SaveFlows();EvaluateRules();Navigate(8);
        },true),Flat("Cancelar",()=>Navigate(8)));
        if(index>=0)buttons.Children.Add(Flat("Excluir",()=>{
            if(MessageBox.Show(config,"Excluir esta regra?","Automações",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            flows.rules.RemoveAt(index);SaveFlows();EvaluateRules();Navigate(8);
        }));
        controls.Children.Add(buttons);
    }
}
