using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly:AssemblyTitle("Director AI Setup")]
[assembly:AssemblyVersion("2.1.4.0")]
[assembly:AssemblyProduct("Director AI")]

class Setup {
    const string Digest = "8cb731a3f15cbe81a8d319690c543fd1afa0d62006bbf32c5c0ece905c1e6d85";
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\DirectorAI-214";
    public static string Self = Assembly.GetExecutingAssembly().Location;
    public string Root, Menu, Desktop;
    public string Launcher {get {return Path.Combine(Root,"Director AI.exe");}}
    public bool Installed {get {return File.Exists(Launcher);}}
    public bool Owned() {
        return Installed && Registered() && File.ReadAllBytes(Launcher).SequenceEqual(File.ReadAllBytes(Self));
    }
    public static string Folder(Environment.SpecialFolder id) {
        string path=Environment.GetFolderPath(id,Environment.SpecialFolderOption.DoNotVerify);
        if(String.IsNullOrEmpty(path)) throw new IOException("Windows could not locate "+id+".");
        return path;
    }
    public static Setup Current() {
        return new Setup {
            Root=Path.Combine(Folder(Environment.SpecialFolder.LocalApplicationData),@"Programs\Director AI"),
            Menu=Path.Combine(Folder(Environment.SpecialFolder.Programs),"Director AI.lnk"),
            Desktop=Path.Combine(Folder(Environment.SpecialFolder.DesktopDirectory),"Director AI.lnk")
        };
    }
    public static Stream Resource(string name) {return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);}
    public static void Verify(Stream data) {
        using(var hash=System.Security.Cryptography.SHA256.Create())
            if(BitConverter.ToString(hash.ComputeHash(data)).Replace("-","").ToLowerInvariant()!=Digest)
                throw new InvalidDataException("The app archive is damaged. Get a fresh copy of setup.");
        data.Position=0;
    }
    public static string Relative(string entry) {
        const string prefix="Director-AI/";
        if(!entry.StartsWith(prefix,StringComparison.Ordinal) || entry.Contains("\\") || entry.Contains(":"))
            throw new InvalidDataException(entry);
        string rel=entry.Substring(prefix.Length).TrimEnd('/');
        if(rel.Length>0 && rel.Split('/').Any(p=>p=="" || p.TrimEnd(' ','.')!=p))
            throw new InvalidDataException(entry);
        return rel.Replace('/','\\');
    }
    // Keep the release's own relaunch surfaces pointed at the installed GUI.
    static byte[] Adapt(string file,byte[] data) {
        if(!file.StartsWith("server\\")) return data;
        string s=Encoding.UTF8.GetString(data).Replace("'-ExecutionPolicy', 'Bypass', ","")
            .Replace("Start Director.bat","Director AI.exe")
            .Replace("'\"{0}\" /c \"\"{1}\"\"' -f $env:ComSpec, $env:DIRECTOR_START","'\"{0}\"' -f $env:DIRECTOR_START")
            .Replace("\"$"+"{process.env.ComSpec}\" /c \"\"$"+"{path.join(root, 'Director AI.exe')}\"\"","\"$"+"{path.join(root, 'Director AI.exe')}\"")
            .Replace("$s.WindowStyle=7;","$s.WindowStyle=1;");
        return Encoding.UTF8.GetBytes(s);
    }
    public static Dictionary<string,byte[]> Payload() {
        var files=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
        using(var data=Resource("payload")) {
            Verify(data);
            using(var zip=new ZipArchive(data,ZipArchiveMode.Read)) foreach(var item in zip.Entries) {
                string rel=Relative(item.FullName);
                if(item.Name=="" || rel=="Start Director.bat" || rel=="start.sh") continue;
                using(var output=new MemoryStream()) {
                    using(var input=item.Open()) input.CopyTo(output);
                    files.Add(rel,Adapt(rel,output.ToArray()));
                }
            }
        }
        files.Add("Director AI.exe",File.ReadAllBytes(Self));
        return files;
    }
    protected virtual void Register(bool remove) {
        if(remove) {Registry.CurrentUser.DeleteSubKey(Key,false);return;}
        using(var key=Registry.CurrentUser.CreateSubKey(Key)) {
            key.SetValue("DisplayName","Director AI");
            key.SetValue("DisplayVersion","2.1.4");
            key.SetValue("DisplayIcon","\""+Launcher+"\",0");
            key.SetValue("InstallLocation",Root);
            key.SetValue("UninstallString","\""+Launcher+"\" /uninstall");
            key.SetValue("NoModify",1);
            key.SetValue("NoRepair",1);
        }
    }
    protected virtual bool Registered() {
        using(var key=Registry.CurrentUser.OpenSubKey(Key)) return key!=null;
    }
    protected virtual void Link(string path,bool remove) {
        if(remove && !File.Exists(path)) return;
        if(!remove) {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if(File.Exists(path)) throw new IOException("A shortcut already exists. Rename it first:\n"+path);
        }
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=shell.CreateShortcut(path);
        if(remove) {
            if(String.Equals((string)link.TargetPath,Launcher,StringComparison.OrdinalIgnoreCase)) File.Delete(path);
        } else {
            link.TargetPath=Launcher;
            link.WorkingDirectory=Root;
            link.IconLocation=Launcher+",0";
            link.Save();
            if(!File.Exists(path)) throw new IOException("Windows could not save "+path);
        }
    }
    static void Plain(string path) {
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
            throw new IOException("Setup stopped at a linked folder or file:\n"+path);
    }
    static void DeleteEmpty(string dir) {
        if(Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
    }
    public void Install(bool desktop) {
        var files=Payload();
        if(Directory.Exists(Root) || Registered()) throw new IOException("An installation folder or registration already exists. Check Installed apps before trying again.");
        var undo=new Stack<Action>();
        try {
            Directory.CreateDirectory(Root);
            Plain(Root);
            undo.Push(()=>DeleteEmpty(Root));
            foreach(var file in files) {
                string target=Path.Combine(Root,file.Key);
                string dir=Path.GetDirectoryName(target);
                if(!Directory.Exists(dir)) {
                    Directory.CreateDirectory(dir);
                    undo.Push(()=>DeleteEmpty(dir));
                }
                Plain(dir);
                using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write)) {
                    undo.Push(()=>File.Delete(target));
                    output.Write(file.Value,0,file.Value.Length);
                }
            }
            Link(Menu,false);
            undo.Push(()=>Link(Menu,true));
            if(desktop) {Link(Desktop,false);undo.Push(()=>Link(Desktop,true));}
            undo.Push(()=>Register(true));
            Register(false);
        } catch {
            while(undo.Count>0) try {undo.Pop()();} catch {}
            throw;
        }
    }
    public void Remove() {
        Plain(Root);
        if(!Owned()) throw new IOException("The installation has changed. Removal stopped.");
        var files=Payload();
        var dirs=new HashSet<string>();
        var targets=new List<string>();
        foreach(var pair in files) {
            string target=Path.Combine(Root,pair.Key);
            var parent=Directory.GetParent(target);
            while(!String.Equals(parent.FullName,Root,StringComparison.OrdinalIgnoreCase)) {
                if(parent.Exists) {Plain(parent.FullName);dirs.Add(parent.FullName);}
                parent=parent.Parent;
            }
            if(!File.Exists(target)) continue;
            Plain(target);
            if(File.ReadAllBytes(target).SequenceEqual(pair.Value)) targets.Add(target);
            else if(target==Launcher) throw new IOException("The installed launcher has changed. Removal stopped.");
        }
        // Fail before changing anything if a program still holds a package file.
        foreach(string target in targets)
            using(File.Open(target,FileMode.Open,FileAccess.Read,FileShare.None)) {}
        foreach(string target in targets.Where(t=>t!=Launcher)) File.Delete(target);
        Link(Menu,true);
        Link(Desktop,true);
        foreach(string dir in dirs.OrderByDescending(d=>d.Length)) DeleteEmpty(dir);
        File.Delete(Launcher);
        Register(true);
        DeleteEmpty(Root);
    }
    [STAThread] static void Main(string[] args) {
        Application.EnableVisualStyles();
        try {
            var setup=Current();
            bool installed=String.Equals(Self,setup.Launcher,StringComparison.OrdinalIgnoreCase);
            if(installed && args.SequenceEqual(new[]{"/uninstall"})) {
                string copy=Path.Combine(Path.GetTempPath(),"DirectorAI-"+Guid.NewGuid().ToString("N")+".exe");
                File.Copy(Self,copy);
                Process.Start(new ProcessStartInfo(copy,"/remove"){UseShellExecute=false});
                return;
            }
            bool remove=args.SequenceEqual(new[]{"/remove"});
            if(remove && (!setup.Owned() || installed)) return;
            using(var window=new Window(setup)) {
                if(remove) window.UninstallPage();
                else if(installed) window.ToolsPage(true);
                else if(setup.Owned()) window.ToolsPage(false);
                else window.Welcome();
                Application.Run(window);
            }
        } catch(Exception e) {MessageBox.Show(e.Message,"Director AI",MessageBoxButtons.OK,MessageBoxIcon.Error);}
    }
}
