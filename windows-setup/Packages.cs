using System;
using System.IO;
using System.Diagnostics;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;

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
    public static string Runtime {get {return Path.Combine(Local,@"Programs\Director AI Runtime\26.15.1");}}
    public string Winget,RuntimeDir;
    public Func<ProcessStartInfo,int> Execute;
    public Func<Tools> Scan;
    public static Packages Windows() {
        return new Packages {
            Winget=Path.Combine(Local,@"Microsoft\WindowsApps\winget.exe"),
            RuntimeDir=Runtime, Scan=Tools.Scan,
            Execute=info=>{using(var p=Process.Start(info)){p.WaitForExit();return p.ExitCode;}}
        };
    }
    public static bool Matches(string path,string expected) {
        using(var stream=File.OpenRead(path))
        using(var sha=SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant()==expected;
    }
    static bool Arm {get {return String.Equals(Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE"),"ARM64",StringComparison.OrdinalIgnoreCase);}}
    public static string Hash {get {return Arm?"149eaec8839d431e279706dd85edb1d3405571a1f70b40cea217ee6500929ba4":"b1ace379282a421fdd144e7b4b6870bec23daba268f8919e3405b307d7c5500e";}}
    public static void Publish(string temp,string target,string hash,CancellationToken token) {
        if(!Matches(temp,hash)) throw new InvalidDataException("Node.js verification failed.");
        token.ThrowIfCancellationRequested();
        File.Move(temp,target);
    }
    void FetchNode(CancellationToken token) {
        Directory.CreateDirectory(RuntimeDir);
        string temp=Path.Combine(RuntimeDir,Guid.NewGuid().ToString("N")+".part");
        try {
            var url="https://nodejs.org/dist/v26.15.1/win-"+(Arm?"arm64":"x64")+"/node.exe";
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            var request=(HttpWebRequest)WebRequest.Create(url);
            request.AllowAutoRedirect=false;
            request.Timeout=30000;
            request.ReadWriteTimeout=30000;
            using(token.Register(request.Abort))
            using(var response=(HttpWebResponse)request.GetResponse())
            using(var input=response.GetResponseStream())
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write)) {
                if(response.StatusCode!=HttpStatusCode.OK) throw new IOException("Download unavailable.");
                byte[] buf=new byte[65536];
                int count;
                while((count=input.Read(buf,0,buf.Length))>0) {
                    token.ThrowIfCancellationRequested();
                    if(output.Length+count>200000000) throw new IOException("Unexpected download size.");
                    output.Write(buf,0,count);
                }
            }
            Publish(temp,Path.Combine(RuntimeDir,"node.exe"),Hash,token);
        } finally {File.Delete(temp);}
    }
    public ProcessStartInfo Command(string package) {
        string id=package==Git?"Git.Git":package==Claude?"Anthropic.ClaudeCode":package==Codex?"OpenAI.Codex":null;
        if(id==null) throw new ArgumentException("Unknown package");
        return new ProcessStartInfo(Winget,"install --id "+id+" --exact --source winget --scope user"+(package==Git?" --interactive":"")) {
            UseShellExecute=false, CreateNoWindow=false,WorkingDirectory=Path.GetDirectoryName(Winget)
        };
    }
    public Tools Install(string package,string provider,bool consent,CancellationToken token) {
        if(!consent || package==null) throw new InvalidOperationException("Consent required");
        token.ThrowIfCancellationRequested();
        var current=Scan();
        if(Next(current,provider)!=package) return current;
        token.ThrowIfCancellationRequested();
        if(package==Node) FetchNode(token);
        else {
            int exit=Execute(Command(package));
            if(exit!=0) throw new IOException("WinGet returned 0x"+exit.ToString("X8"));
        }
        return Scan();
    }
}
