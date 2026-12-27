using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Web.Script.Serialization;
partial class Bar {
    string CheckFlows(){
        if(!testing)return "";
        var triggered=new Flow{trigger=0,app="Code.exe"};
        var open=new HashSet<string>{"code"};
        var jobs=new List<AgentRun>();
        var noon=TimeSpan.FromHours(12);
        if(!Matches(triggered,"code",open,false,noon,jobs)||Matches(triggered,"edge",open,false,noon,jobs))throw new Exception("Focus");
        triggered.trigger=1;if(!Matches(triggered,"edge",open,false,noon,jobs))throw new Exception("Open");
        triggered.trigger=2;if(!Matches(triggered,"code",open,true,noon,jobs)||Matches(triggered,"code",open,false,noon,jobs))throw new Exception("Full screen");
        if(!TimeRange("22:00","06:00",TimeSpan.FromHours(4))||TimeRange("22:00","06:00",noon)||TimeRange("12:00","13:00",TimeSpan.FromHours(13)))throw new Exception("Time range");
        jobs.Add(new AgentRun{started=10,ended=0,name="Codex",last=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()});
        triggered.trigger=4;triggered.app="Codex";
        if(!Matches(triggered,"",open,false,noon,jobs))throw new Exception("Agents");
        var initial=flows;
        flows=new Flows();flows.rules.Add(new Flow{enabled=true,trigger=5,app="Codex",chime=true});
        jobs[0].outcome="succeeded";jobs[0].ended=20;
        if(!OnCompletion(jobs))throw new Exception("Completion");
        var serializer=new JavaScriptSerializer();
        var rules=new Flows();
        rules.rules.Add(new Flow{label="Primeira",enabled=true,trigger=3,start="20:00",end="06:00"});
        rules.rules.Add(new Flow{label="Segunda",enabled=true,trigger=1,app="code"});
        rules=serializer.Deserialize<Flows>(serializer.Serialize(rules));
        if(FirstMatching(rules.rules,"",open,false,TimeSpan.FromHours(2),jobs).label!="Primeira"||FirstMatching(rules.rules,"",open,false,noon,jobs).label!="Segunda")throw new Exception("Prioridade");
        rules.rules[0].enabled=false;
        if(FirstMatching(rules.rules,"",open,false,TimeSpan.FromHours(2),jobs).label!="Segunda")throw new Exception("Desativada");
        var baseline=serializer.Serialize(opt)+serializer.Serialize(cfg)+serializer.Serialize(hidden);
        for(int n=1;n<environments.Length;n++){
            SetManual(n);
            if((n==3)==w.IsVisible)throw new Exception("Cinema visibility");
            if(quiet&&shelf!=null)throw new Exception("Dock visibility");
        }
        SetManual(0);
        if(!w.IsVisible||baseline!=serializer.Serialize(opt)+serializer.Serialize(cfg)+serializer.Serialize(hidden))throw new Exception("Restore");
        flows=initial;manualMode=-1;lastAction="Nenhuma regra executada nesta sessão.";
        return "profiles+triggers+restore OK";
    }
}

