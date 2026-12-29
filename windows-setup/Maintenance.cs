using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Record = System.Collections.Generic.Dictionary<string,object>;
using Manifest = System.Collections.Generic.Dictionary<string,string>;

partial class Setup {
    public static readonly Version Release=new Version("2.1.4");
    const string Legacy="E8AC15EB730DDAC0FC41EE95CD3BB1EE15E3FEC0A7F1DC8AAEFA21A7CF6CF4A7";
    const string Quit="Quit Director AI. Closing its window may leave it running. Then try again.";
    const string Unknown="Setup cannot verify this installation. No changes made.";
    public string Data;
    public string Notice;

    protected virtual Record Read() {
        using(var key=Registry.CurrentUser.OpenSubKey(Key)) {
            if(key==null) return null;
            if(key.SubKeyCount!=0) throw new IOException(Unknown);
            return key.GetValueNames().ToDictionary(n=>n,n=>key.GetValue(n,null,RegistryValueOptions.DoNotExpandEnvironmentNames));
        }
    }
    protected virtual void Write(Record record) {
        if(record==null) {Registry.CurrentUser.DeleteSubKey(Key,false);return;}
        using(var key=Registry.CurrentUser.CreateSubKey(Key)) {
            foreach(var p in record) key.SetValue(p.Key,p.Value);
            foreach(var name in key.GetValueNames().Except(record.Keys)) key.DeleteValue(name);
        }
    }
    Record Identity(Version version) {
        return new Record {
            {"DisplayName","Director AI"},{"DisplayVersion",version.ToString()},
            {"DisplayIcon","\""+Launcher+"\",0"},{"InstallLocation",Root},
            {"UninstallString","\""+Launcher+"\" /uninstall"},{"NoModify",1},{"NoRepair",1}
        };
    }
    public bool Guided(string provider) {
        var r=Read();
        return r!=null && r.ContainsKey("Guided"+provider);
    }
    protected virtual void SaveGuide(string name) {
        using(var key=Registry.CurrentUser.OpenSubKey(Key,true)) {
            if(key!=null) key.SetValue(name,1);
        }
    }
    public void MarkGuided(string provider) {
        var r=Read();
        if(r==null || !r.ContainsKey("DirectorManifest1")) return;
        SaveGuide("Guided"+provider);
    }
    static string Hash(Stream s) {
        using(var h=SHA256.Create()) return BitConverter.ToString(h.ComputeHash(s)).Replace("-","");
    }
    static string Hash(byte[] bytes) {using(var stream=new MemoryStream(bytes)) return Hash(stream);}
    static string Fingerprint(string path) {
        using(var stream=File.OpenRead(path)) return Hash(stream);
    }
    // Check every existing ancestor, even when the leaf does not exist.
    static bool Exists(string path) {
        if(path.Length<3 || path[1]!=':' || path[2]!='\\' || path!=Path.GetFullPath(path) || path.Substring(2).Contains(":"))
            throw new IOException("Unsafe path: "+path);
        string part=path.Substring(0,3);
        foreach(var segment in path.Substring(3).Split('\\')) {
            part=Path.Combine(part,segment);
            try {
                if((File.GetAttributes(part)&FileAttributes.ReparsePoint)!=0)
                    throw new IOException("Setup stopped at a linked file or folder: "+part);
            } catch(FileNotFoundException) {return false;}
              catch(DirectoryNotFoundException) {return false;}
        }
        return true;
    }
    void Closed() {
        try {
            string run=Path.Combine(Data,"running.json"),log=Path.Combine(Data,"director.log");
            if(Exists(log)) using(File.Open(log,FileMode.Open,FileAccess.Read,FileShare.None)) {}
            if(!Exists(run)) return;
            var m=Regex.Match(File.ReadAllText(run),"\"pid\"\\s*:\\s*(\\d+)");
            int id;
            if(!m.Success || !Int32.TryParse(m.Groups[1].Value,out id) || id<=0) throw new IOException();
            try {using(var p=Process.GetProcessById(id)) if(!p.HasExited) throw new IOException();}
            catch(ArgumentException) {} // stale PID after a normal quit
        } catch(Exception e) {throw new IOException(Quit,e);}
    }
    static Manifest Inventory(Dictionary<string,byte[]> files) {
        return files.ToDictionary(p=>p.Key,p=>Hash(p.Value));
    }
    Version Identify(Record r,Dictionary<string,byte[]> files,out Manifest old) {
        old=new Manifest();
        if(r==null) return null;
        Version version;
        if(!r.ContainsKey("DisplayVersion") || !Version.TryParse(r["DisplayVersion"] as string,out version))
            throw new IOException(Unknown);
        var expected=Identity(version);
        if(expected.Any(p=>!r.ContainsKey(p.Key) || !Equals(r[p.Key],p.Value))) throw new IOException(Unknown);
        if(version>Release) throw new IOException("A newer Director AI is installed. Use its setup to repair it.");
        if(!r.ContainsKey("DirectorManifest1")) {
            // The sole pre-receipt candidate used exactly this adapted payload.
            if(r.Count!=expected.Count || version.ToString()!="2.1.4" || Release!=version ||
               !Exists(Launcher) || Fingerprint(Launcher)!=Legacy) throw new IOException(Unknown);
            old=Inventory(files);
            old["Director AI.exe"]=Legacy;
            foreach(string link in new[]{Menu,Desktop})
                if(Exists(link) && LegacyLink(link)) old[link==Menu?"@menu":"@desktop"]=Fingerprint(link);
            return version;
        }
        if(r.Keys.Except(expected.Keys).Except(new[]{"DirectorManifest1","GuidedClaude","GuidedChatGPT"}).Any())
            throw new IOException(Unknown);
        foreach(var line in (r["DirectorManifest1"] as string??"").Split('\n')) {
            if(line.Length<66 || line[64]!=' ' || !Regex.IsMatch(line.Substring(0,64),"^[A-F0-9]{64}$"))
                throw new IOException(Unknown);
            string name=line.Substring(65);
            if(old.ContainsKey(name) || (name.StartsWith("@")?name!="@menu" && name!="@desktop":
                Relative("Director-AI/"+name.Replace('\\','/'))!=name)) throw new IOException(Unknown);
            old.Add(name,line.Substring(0,64));
        }
        // Receipt names never supply filesystem paths. Future obsolete files are retained.
        if(!old.ContainsKey("Director AI.exe") || !old.ContainsKey(@"server\main.js") ||
           !old.ContainsKey("package.json") || !old.ContainsKey("@menu")) throw new IOException(Unknown);
        return version;
    }
    public Version Previous() {
        Exists(Root);
        Manifest old;
        var v=Identify(Read(),Payload(),out old);
        if(v!=null && Exists(Launcher)) {
            string actual;
            try {actual=Fingerprint(Launcher);} catch(IOException e) {throw new IOException(Quit,e);}
            if(actual!=old["Director AI.exe"]) throw new IOException(Unknown+" Move the changed launcher aside before repair:\n"+Launcher);
        }
        return v;
    }
    bool LegacyLink(string path) {
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=shell.CreateShortcut(path);
        return link.TargetPath==Launcher && link.WorkingDirectory==Root && link.Arguments=="" &&
            link.Description=="" && link.WindowStyle==1 && link.Hotkey=="" &&
            ((string)link.IconLocation).Replace(", ",",")==Launcher+",0";
    }
    protected virtual void CreateLink(string path) {
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=shell.CreateShortcut(path);
        link.TargetPath=Launcher;
        link.WorkingDirectory=Root;
        link.IconLocation=Launcher+",0";
        link.Save();
        if(!File.Exists(path)) throw new IOException("Windows could not save "+path);
    }

