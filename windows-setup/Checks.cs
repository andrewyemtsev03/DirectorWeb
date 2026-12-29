using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using System.Threading;

class Checks : Setup {
    System.Collections.Generic.Dictionary<string,object> record;
    bool registered {get{return record!=null;}}
    string fail;
    int moved;
    protected override void SaveGuide(string name) {record[name]=1;}
    protected override void Write(System.Collections.Generic.Dictionary<string,object> value) {
        record=value;
        if(fail=="write") {fail=null;throw new IOException("fixture");}
    }
    protected override System.Collections.Generic.Dictionary<string,object> Read() {
        return record==null?null:new System.Collections.Generic.Dictionary<string,object>(record);
    }
    protected override void MoveAside(string path,string backup) {
        if(fail=="move" && ++moved==4) throw new IOException("fixture");
        base.MoveAside(path,backup);
    }
    protected override void CreateLink(string path) {
        base.CreateLink(path);
        if(fail=="link") throw new IOException("fixture");
    }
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
            var a=new Checks{Data=Path.Combine(tmp,"Director"),Root=Path.Combine(tmp,"Programs","Director AI"),Menu=Path.Combine(tmp,"Start","Director AI.lnk"),Desktop=Path.Combine(tmp,"Desktop","Director AI.lnk")};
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
            foreach(string s in new[]{"../escape","Director-AI/../escape","Director-AI/C:/a","Director-AI/..\\x","Director-AI//root","Director-AI/CON.txt","Director-AI/a./b"}) Rejected(()=>Relative(s),"reject "+s);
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
                w.Maintenance(Release);Capture(w,"repair");
                w.Maintenance(new Version("2.1.3"));Capture(w,"upgrade");
                w.UninstallPage();Capture(w,"remove");
            }
            Assert(calls==5,"rendering and choosing providers ran no commands");
            string safe=a.Root;
            a.Root=Path.Combine(args[1],"Director AI");
            Rejected(()=>a.Install(false),"reject junction ancestor");
            a.Root=safe;
            a.fail="write";
            Rejected(()=>a.Install(true),"registration failure");
            Assert(!a.registered && !Directory.Exists(a.Root) && !File.Exists(a.Menu) && !File.Exists(a.Desktop),"rollback");
            a.fail=null;
            a.Install(true);
            foreach(var f in files.Keys.Where(f=>f.StartsWith("server\\") && (f.EndsWith(".js") || f.EndsWith(".cjs"))))
                NodeCheck(args[0],a.Root,"--check "+f,true);
            Console.WriteLine("PASS packaged server syntax");
            Assert(a.registered && File.Exists(a.Menu) && File.Exists(a.Desktop) && files.All(f=>File.ReadAllBytes(Path.Combine(a.Root,f.Key)).SequenceEqual(f.Value)),"all "+files.Count+" files and both shortcut files");
            using(var w=new Window(a,fake)) {
                w.ShowTools(ready,true);
                Assert(!w.AutoLaunch && w.Controls.OfType<Label>().Any(l=>l.Text.Contains("Sign in next to ChatGPT")),"first relaunch explains login");
                a.MarkGuided("ChatGPT");
                w.ShowTools(ready,true);
                Assert(w.AutoLaunch && !a.Guided("Claude"),"successful launch skips repeated guide per assistant");
            }
            string run=Path.Combine(a.Data,"running.json");
            Directory.CreateDirectory(a.Data);
            File.WriteAllText(run,"{\"pid\":"+System.Diagnostics.Process.GetCurrentProcess().Id+"}");
            Rejected(()=>a.Remove(),"live detached PID");
            Rejected(()=>a.Change(Release,false),"live PID prevents repair");
            File.WriteAllText(run,"{\"pid\":2147483647}");
            using(File.Create(Path.Combine(a.Data,"director.log"))) Rejected(()=>a.Remove(),"server startup log locked");
            var snapshot=a.Read();
            a.record["InstallLocation"]=tmp;
            Rejected(()=>a.Remove(),"wrong registration");
            a.record=a.Read();
            a.record["InstallLocation"]=a.Root;
            a.record["DisplayVersion"]="9.0.0";
            Rejected(()=>a.Change(Release,false),"downgrade");
            a.record=snapshot;
            var menuBytes=File.ReadAllBytes(a.Menu);
            foreach(string stage in new[]{"move","write"}) {
                a.fail=stage;
                Rejected(()=>a.Remove(),"remove failure "+stage);
                Assert(a.registered && File.Exists(a.Desktop) && File.ReadAllBytes(a.Menu).SequenceEqual(menuBytes) &&
                    files.All(p=>File.ReadAllBytes(Path.Combine(a.Root,p.Key)).SequenceEqual(p.Value)),"full rollback "+stage);
            }
            string missingFile=Path.Combine(a.Root,"web","index.html");
            File.Delete(missingFile);
            File.Delete(a.Menu);
            a.fail="link";
            Rejected(()=>a.Change(Release,false),"shortcut save failure");
            Assert(!File.Exists(missingFile) && !File.Exists(a.Menu) && a.registered,"repair rollback");
            a.fail=null;
            a.Change(Release,false);
            Assert(File.Exists(missingFile) && File.Exists(a.Menu) && a.Guided("ChatGPT"),"repair missing app file and shortcut");
            string current=Self;
            Self=Path.GetFullPath(".cache/rebuild.exe");
            Assert(!File.ReadAllBytes(Self).SequenceEqual(files["Director AI.exe"]),"distinct build fixture");
            a.Change(Release,false);
            Assert(File.ReadAllBytes(a.Launcher).SequenceEqual(File.ReadAllBytes(Self)),"same version rebuild");
            Self=current;
            File.Delete(a.Launcher);
            a.Change(Release,false);
            Assert(a.Installed,"missing launcher restored");
            string prior=Path.GetFullPath(".cache/prior.exe");
            if(File.Exists(prior)) {
                File.Copy(prior,a.Launcher,true);
                a.record.Remove("DirectorManifest1");
                a.record.Remove("GuidedChatGPT");
                a.Change(Release,false);
                Assert(File.ReadAllBytes(a.Launcher).SequenceEqual(files["Director AI.exe"]),"legacy candidate migration");
            }
            var intact=a.Read();
            a.record["DirectorManifest1"]=(string)a.record["DirectorManifest1"]+"\n"+new string('0',64)+" ..\\project.txt";
            Rejected(()=>a.Remove(),"unsafe manifest path");
            a.record=intact;
            byte[] previous=Encoding.UTF8.GetBytes("fixture previous build");
            File.WriteAllBytes(a.Launcher,previous);
            Func<byte[],string> hash=b=>BitConverter.ToString(System.Security.Cryptography.SHA256.Create().ComputeHash(b)).Replace("-","");
            a.record["DirectorManifest1"]=((string)a.record["DirectorManifest1"]).Replace(hash(files["Director AI.exe"]),hash(previous));
            string page=Path.Combine(a.Root,@"web\index.html");
            File.WriteAllBytes(page,previous);
            a.record["DirectorManifest1"]=((string)a.record["DirectorManifest1"]).Replace(hash(files[@"web\index.html"]),hash(previous));
            string extra=Path.Combine(a.Root,"private.txt");
            File.WriteAllText(extra,"unchanged");
            a.record["DisplayVersion"]="2.1.3";
            a.fail="write";
            Rejected(()=>a.Change(new Version("2.1.3"),false),"upgrade registry failure");
            Assert(a.Previous().ToString()=="2.1.3" && File.ReadAllBytes(a.Launcher).SequenceEqual(previous) && File.ReadAllBytes(page).SequenceEqual(previous),"previous version restored");
            a.Change(a.Previous(),false);
            Assert(a.Previous()==Release && File.ReadAllBytes(a.Launcher).SequenceEqual(files["Director AI.exe"]),"upgrade to current");
            Assert(File.ReadAllBytes(page).SequenceEqual(files[@"web\index.html"]) && File.ReadAllText(extra)=="unchanged","upgrade updates package and retains unknown file");
            File.Delete(extra);
            Rejected(()=>a.Install(false),"duplicate installation");
            using(File.Open(a.Launcher,FileMode.Open,FileAccess.Read,FileShare.None))
                Rejected(()=>a.Remove(),"locked launcher");
            a.Remove();
            Assert(!a.registered && !Directory.Exists(a.Root) && !File.Exists(a.Menu) && !File.Exists(a.Desktop),"clean removal");
            File.WriteAllText(a.Menu,"foreign");
            Rejected(()=>a.Install(false),"foreign shortcut");
            Assert(!Directory.Exists(a.Root) && File.ReadAllText(a.Menu)=="foreign","collision leaves original untouched");
            File.Delete(a.Menu);
            a.Install(false);
            Assert(!File.Exists(a.Desktop),"desktop opt out");
            Directory.CreateDirectory(Path.Combine(tmp,@"Director\app"));
            Directory.CreateDirectory(Path.Combine(tmp,"project.crew"));
            string[] keep={Path.Combine(tmp,@"Director\app\data.txt"),Path.Combine(tmp,@"project.crew\work.txt"),Path.Combine(tmp,"project.txt"),Path.Combine(a.Root,"notes.txt"),Path.Combine(a.Root,"README.md")};
            foreach(string p in keep) File.WriteAllText(p,"keep");
            Rejected(()=>a.Change(Release,false),"edited package collision");
            File.AppendAllText(a.Menu,"custom");
            var edited=File.ReadAllBytes(a.Menu);
            a.Remove();
            Assert(File.ReadAllBytes(a.Menu).SequenceEqual(edited),"edited shortcut retained");
            Rejected(()=>a.Install(false),"retained folder blocks adoption");
            Assert(keep.All(p=>File.ReadAllText(p)=="keep") && !a.Installed,"retain project, unknown and changed files");
            if(Path.GetDirectoryName(tmp)==Path.GetFullPath(".cache")) Directory.Delete(tmp,true);
            return 0;
        } catch(Exception e) {Console.Error.WriteLine(e);return 1;}
    }
}
