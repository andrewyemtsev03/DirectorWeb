using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using System.Threading;

class Checks : Setup {
    bool registered, fail;
    protected override void Register(bool remove) {
        registered=!remove;
        if(!remove && fail) throw new IOException("fixture");
    }
    protected override bool Registered(){return registered;}
    static void Assert(bool ok,string name) {
        if(!ok) throw new Exception(name);
        Console.WriteLine("PASS "+name);
    }
    static void Rejected(Action action,string name) {
        try {action();} catch(IOException){Assert(true,name);return;}
        catch(InvalidDataException){Assert(true,name);return;}
        throw new Exception(name);
    }
    static void Capture(Window w,string page) {
        using(var b=new Bitmap(w.ClientSize.Width,w.ClientSize.Height)) {
            using(var g=Graphics.FromImage(b)) {
                g.Clear(w.BackColor);
                foreach(Control c in w.Controls) {
                    using(var child=new Bitmap(c.Width,c.Height)) {
                        c.DrawToBitmap(child,c.ClientRectangle);
                        g.DrawImageUnscaled(child,c.Location);
                    }
                }
            }
            b.Save(page+".png",System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    static void NodeCheck(string node,string root,string args,bool success) {
        var info=new Tools{Node=node,Search=""}.StartInfo(root);
        info.Arguments=args;
        info.EnvironmentVariables.Clear();
        info.EnvironmentVariables["SystemRoot"]=Environment.GetEnvironmentVariable("SystemRoot");
        foreach(string name in new[]{"USERPROFILE","HOME","TMP","TEMP","APPDATA","LOCALAPPDATA"})
            info.EnvironmentVariables[name]=root;
        using(var proc=System.Diagnostics.Process.Start(info)) {
            if(!proc.WaitForExit(10000)) {proc.Kill();proc.WaitForExit();throw new Exception("Fixture timeout");}
            if((proc.ExitCode==0)!=success) throw new Exception(args);
        }
    }
    [STAThread] static int Main(string[] args) {
        try {
            Application.EnableVisualStyles();
            Self=Path.GetFullPath("Director-AI-Setup.exe");
            var candidate=Assembly.LoadFile(Self);
            using(var s=candidate.GetManifestResourceStream("payload")) Verify(s);
            Assert(candidate.EntryPoint.DeclaringType.Name=="Setup","candidate entry point and embedded digest");
            string tmp=Path.GetFullPath(".cache\\test "+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            var a=new Checks{Root=Path.Combine(tmp,"Programs","Director AI"),Menu=Path.Combine(tmp,"Start","Director AI.lnk"),Desktop=Path.Combine(tmp,"Desktop","Director AI.lnk")};
            string entry=Path.Combine(tmp,@"server\main.js");
            Directory.CreateDirectory(Path.GetDirectoryName(entry));
            File.WriteAllText(entry,"process.exit(process.argv[2]==='--hidden' && process.env.LOCALAPPDATA===process.cwd() ? 0 : 1)");
            NodeCheck(args[0],tmp,new Tools{Node=args[0],Search=""}.StartInfo(tmp).Arguments,true);
            File.WriteAllText(entry,"process.exit(7)");
            NodeCheck(args[0],tmp,@"server\main.js --hidden",false);
            Console.WriteLine("PASS isolated Node fixture success and failure exits");
            var files=Payload();
            Assert(files.ContainsKey(@"server\main.js") && files.ContainsKey(@"web\index.html") && files.ContainsKey("package.json"),"release entry points");
            string scripts=String.Join("\n",files.Where(f=>f.Key.StartsWith("server\\")).Select(f=>Encoding.UTF8.GetString(f.Value)));
            Assert(!scripts.Contains("Start Director.bat") && !scripts.Contains("-ExecutionPolicy") && scripts.Contains("relaunchCommand: "+(char)96+"\"$"+"{path.join(root, 'Director AI.exe')}\"") && scripts.Contains("$start = '\"{0}\"' -f $env:DIRECTOR_START"),"native relaunch and Windows policy");
            Rejected(()=>Verify(new MemoryStream(new byte[8])),"tampered payload");
            foreach(string s in new[]{"../escape","Director-AI/../escape","Director-AI/C:/a","Director-AI/..\\x","Director-AI//root"}) Rejected(()=>Relative(s),"reject "+s);
            var missing=Tools.Detect(new[]{tmp},p=>22);
            foreach(string f in new[]{"node.exe","git.exe","codex.cmd"}) File.WriteAllText(Path.Combine(tmp,f),"fixture");
            var old=Tools.Detect(new[]{tmp},p=>21);
            Assert(!missing.Ready && !missing.OldNode && old.OldNode && !old.Ready,"missing tools and old Node");
            var ready=Tools.Detect(new[]{tmp},p=>22);
            var launch=ready.StartInfo(a.Root);
            Assert(ready.Ready && launch.WorkingDirectory==a.Root && launch.CreateNoWindow && !launch.UseShellExecute && launch.Arguments==@"server\main.js --hidden","Codex and hidden launch arguments");
            File.Delete(Path.Combine(tmp,"codex.cmd"));
            var neither=Tools.Detect(new[]{tmp},p=>22);
            Assert(!neither.Ready,"missing provider");
            File.WriteAllText(Path.Combine(tmp,"claude.exe"),"fixture");
            Assert(Tools.Detect(new[]{tmp},p=>22).Ready,"Claude alone");
            int calls=0,code=0;
            Tools state=neither;
            string command="";
            var fake=new Packages{Winget=Path.Combine(tmp,"winget.exe"),RuntimeDir=tmp,Scan=()=>state,
                Execute=info=>{
                    calls++;
                    command=info.Arguments;
                    if(code==0) state=ready;
                    return code;
                }};
            var token=CancellationToken.None;
            try {fake.Install(Packages.Codex,"ChatGPT",false,token);throw new Exception("consent");}
            catch(InvalidOperationException) {}
            try {fake.Install(Packages.Codex,"ChatGPT",true,new CancellationToken(true));throw new Exception("cancel");}
            catch(OperationCanceledException) {}
            fake.Install(Packages.Claude,"ChatGPT",true,token);
            Assert(calls==0,"no command without consent, after cancellation or for unchosen provider");
            code=1602;
            Rejected(()=>fake.Install(Packages.Codex,"ChatGPT",true,token),"mock installer cancelled");
            code=1;
            Rejected(()=>fake.Install(Packages.Codex,"ChatGPT",true,token),"mock package failure");
            code=0;
            Assert(fake.Install(Packages.Codex,"ChatGPT",true,token)==ready && command=="install --id OpenAI.Codex --exact --source winget --scope user","retry and rescan Codex");
            fake.Install(Packages.Codex,"ChatGPT",true,token);
            Assert(calls==3,"skip already detected package");
            state=neither;
            fake.Install(Packages.Claude,"Claude",true,token);
            Assert(command=="install --id Anthropic.ClaudeCode --exact --source winget --scope user","Claude only");
            var noGit=new Tools{Node=ready.Node};
            state=noGit;
            fake.Install(Packages.Git,null,true,token);
            Assert(command=="install --id Git.Git --exact --source winget --scope user --interactive","Git interactive user scope");
            string part=Path.Combine(tmp,"sample.part"), target=Path.Combine(tmp,"verified.bin");
            File.WriteAllText(part,"abc");
            Rejected(()=>Packages.Publish(part,target,Packages.Hash,token),"reject wrong Node hash");
            const string digest="ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
            try {Packages.Publish(part,target,digest,new CancellationToken(true));} catch(OperationCanceledException) {}
            Assert(!File.Exists(target),"cancel before publishing runtime");
            Packages.Publish(part,target,digest,token);
            Assert(File.Exists(target),"publish matching fixture only");
            using(var w=new Window(a,fake)) {
                w.Welcome();Capture(w,"install");
                w.ShowTools(noGit,false);Capture(w,"fallback");
                File.WriteAllText(fake.Winget,"fixture");
                w.ShowTools(noGit,false);Capture(w,"git");
                w.Offer(noGit,Packages.Git,"Installation stopped. Check your connection or retry. WinGet returned 0x00000001");Capture(w,"retry");
                using(var cancel=new CancellationTokenSource()){w.ProgressPage(Packages.Git,cancel);Capture(w,"progress");}
                w.ShowTools(missing,false);Capture(w,"tools");
                w.ShowTools(old,false);Capture(w,"update");
                w.ShowTools(neither,false);Capture(w,"choice");
                w.SelectProvider(neither,"ChatGPT");Capture(w,"provider");
                w.SelectProvider(ready,"Claude");
                Assert(w.AcceptButton==null && w.Controls.OfType<Button>().Any(b=>b.Text=="Install Claude Code"),"other provider cannot satisfy selected guide");
                w.ShowTools(Tools.Detect(new[]{tmp},p=>22),false);
                Assert(w.AcceptButton.ToString().Contains("Open Director AI"),"selected Claude detected on recheck");
                w.SelectProvider(ready,"ChatGPT");
                w.ShowTools(ready,false);Capture(w,"open");
                w.UninstallPage();Capture(w,"remove");
            }
            Assert(calls==5,"rendering and choosing providers ran no commands");
            a.fail=true;
            Rejected(()=>a.Install(true),"registration failure");
            Assert(!a.registered && !Directory.Exists(a.Root) && !File.Exists(a.Menu) && !File.Exists(a.Desktop),"rollback");
            a.fail=false;
            a.Install(true);
            foreach(var f in files.Keys.Where(f=>f.StartsWith("server\\") && (f.EndsWith(".js") || f.EndsWith(".cjs"))))
                NodeCheck(args[0],a.Root,"--check "+f,true);
            Console.WriteLine("PASS packaged server syntax");
            Assert(a.registered && File.Exists(a.Menu) && File.Exists(a.Desktop) && files.All(f=>File.ReadAllBytes(Path.Combine(a.Root,f.Key)).SequenceEqual(f.Value)),"all "+files.Count+" files and both shortcut files");
            Rejected(()=>a.Install(false),"duplicate installation");
            using(File.Open(a.Launcher,FileMode.Open,FileAccess.Read,FileShare.None))
                Rejected(()=>a.Remove(),"locked launcher");
            a.Remove();
            Assert(!a.registered && !Directory.Exists(a.Root) && !File.Exists(a.Menu) && !File.Exists(a.Desktop),"clean removal");
            a.Install(false);
            Assert(!File.Exists(a.Desktop),"desktop opt out");
            Directory.CreateDirectory(Path.Combine(tmp,@"Director\app"));
            Directory.CreateDirectory(Path.Combine(tmp,"project.crew"));
            string[] keep={Path.Combine(tmp,@"Director\app\data.txt"),Path.Combine(tmp,@"project.crew\work.txt"),Path.Combine(tmp,"project.txt"),Path.Combine(a.Root,"notes.txt"),Path.Combine(a.Root,"README.md")};
            foreach(string p in keep) File.WriteAllText(p,"keep");
            a.Remove();
            Assert(keep.All(p=>File.ReadAllText(p)=="keep") && !a.Installed,"retain project, unknown and changed files");
            if(Path.GetDirectoryName(tmp)==Path.GetFullPath(".cache")) Directory.Delete(tmp,true);
            return 0;
        } catch(Exception e) {Console.Error.WriteLine(e);return 1;}
    }
}
