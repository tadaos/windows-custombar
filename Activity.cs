using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Globalization;
using System.Runtime.InteropServices;
using Map=System.Collections.Generic.Dictionary<string,object>;

sealed class AgentRun {
    public string name,id,folder="",outcome="";
    public long tokens,started,ended,last;
    public double cost;
    public bool archive;
    public bool Busy { get{return !archive&&started>ended&&last>DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()-1800000;} }
    public string State {get{
        if(archive)return "Histórico salvo";
        if(Busy)return "Em execução";
        if(started>ended)return "Sem atualização";
        if(outcome=="succeeded")return "Concluída";
        if(outcome=="interrupted")return "Interrompida";
        if(outcome=="failed")return "Com erro";
        return "Registro local";
    }}
    public string When {get{return DateTimeOffset.FromUnixTimeMilliseconds(last).ToLocalTime().ToString("dd/MM · HH:mm");}}
}

static class Activity {
    static string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    static string root=Path.Combine(Environment.GetEnvironmentVariable("CODEX_HOME")??Path.Combine(home,".codex"),"sessions");
    static readonly Dictionary<string,AgentRun> cached=new Dictionary<string,AgentRun>();
    static readonly Dictionary<string,long> lengths=new Dictionary<string,long>();
    static readonly Regex evt=new Regex("^\\{\"timestamp\":\"([^\"]+)\",(?:\"ordinal\":[0-9]+,)?\"type\":\"event_msg\",\"payload\":\\{\"type\":\"(task_started|task_complete|turn_aborted|token_count)\"",RegexOptions.Compiled);
    public static void ReadEvent(AgentRun run,string line){
        var m=evt.Match(line);if(!m.Success)return;
        DateTimeOffset at;
        if(!DateTimeOffset.TryParse(m.Groups[1].Value,CultureInfo.InvariantCulture,DateTimeStyles.None,out at))return;
        long ms=at.ToUnixTimeMilliseconds();
        run.last=Math.Max(run.last,ms);
        switch(m.Groups[2].Value){
            case "task_started":run.started=ms;run.outcome="";break;
            case "task_complete":run.ended=ms;run.outcome="succeeded";break;
            case "turn_aborted":run.ended=ms;run.outcome="interrupted";break;
            case "token_count":
                var total=Regex.Match(line,"\"total_token_usage\":\\{[^}]*?\"total_tokens\":(\\d+)");
                if(total.Success)long.TryParse(total.Groups[1].Value,out run.tokens);
                break;
        }
    }
    static List<FileInfo> files=new List<FileInfo>();
    static DateTime discover;
    static IEnumerable<AgentRun> Codex(){
        if(DateTime.UtcNow>=discover){
            var found=new List<FileInfo>();
            for(int i=0;i<16;i++){
                var path=Path.Combine(root,DateTime.Today.AddDays(1-i).ToString("yyyy/MM/dd",CultureInfo.InvariantCulture));
                if(Directory.Exists(path))found.AddRange(new DirectoryInfo(path).EnumerateFiles("rollout-*.jsonl"));
            }
            files=found.OrderByDescending(f=>f.LastWriteTimeUtc).Take(24).ToList();
            foreach(var old in cached.Keys.Where(k=>!files.Any(f=>f.FullName==k)).ToList()){cached.Remove(old);lengths.Remove(old);}
            discover=DateTime.UtcNow.AddSeconds(12);
        }
        foreach(var f in files){
            string file=f.FullName;
            AgentRun old;
            try{
                f.Refresh();if(!f.Exists)continue;
                if(cached.TryGetValue(file,out old)&&lengths[file]==f.Length)continue;
                using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                    long size=stream.Length;
                    var item=new AgentRun{name="Codex",id=file};
                    long offset=0;
                    if(old!=null&&size>=lengths[file]){
                        offset=lengths[file];item.folder=old.folder;item.started=old.started;item.ended=old.ended;item.last=old.last;item.outcome=old.outcome;item.tokens=old.tokens;
                    }else{
                        byte[] start=new byte[8192];int n=stream.Read(start,0,start.Length);
                        var cwd=Regex.Match(Encoding.UTF8.GetString(start,0,n),@"""cwd"":(""(?:\\.|[^""\\])*"")");
                        if(cwd.Success)item.folder=new JavaScriptSerializer().Deserialize<string>(cwd.Groups[1].Value);
                    }
                    // Only keep a short prefix per event. Skip prompts, tool results and message text.
                    stream.Position=offset;long committed=offset;
                    byte[] bytes=new byte[32768];int count=0;byte[] prefix=new byte[1800];
                    while(stream.Position<size){
                        int read=stream.Read(bytes,0,(int)Math.Min(bytes.Length,size-stream.Position));if(read<=0)break;
                        int j=0;
                        while(j<read){
                            int end=Array.IndexOf(bytes,(byte)10,j,read-j);
                            int take=Math.Min(prefix.Length-count,(end<0?read:end)-j);
                            if(take>0){Buffer.BlockCopy(bytes,j,prefix,count,take);count+=take;}
                            if(end<0)break;
                            if(count>60)ReadEvent(item,Encoding.UTF8.GetString(prefix,0,count));
                            count=0;j=end+1;committed=stream.Position-read+j;
                        }
                    }
                    cached[file]=item;lengths[file]=committed;
                }
            }catch(Exception){continue;}
        }
        return cached.Values.Where(r=>r.last>0).ToArray();
    }
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_open_v2(byte[] file,out IntPtr db,int flags,IntPtr vfs);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_close(IntPtr db);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_prepare_v2(IntPtr db,byte[] sql,int size,out IntPtr stmt,IntPtr tail);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_step(IntPtr s);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_finalize(IntPtr s);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]static extern IntPtr sqlite3_column_text16(IntPtr s,int i);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]static extern long sqlite3_column_int64(IntPtr s,int i);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]static extern double sqlite3_column_double(IntPtr s,int i);
    static void OpenCode(List<AgentRun> result,bool archive=false){
        string file=Path.Combine(home,@".local\share\opencode\opencode.db");
        if(!File.Exists(file))return;
        IntPtr db=IntPtr.Zero,s=IntPtr.Zero;
        try{
            string source=archive?new Uri(file).AbsoluteUri+"?mode=ro&immutable=1":file;
            if(sqlite3_open_v2(Encoding.UTF8.GetBytes(source+"\0"),out db,archive?65:1,IntPtr.Zero)!=0)return;
            const string sql="SELECT id,directory,time_busy,time_idle,idle_outcome,time_updated,tokens_input+tokens_output+tokens_cache_read+tokens_cache_write,cost FROM session_v2 WHERE time_archived IS NULL ORDER BY time_updated DESC LIMIT 24";
            int rc=sqlite3_prepare_v2(db,Encoding.UTF8.GetBytes(sql+"\0"),-1,out s,IntPtr.Zero);
            if(rc!=0){
                if(!archive && rc==14)OpenCode(result,true);
                return;
            }
            while(sqlite3_step(s)==100){
                var a=new AgentRun{archive=archive,name="OpenCode",id=Marshal.PtrToStringUni(sqlite3_column_text16(s,0)),folder=Marshal.PtrToStringUni(sqlite3_column_text16(s,1))??"",started=sqlite3_column_int64(s,2),ended=sqlite3_column_int64(s,3),outcome=Marshal.PtrToStringUni(sqlite3_column_text16(s,4)),last=sqlite3_column_int64(s,5),tokens=sqlite3_column_int64(s,6),cost=sqlite3_column_double(s,7)};
                a.last=Math.Max(a.last,Math.Max(a.started,a.ended));if(a.last>0)result.Add(a);
            }
        }finally{if(s!=IntPtr.Zero)sqlite3_finalize(s);if(db!=IntPtr.Zero)sqlite3_close(db);}
    }
    static DateTime nextHistory;
    static List<AgentRun> history=new List<AgentRun>();
    static void Recent(string app,string dir,string mask){
        try{
            var rootDir=new DirectoryInfo(Path.Combine(home,dir));
            if(!rootDir.Exists)return;
            var filesInScope=app=="GitHub Copilot"?rootDir.EnumerateDirectories().Select(d=>new DirectoryInfo(Path.Combine(d.FullName,"chatSessions"))).Where(d=>d.Exists).SelectMany(d=>d.EnumerateFiles(mask)):rootDir.EnumerateFiles(mask,SearchOption.AllDirectories);
            var f=filesInScope.OrderByDescending(x=>x.LastWriteTimeUtc).FirstOrDefault();
            if(f!=null)history.Add(new AgentRun{name=app,id=f.FullName,last=new DateTimeOffset(f.LastWriteTimeUtc).ToUnixTimeMilliseconds()});
        }catch(Exception){}
    }
    public static List<AgentRun> Read(){
        var result=new List<AgentRun>();
        try{result.AddRange(Codex());}catch(Exception){}
        try{OpenCode(result);}catch(Exception){}
        if(DateTime.UtcNow>=nextHistory){
            history.Clear();
            Recent("Cursor",@".cursor\projects","*.jsonl");
            Recent("Antigravity",@".gemini\antigravity\conversations","*.pb");
            Recent("Antigravity",@".gemini\antigravity-ide\conversations","*.pb");
            Recent("GitHub Copilot",@"AppData\Roaming\Code\User\workspaceStorage","*.json*");
            nextHistory=DateTime.UtcNow.AddMinutes(2);
        }
        return result.Concat(history).OrderByDescending(a=>a.last).ToList();
    }
}