    public void Install(bool desktop) {Change(null,desktop);}
    public void Remove() {Change(Previous(),false,true);}
    public void Change(Version prior,bool desktop,bool remove=false) {
        using(var gate=new System.Threading.Mutex(false,@"Local\DirectorAI-Setup-214")) {
            try {if(!gate.WaitOne(0)) throw new IOException("Another setup is running.");}
            catch(System.Threading.AbandonedMutexException) {}
            try {Apply(prior,desktop,remove);}
            finally {gate.ReleaseMutex();}
        }
    }
    protected virtual void MoveAside(string path,string backup) {File.Move(path,backup);}
    void Apply(Version prior,bool desktop,bool remove) {
        Notice=null;
        Closed();
        if(Exists(Root) && prior==null)
            throw new IOException("A folder already exists. Keep its contents by moving the folder aside before installing:\n"+Root);
        var before=Read();
        var files=Payload();
        Manifest old;
        if(Identify(before,files,out old)!=prior || (remove && prior==null)) throw new IOException(Unknown);
        if(prior!=null && !Exists(Launcher) && Exists(Root) &&
           !files.Keys.Where(old.ContainsKey).Any(n=> {
               string path=Path.Combine(Root,n);
               return Exists(path) && Fingerprint(path)==old[n];
           })) throw new IOException(Unknown);
        var next=Inventory(files);
        var paths=files.Keys.ToDictionary(name=>name,name=>Path.Combine(Root,name));
        paths.Add("@menu",Menu);
        if(desktop || old.ContainsKey("@desktop")) paths.Add("@desktop",Desktop);
        var save=new Dictionary<string,string>();
        var write=new List<string>();
        foreach(var p in paths) {
            string name=p.Key,path=p.Value;
            bool link=name.StartsWith("@");
            if(Exists(path)) {
                string actual;
                try {using(var s=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None)) actual=Hash(s);}
                catch(IOException e) {throw new IOException(Quit+"\nWindows could not release "+path,e);}
                if(!old.ContainsKey(name) || old[name]!=actual) {
                    if(remove && path!=Launcher) continue;
                    throw new IOException("Keep this changed or unfamiliar file by moving it aside, then retry:\n"+path);
                }
                if(!remove && (link || next[name]==actual)) {
                    if(link) next[name]=actual;
                    continue;
                }
                save.Add(path,actual);
            }
            if(!remove) write.Add(name);
        }
        var undo=new Stack<Action>();
        var backups=new List<string>();
        var dirs=new HashSet<string>();
        Closed();
        try {
            foreach(string path in save.Keys.OrderByDescending(p=>p==Launcher)) {
                string backup=path+"."+Guid.NewGuid().ToString("N")+".bak";
                Exists(path);
                MoveAside(path,backup);
                backups.Add(backup);
                undo.Push(()=>File.Move(backup,path));
                if(!Exists(backup) || Fingerprint(backup)!=save[path])
                    throw new IOException("A file changed during setup. Try again.\n"+path);
            }
            foreach(string name in write.OrderBy(n=>paths[n]==Launcher)) {
                string path=paths[name],dir=Path.GetDirectoryName(path);
                for(string d=dir;!Exists(d);d=Path.GetDirectoryName(d)) dirs.Add(d);
                Directory.CreateDirectory(dir);
                Exists(dir);
                if(name.StartsWith("@")) {
                    string stage=Path.Combine(dir,Guid.NewGuid().ToString("N")+".lnk");
                    try {
                        CreateLink(stage);
                        next[name]=Fingerprint(stage);
                        File.Move(stage,path);
                    } finally {if(File.Exists(stage)) File.Delete(stage);}
                    undo.Push(()=>File.Delete(path));
                } else {
                    using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write)) {
                        undo.Push(()=>File.Delete(path));
                        output.Write(files[name],0,files[name].Length);
                    }
                }
            }
            var record=Identity(Release);
            record["DirectorManifest1"]=String.Join("\n",next.Select(p=>p.Value+" "+p.Key));
            if(before!=null) foreach(var p in before.Where(p=>p.Key.StartsWith("Guided"))) record.Add(p.Key,p.Value);
            undo.Push(()=>Write(before));
            Write(remove?null:record);
        } catch(Exception error) {
            var failures=new List<string>();
            while(undo.Count>0) try {undo.Pop()();} catch(Exception e) {failures.Add(e.Message);}
            Cleanup(dirs);
            if(failures.Count>0) throw new IOException(error.Message+"\nRecovery incomplete. Keep any .bak files beside the originals.\n"+String.Join("\n",failures),error);
            throw;
        }
        // Commit precedes cleanup. Never undo after disposing of any original.
        foreach(string backup in backups) try {File.Delete(backup);}
            catch(Exception) {Notice="Changes saved. A backup remains at "+backup;}
        if(remove) {
            Cleanup(files.Keys.Select(n=>Path.GetDirectoryName(Path.Combine(Root,n))).Distinct());
            if(Directory.Exists(Root)) Notice="Removal complete. Files remain in "+Root+". Keep them by moving the folder aside before reinstalling.";
        }
    }
    void Cleanup(IEnumerable<string> dirs) {
        foreach(string d in dirs.OrderByDescending(x=>x.Length)) try {
            if(Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d);
        } catch(Exception) {Notice="An empty folder may remain at "+d;}
    }
}
