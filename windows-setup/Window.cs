using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Threading;

class Tools {
    public string Node,Git,Claude,Codex,Search;
    public bool OldNode;
    public bool Ready {get {return Node!=null && Git!=null && (Claude!=null || Codex!=null);}}
    static bool Present(string path) {
        try {
            if(!File.Exists(path)) return false;
            using(var f=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) return f.Length>0;
        }
        catch(IOException) {return false;} catch(UnauthorizedAccessException) {return false;}
    }
    // Match the packaged platform.js resolveShim without executing provider commands.
    static bool Provider(string path) {
        if(!Present(path)) return false;
        if(path.EndsWith(".exe")) return true;
        try {
            if(new FileInfo(path).Length>65536) return false;
            foreach(System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(
                File.ReadAllText(path),@"%(?:~dp0|dp0%)\\?([^""%\r\n]+?\.(?:exe|js|cjs|mjs))",System.Text.RegularExpressions.RegexOptions.IgnoreCase)) {
                string rel=m.Groups[1].Value;
                if(!rel.Equals("node.exe",StringComparison.OrdinalIgnoreCase) && Present(Path.Combine(Path.GetDirectoryName(path),rel))) return true;
            }
        } catch(IOException) {} catch(UnauthorizedAccessException) {} catch(ArgumentException) {}
        return false;
    }
    static bool Complete(string bin) {
        foreach(string name in new[]{"npm","npx"}) {
            string shim=Path.Combine(bin,name+".cmd"),script=name+"-cli.js";
            if(!Present(shim) || new FileInfo(shim).Length>65536 ||
               File.ReadAllText(shim).IndexOf(script,StringComparison.OrdinalIgnoreCase)<0 ||
               !Present(Path.Combine(bin,@"node_modules\npm\bin",script))) return false;
        }
        return true;
    }
    static string External(string path,string root) {
        try {
            if(path.Length<=3 || path[1]!=':' || path[2]!='\\' || path.Contains(";")) return null;
            string dir=Path.GetFullPath(path).TrimEnd('\\');
            if(dir.Equals(root,StringComparison.OrdinalIgnoreCase) || dir.StartsWith(root+"\\",StringComparison.OrdinalIgnoreCase)) return null;
            return dir;
        } catch(Exception) {return null;}
    }
    public static Tools Detect(IEnumerable<string> paths,Func<string,int> major,string root=null,CancellationToken token=default(CancellationToken)) {
        var list=paths.Select(p=>External(p,root)).Where(p=>p!=null).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        Func<string,string> find=name=>list.SelectMany(p=>new[]{".exe",".cmd",".bat"}.Select(x=>Path.Combine(p,name+x))).FirstOrDefault(Provider);
        var t=new Tools{Git=find("git"),Claude=find("claude"),Codex=find("codex")};
        // Give resolved providers priority over broken shims earlier on PATH.
        var bins=new[]{t.Claude,t.Codex}.Where(p=>p!=null).Select(Path.GetDirectoryName);
        t.Search=String.Join(";",bins.Concat(list).Distinct(StringComparer.OrdinalIgnoreCase));
        foreach(string dir in list) {
            token.ThrowIfCancellationRequested();
            string node=Path.Combine(dir,"node.exe");
            if(!Present(node)) continue;
            try {
                if(major(node)<22) {t.OldNode=true;continue;}
                if(Complete(dir)) {t.Node=node;return t;}
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
        if(root!=null) {
            string bin=PrivateRuntime.Native(root).Detect(token);
            if(bin!=null) t.Node=Path.Combine(bin,"node.exe");
        }
        return t;
    }
    public static Tools Scan(CancellationToken token) {
        string path=Environment.GetEnvironmentVariable("Path",EnvironmentVariableTarget.Machine)+";"+
            Environment.GetEnvironmentVariable("Path",EnvironmentVariableTarget.User)+";"+Environment.GetEnvironmentVariable("Path")+
            @";%ProgramFiles%\nodejs;%ProgramFiles%\Git\cmd;%LOCALAPPDATA%\Programs\Git\cmd;%USERPROFILE%\.local\bin;%APPDATA%\npm;%LOCALAPPDATA%\Microsoft\WinGet\Links;%LOCALAPPDATA%\pnpm;%LOCALAPPDATA%\Volta\bin;%USERPROFILE%\.bun\bin;%USERPROFILE%\scoop\shims;%USERPROFILE%\.cargo\bin;%LOCALAPPDATA%\Programs\OpenAI\Codex\bin;%USERPROFILE%\.codex\bin;%USERPROFILE%\.claude\local";
        return Detect(Environment.ExpandEnvironmentVariables(path).Split(';').Select(p=>p.Trim(' ','"')),p=>FileVersionInfo.GetVersionInfo(p).FileMajorPart,Packages.Runtime,token);
    }
    public ProcessStartInfo StartInfo(string root) {
        var info=new ProcessStartInfo(Node,@"server\main.js --hidden"){WorkingDirectory=root,CreateNoWindow=true,UseShellExecute=false};
        info.EnvironmentVariables["PATH"]=PrivateRuntime.ChildPath(Path.GetDirectoryName(Node),Search);
        return info;
    }
}
class Window:Form {
    readonly Setup setup;
    readonly Color muted=Color.FromArgb(202,196,221);
    readonly Color violet=Color.FromArgb(216,170,255);
    readonly Font normal=new Font("Segoe UI",11);
    bool busy;
    readonly Packages packages;
    public Window(Setup app,Packages installer=null) {
        packages=installer??Packages.Windows();
        setup=app;
        Text="Director AI";
        Icon=Icon.ExtractAssociatedIcon(Setup.Self);
        BackColor=Color.FromArgb(16,12,29);
        ForeColor=Color.White;
        Font=normal;
        FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;
        AutoScaleMode=AutoScaleMode.None;
        ClientSize=new Size(574,482);
        FormClosing+=(s,e)=>e.Cancel=busy;
    }
    T Put<T>(T c,int x,int y,int w,int h) where T:Control {
        c.SetBounds(x,y,w,h);
        Controls.Add(c);
        return c;
    }
    void Say(string text,int y,int h,int size=11,bool bold=false,int x=36,int w=506) {
        Put(new Label{Text=text,UseMnemonic=false,ForeColor=bold?Color.White:muted,
            Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular)},x,y,w,h);
    }
    void Page(string title) {
        SuspendLayout();
        while(Controls.Count>0) Controls[0].Dispose();
        Put(new PictureBox{Image=Image.FromStream(Setup.Resource("mark")),SizeMode=PictureBoxSizeMode.Zoom},36,26,52,52);
        Say("Director AI",32,40,18,true,100,230);
        Say("WINDOWS    /    2.1.4",44,25,9,false,410,160);
        Put(new Panel{BackColor=Color.FromArgb(62,47,85)},36,98,502,1);
        Say(title,118,53,22,true);
    }
    void ActionBar(string label,Action click,string cancel="Close") {
        var primary=Put(new Button{Text=label,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(113,53,220),
            Font=new Font("Segoe UI",12,FontStyle.Bold)},36,400,334,48);
        primary.FlatAppearance.BorderColor=violet;
        primary.Click+=(s,e)=>Guard(click);
        var close=Put(new Button{Text=cancel,FlatStyle=FlatStyle.Flat},386,400,152,48);
        close.FlatAppearance.BorderColor=Color.FromArgb(90,76,113);
        close.Click+=(s,e)=>Close();
        CancelButton=close;
        AcceptButton=primary;
        ResumeLayout();
    }
    void Guard(Action action) {
        try {action();} catch(Exception e) {MessageBox.Show(this,e.Message,"Director AI",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    }
    void Result() {
        if(setup.Notice!=null) MessageBox.Show(this,setup.Notice,"Director AI");
    }
    public void Maintenance(Version prior) {
        string verb=prior==Setup.Release?"Repair":"Update";
        Page(verb+" Director AI");
        Say("Installed version "+prior+". Quit Director AI. Closing its window can leave work running in the background.",176,78);
        Say("Setup restores missing files and shortcuts. If a local change blocks the "+verb.ToLowerInvariant()+", setup will ask you to move that file aside. Your projects and settings stay in place.",268,115);
        ActionBar(verb+" Director AI",()=>{setup.Change(prior,false);Result();ToolsPage(false);},"Cancel");
    }
    public void Welcome() {
        Page("Install Director AI");
        Say("Set up Director AI for your Windows account. Find it in the Start menu whenever you want to begin.",176,64);
        var shortcut=Put(new CheckBox{Text="Also add a desktop shortcut",FlatStyle=FlatStyle.Standard},40,252,480,34);
        Say("Next, we can help you run the app, save project history and connect one assistant. You approve each extra download.",305,82);
        ActionBar("Install Director AI",()=>{setup.Install(shortcut.Checked);ToolsPage(false);},"Cancel");
    }
    void Guide(string label,string url,int x,int y,int width) {
        var link=Put(new LinkLabel{Text=label,LinkColor=violet,ActiveLinkColor=Color.White,VisitedLinkColor=violet},x,y,width,29);
        link.LinkClicked+=(s,e)=>Guard(()=>Process.Start(new ProcessStartInfo(url){UseShellExecute=true}));
    }
    internal void Checking() {
        Page("Checking your tools");
        Say("Looking for Node.js, npm, npx, Git and assistants. Verifying a private runtime can take a moment.",175,95);
        Put(new ProgressBar{Style=ProgressBarStyle.Marquee},38,284,496,12);
        AcceptButton=CancelButton=null;
        ResumeLayout();
    }
    public async void ToolsPage(bool auto) {
        if(busy) return;
        busy=true;
        Checking();
        try {
            var t=await Task.Run(()=>packages.Scan(CancellationToken.None));
            busy=false;
            ShowTools(t,auto);
        } catch(Exception) {
            busy=false;
            Page("Couldn’t check your tools");
            Say("Check that Windows can read the Director AI Runtime folder and your installed tools. Close other setup windows and try again.",175,110);
            ActionBar("Check again",()=>ToolsPage(false));
        }
    }

    internal bool AutoLaunch;
    string provider;
    void Choose(Tools t,string name,int x) {
        var button=Put(new Button{Text=name,FlatStyle=FlatStyle.Flat},x,248,240,46);
        button.FlatAppearance.BorderColor=violet;
        button.Click+=(s,e)=>SelectProvider(t,name);
    }
    internal void SelectProvider(Tools t,string name) {provider=name;ShowTools(t,false);}
    public void ShowTools(Tools t,bool auto) {
        string needed=Packages.Next(t,provider);
        if(needed!=null) {Offer(t,needed,null);return;}
        if(provider==null && (t.Claude==null)!=(t.Codex==null))
            provider=t.Claude!=null?"Claude":"ChatGPT";
        if(provider==null && auto && t.Ready) {
            if(setup.Guided("ChatGPT")) provider="ChatGPT";
            else if(setup.Guided("Claude")) provider="Claude";
        }
        if(provider==null) {
            Page("Choose one assistant");
            Say("Node.js and Git are ready. Choose the account you want help setting up. You only need one.",173,65);
            Choose(t,"ChatGPT",38);
            Choose(t,"Claude",296);
            Say("Choose the service you already use. You can review any missing software before installing it.",318,70);
            var close=Put(new Button{Text="Close",FlatStyle=FlatStyle.Flat},386,400,152,48);
            close.Click+=(s,e)=>Close();
            CancelButton=close;
            AcceptButton=null;
            ResumeLayout();
            return;
        }
        bool claude=provider=="Claude";
        bool found=claude?t.Claude!=null:t.Codex!=null;
        string tool=claude?"Claude Code":"Codex CLI";
        Page(found?"Ready to open":"Set up "+provider);
        if(found) {
            Say("Node.js, Git and "+tool+" were found. If you are already signed in, you can start a project.",173,57);
            Say("On the welcome screen, choose Sign in next to "+provider+". A command window starts the login for you. Follow the prompts there and in your browser.",235,80);
            Say("Choose Check again in Director AI. Hold Shift while opening Director AI to see this guide again.",314,46,11,true);
        }
        var change=Put(new LinkLabel{Text="Choose another assistant",LinkColor=violet},38,358,300,29);
        change.LinkClicked+=(s,e)=>SelectProvider(t,claude?"ChatGPT":"Claude");
        ActionBar(found?"Open Director AI":"Check again",()=>{if(found) Launch(null);else ToolsPage(false);});
        AutoLaunch=auto && found && setup.Guided(provider);
        if(AutoLaunch && Visible) Launch(t);
    }

    void Link(string label,int x,int w,Action click) {
        var l=Put(new LinkLabel{Text=label,LinkColor=violet},x,354,w,32);
        l.LinkClicked+=(s,e)=>Guard(click);
    }
    internal void Offer(Tools t,string item,string error) {
        bool node=item==Packages.Node, git=item==Packages.Git;
        bool available=node || File.Exists(packages.Winget);
        string url=node?"https://nodejs.org/en/download":git?"https://git-scm.com/install/windows":
            item==Packages.Claude?"https://code.claude.com/docs/en/setup":"https://developers.openai.com/codex/cli/";
        Page(node?"Run Director AI":git?"Save your project history":"Work with "+provider);
        Say(node?(t.OldNode?"Your copy of Node.js is too old. ":"")+"Director AI needs Node.js 22 or later with npm and npx. Install a private copy for your account.":
            git?"Director AI needs Git for Windows to create projects and keep versions you can return to.":
            "Install "+item+" to connect "+provider+" to Director AI. You can sign in when the app opens.",171,72);
        if(!available || error!=null) {
            Say(!available?"Windows Package Manager is unavailable. Use the official download page, then check again.":error,247,66);
            Guide("Official "+item+" page",url,38,317,492);
        } else {
            Say(node?"Setup downloads Node.js LTS from nodejs.org and verifies all its files. Your system version stays unchanged.":
                "Windows Package Manager will install "+item+" for your account. Review any prompts and required supporting packages in its window. No commands to type.",251,95);
        }
        if(available) Link("Check again",38,158,()=>ToolsPage(false));
        if(node) Guide("Node.js license","https://github.com/nodejs/node/blob/v26.15.1/LICENSE",217,354,230);
        if(!node && !git) Link("Switch assistant",217,240,()=>SelectProvider(t,provider=="Claude"?"ChatGPT":"Claude"));
        if(available) {
            ActionBar((error==null?"Install ":"Retry ")+item,()=>Prepare(item,t));
            AcceptButton=null;
        } else ActionBar("Check again",()=>ToolsPage(false));
    }
    Label stage;
    internal void ProgressPage(string item,CancellationTokenSource cancel) {
        Page("Installing "+item);
        stage=Put(new Label{ForeColor=muted,Text=item==Packages.Node?"Checking for an existing runtime…":"Review the Windows Package Manager window. You can decline prompts or cancel there. Setup will check for the tool when the window closes."},36,175,506,95);
        Put(new ProgressBar{Style=ProgressBarStyle.Marquee},38,284,496,12);
        if(item==Packages.Node) {
            var stop=Put(new Button{Text="Cancel download",FlatStyle=FlatStyle.Flat},36,400,240,48);
            stop.Click+=(s,e)=>{stop.Enabled=false;cancel.Cancel();};
            CancelButton=stop;
        } else CancelButton=null;
        AcceptButton=null;
        ResumeLayout();
    }
    async void Prepare(string item,Tools previous) {
        if(busy) return;
        busy=true;
        using(var cancel=new CancellationTokenSource()) {
            ProgressPage(item,cancel);
            Tools result=null;
            string error=null;
            try {
                var label=stage;
                IProgress<string> progress=new Progress<string>(message=>{if(!label.IsDisposed) label.Text=message;});
                result=await Task.Run(()=>packages.Install(item,provider,true,cancel.Token,progress.Report));
                if(Packages.Next(result,provider)==item) error="Installation finished but the tool was not found. Check again or reopen Director AI.";
            } catch(Exception ex) {
                error=cancel.IsCancellationRequested?"Download cancelled. You can try again.":
                    ex is InvalidDataException?"The file failed verification. Setup discarded it. Try again or use the official page.":
                    ex is System.Net.WebException?"Couldn’t download Node.js. Check your connection and try again.":
                    item==Packages.Node?"Check free space and folder permissions. Close other setup windows, then retry.":
                    ex.Message=="WinGet returned 0x00000642"?"Installation cancelled. You can try again.":
                    "Installation stopped. Check your connection or retry. "+(ex.Message.StartsWith("WinGet")?ex.Message:"");
            } finally {busy=false;}
            Guard(()=>{
                var current=result??previous;
                if(error!=null && Packages.Next(current,provider)==item) Offer(current,item,error);
                else ShowTools(current,false);
            });
        }
    }
    async void Launch(Tools tools) {
        if(busy) return;
        busy=true;
        Enabled=false;
        Text="Opening Director AI…";
        try {
            if(tools==null) {
                tools=await Task.Run(()=>packages.Scan(CancellationToken.None));
                if(Packages.Next(tools,provider)!=null) {
                    busy=false;Enabled=true;Text="Director AI";ShowTools(tools,false);return;
                }
            }
            var info=tools.StartInfo(setup.Root);
            await Task.Run(()=>{
                using(var p=Process.Start(info)) {
                    if(!p.WaitForExit(35000) || p.ExitCode!=0)
                        throw new IOException("Director AI did not confirm startup. Check Node.js and try again. See %LOCALAPPDATA%\\Director\\director.log for details.");
                }
            });
            try {setup.MarkGuided(provider);} catch(Exception) { /* Show the guide again if saving failed. */ }
            busy=false;
            Close();
        } catch(Exception e) {
            busy=false;Enabled=true;Text="Director AI";
            MessageBox.Show(this,e.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
    }
    public void UninstallPage() {
        Page("Remove Director AI?");
        Say("Quit Director AI. Use the app menu before continuing. This removes the app and its shortcuts for your account.",180,84);
        Say("Your projects, chats, settings and separately installed tools will stay on this computer.",285,78);
        ActionBar("Uninstall",()=>{setup.Remove();Result();Close();},"Cancel");
    }
}
