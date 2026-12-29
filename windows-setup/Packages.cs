using System;
using System.IO;
using System.Diagnostics;
using System.Threading;

class Packages {
    public const string Node="Node.js LTS", Git="Git for Windows", Claude="Claude Code", Codex="Codex CLI";
    public static string Next(Tools t,string provider) {
        if(t.Node==null) return Node;
        if(t.Git==null) return Git;
        if(provider=="Claude" && t.Claude==null) return Claude;
        if(provider=="ChatGPT" && t.Codex==null) return Codex;
        return null;
    }
    public static string Local {get {return Setup.Folder(Environment.SpecialFolder.LocalApplicationData);}}
    public static string Runtime {get {return Path.Combine(Local,@"Programs\Director AI Runtime");}}
    public string Winget;
    public Func<ProcessStartInfo,int> Execute;
    public Func<CancellationToken,Tools> Scan;
    public Action<CancellationToken,Action<string>> Fetch;
    public static Packages Windows() {
        return new Packages {
            Winget=Path.Combine(Local,@"Microsoft\WindowsApps\winget.exe"),
            Fetch=(token,progress)=>PrivateRuntime.Native(Runtime).Install(token,progress), Scan=Tools.Scan,
            Execute=info=>{using(var p=Process.Start(info)){p.WaitForExit();return p.ExitCode;}}
        };
    }
    public ProcessStartInfo Command(string package) {
        string id=package==Git?"Git.Git":package==Claude?"Anthropic.ClaudeCode":package==Codex?"OpenAI.Codex":null;
        if(id==null) throw new ArgumentException("Unknown package");
        return new ProcessStartInfo(Winget,"install --id "+id+" --exact --source winget --scope user"+(package==Git?" --interactive":"")) {
            UseShellExecute=false, CreateNoWindow=false,WorkingDirectory=Path.GetDirectoryName(Winget)
        };
    }
    public Tools Install(string package,string provider,bool consent,CancellationToken token,Action<string> progress=null) {
        if(!consent || package==null) throw new InvalidOperationException("Consent required");
        token.ThrowIfCancellationRequested();
        var current=Scan(token);
        if(Next(current,provider)!=package) return current;
        token.ThrowIfCancellationRequested();
        if(package==Node) Fetch(token,progress);
        else {
            int exit=Execute(Command(package));
            if(exit!=0) throw new IOException("WinGet returned 0x"+exit.ToString("X8"));
        }
        // Publication has committed. A late cancel cannot undo it.
        return Scan(CancellationToken.None);
    }
}
