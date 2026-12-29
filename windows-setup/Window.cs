using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Threading.Tasks;

class Tools {
    public string Node,Git,Claude,Codex,Search;
    public bool OldNode;
    public bool Ready {get {return Node!=null && Git!=null && (Claude!=null || Codex!=null);}}
    public static Tools Detect(IEnumerable<string> paths,Func<string,int> major) {
        var list=paths.Where(p=>p.Length>3 && p[1]==':' && p[2]=='\\').Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        Func<string,string> find=name=>list.SelectMany(p=>new[]{".exe",".cmd",".bat"}.Select(x=>Path.Combine(p,name+x))).FirstOrDefault(File.Exists);
        var nodes=list.Select(p=>Path.Combine(p,"node.exe")).Where(File.Exists).ToArray();
        return new Tools {
            Search=String.Join(";",list),
            Node=nodes.FirstOrDefault(p=>major(p)>=22), OldNode=nodes.Length>0 && nodes.All(p=>major(p)<22),
            Git=find("git"), Claude=find("claude"),Codex=find("codex")
        };
    }
    public static Tools Scan() {
        string path=Environment.GetEnvironmentVariable("Path",EnvironmentVariableTarget.Machine)+";"+
            Environment.GetEnvironmentVariable("Path",EnvironmentVariableTarget.User)+";"+Environment.GetEnvironmentVariable("Path")+
            @";%ProgramFiles%\nodejs;%ProgramFiles%\Git\cmd;%LOCALAPPDATA%\Programs\Git\cmd;%USERPROFILE%\.local\bin;%APPDATA%\npm;%LOCALAPPDATA%\Microsoft\WinGet\Links;%LOCALAPPDATA%\pnpm;%LOCALAPPDATA%\Volta\bin;%USERPROFILE%\.bun\bin;%USERPROFILE%\scoop\shims;%USERPROFILE%\.cargo\bin;%LOCALAPPDATA%\Programs\OpenAI\Codex\bin;%USERPROFILE%\.codex\bin;%USERPROFILE%\.claude\local";
        return Detect(Environment.ExpandEnvironmentVariables(path).Split(';').Select(p=>p.Trim(' ','"')),p=>FileVersionInfo.GetVersionInfo(p).FileMajorPart);
    }
    public ProcessStartInfo StartInfo(string root) {
        var info=new ProcessStartInfo(Node,@"server\main.js --hidden"){WorkingDirectory=root,CreateNoWindow=true,UseShellExecute=false};
        info.EnvironmentVariables["PATH"]=Path.GetDirectoryName(Node)+";"+Search;
        return info;
    }
}
class Window:Form {
    readonly Setup setup;
    readonly Color muted=Color.FromArgb(202,196,221);
    readonly Color violet=Color.FromArgb(216,170,255);
    readonly Font normal=new Font("Segoe UI",11);
    bool busy;
    public Window(Setup app) {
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
    public void Welcome() {
        Page("Install Director AI");
        Say("Set up Director AI for your Windows account. Find it in the Start menu whenever you want to begin.",176,64);
        var shortcut=Put(new CheckBox{Text="Also add a desktop shortcut",FlatStyle=FlatStyle.Standard},40,252,480,34);
        Say("To get started, you’ll need Node.js 22+, Git and either Claude Code or Codex. We’ll check for them next. You choose what to install.",305,82);
        ActionBar("Install Director AI",()=>{setup.Install(shortcut.Checked);ToolsPage(false);},"Cancel");
    }
    void Guide(string label,string url,int x,int y,int width) {
        var link=Put(new LinkLabel{Text=label,LinkColor=violet,ActiveLinkColor=Color.White,VisitedLinkColor=violet},x,y,width,29);
        link.LinkClicked+=(s,e)=>Guard(()=>Process.Start(new ProcessStartInfo(url){UseShellExecute=true}));
    }
    public void ToolsPage(bool auto) {ShowTools(Tools.Scan(),auto);}

    string provider;
    void Choose(Tools t,string name,int x) {
        var button=Put(new Button{Text=name,FlatStyle=FlatStyle.Flat},x,248,240,46);
        button.FlatAppearance.BorderColor=violet;
        button.Click+=(s,e)=>SelectProvider(t,name);
    }
    internal void SelectProvider(Tools t,string name) {provider=name;ShowTools(t,false);}
    public void ShowTools(Tools t,bool auto) {
        if(t.Node==null || t.Git==null) {
            Page("Prepare your computer");
            Say("Director AI is installed. Open the official page for each missing tool, run its Windows installer, then choose Check again.",171,59);
            Say(t.Node!=null?"Found":t.OldNode?"Update":"Needed",239,27,11,true);
            if(t.Node==null) Guide("Node.js 22+  -  Get the LTS installer","https://nodejs.org/en/download",145,239,395);
            else Say("Node.js 22+",239,27,11,false,145,390);
            Say(t.Git==null?"Needed":"Found",278,27,11,true);
            if(t.Git==null) Guide("Git for Windows","https://git-scm.com/install/windows",145,278,390);
            else Say("Git for Windows",278,27,11,false,145,390);
            Say((t.OldNode?"Your Node.js version is too old to start Director AI. ":"Node.js runs Director AI. ")+"Git saves project history and is required to create a project.",326,67);
            ActionBar("Check again",()=>ToolsPage(false));
            return;
        }
        if(provider==null && (t.Claude==null)!=(t.Codex==null))
            provider=t.Claude!=null?"Claude":"ChatGPT";
        if(provider==null && auto && t.Ready) provider="ChatGPT";
        if(provider==null) {
            Page("Choose one assistant");
            Say("Node.js and Git are ready. Choose the account you want help setting up. You only need one.",173,65);
            Choose(t,"ChatGPT",38);
            Choose(t,"Claude",296);
            Say("This choice only changes these instructions. You can use either assistant in Director AI.",318,70);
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
            Say("Return to Director AI and choose Check again.",314,36,11,true);
        } else {
            Say("To use "+provider+", install "+tool+" for Windows. The link below opens the official instructions.",172,58);
            Guide("Open the "+tool+" installation guide",claude?"https://code.claude.com/docs/en/setup":"https://developers.openai.com/codex/cli/",38,238,485);
            Say("The guide may require a terminal command. After installation, come back here and choose Check again. In Director AI, Install also opens instructions.",274,80);
        }
        var change=Put(new LinkLabel{Text="Choose another assistant",LinkColor=violet},38,358,300,29);
        change.LinkClicked+=(s,e)=>SelectProvider(t,claude?"ChatGPT":"Claude");
        ActionBar(found?"Open Director AI":"Check again",()=>{if(found) Launch(t);else ToolsPage(false);});
        if(auto && found) Shown+=(s,e)=>Launch(t);
    }
    async void Launch(Tools tools) {
        if(busy) return;
        busy=true;
        Enabled=false;
        Text="Opening Director AI…";
        try {
            var info=tools.StartInfo(setup.Root);
            await Task.Run(()=>{
                using(var p=Process.Start(info)) {
                    if(!p.WaitForExit(35000) || p.ExitCode!=0)
                        throw new IOException("Director AI did not confirm startup. Check Node.js and try again. See %LOCALAPPDATA%\\Director\\director.log for details.");
                }
            });
            busy=false;
            Close();
        } catch(Exception e) {
            busy=false;Enabled=true;Text="Director AI";
            MessageBox.Show(this,e.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
    }
    public void UninstallPage() {
        Page("Remove Director AI?");
        Say("Choose Quit Director in the app menu before continuing. This removes the app and its shortcuts for your account.",180,84);
        Say("Your projects, chats, settings and separately installed tools will stay on this computer.",285,78);
        ActionBar("Uninstall",()=>{setup.Remove();Close();},"Cancel");
    }
}
