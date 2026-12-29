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
    public bool Ready {get {return Node!=null && Git!=null && (Claude!=null || Codex!=null);}}
    public static Tools Detect(IEnumerable<string> paths,Func<string,int> major) {
        var list=paths.Where(p=>p.Length>3 && p[1]==':' && p[2]=='\\').Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        Func<string,string> find=name=>list.SelectMany(p=>new[]{".exe",".cmd",".bat"}.Select(x=>Path.Combine(p,name+x))).FirstOrDefault(File.Exists);
        return new Tools {
            Search=String.Join(";",list),
            Node=list.Select(p=>Path.Combine(p,"node.exe")).FirstOrDefault(p=>File.Exists(p) && major(p)>=22),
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
    public void ShowTools(Tools t,bool auto) {
        Page(t.Ready?"Ready to open":"Finish setting up");
        if(t.Ready) {
            Say("Node.js, Git and an AI tool were found.",179,46);
            Say("Sign in with your provider",246,36,14,true);
            Say("In Director AI, choose Sign in if prompted. Follow the steps in the terminal or browser that opens, then return to the app. Setup never asks for your password.",294,95);
        } else {
            Say("Director AI is installed. Open the official guides below for missing tools, finish their setup, then check again.",170,60);
            Say(t.Node==null?"Needed":"Found",232,26,11,true);
            Guide("Node.js 22+  ·  Choose LTS","https://nodejs.org/en/download",158,232,370);
            Say(t.Git==null?"Needed":"Found",265,26,11,true);
            Guide("Git for Windows","https://git-scm.com/install/windows",158,265,370);
            Say(t.Claude==null && t.Codex==null?"Pick one":"Found",298,26,11,true);
            Guide("Claude Code","https://code.claude.com/docs/en/setup",158,298,114);
            Say("or",298,29,11,false,274,30);
            Guide("ChatGPT (Codex CLI)","https://developers.openai.com/codex/cli/",308,298,225);
            Say("The guides may ask you to use a terminal. Sign in with your provider when prompted.",338,58,10);
        }
        ActionBar(t.Ready?"Open Director AI":"Check again",()=>{if(t.Ready) Launch(t);else ToolsPage(false);});
        if(auto && t.Ready) Shown+=(s,e)=>Launch(t);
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
