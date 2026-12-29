using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Linq;
using System.Text;
using System.Windows.Forms;

[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly:AssemblyTitle("Director AI Setup")]
[assembly:AssemblyVersion("2.1.4.0")]
[assembly:AssemblyProduct("Director AI")]

partial class Setup {
    const string Digest = "8cb731a3f15cbe81a8d319690c543fd1afa0d62006bbf32c5c0ece905c1e6d85";
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\DirectorAI-214";
    public static string Self = Assembly.GetExecutingAssembly().Location;
    public string Root, Menu, Desktop;
    public string Launcher {get {return Path.Combine(Root,"Director AI.exe");}}
    public bool Installed {get {return File.Exists(Launcher);}}
    public static string Folder(Environment.SpecialFolder id) {
        string path=Environment.GetFolderPath(id,Environment.SpecialFolderOption.DoNotVerify);
        if(String.IsNullOrEmpty(path)) throw new IOException("Windows could not locate "+id+".");
        return path;
    }
    public static Setup Current() {
        return new Setup {
            Data=Environment.GetEnvironmentVariable("DIRECTOR_DATA")??Path.Combine(Folder(Environment.SpecialFolder.LocalApplicationData),"Director"),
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
        if(rel.Length>0 && rel.Split('/').Any(p=>p=="" || p.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || System.Text.RegularExpressions.Regex.IsMatch(p,@"^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])(\.|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase) || p.TrimEnd(' ','.')!=p))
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
    [STAThread] static void Main(string[] args) {
        // Explicit build diagnostic. No installation, UI or account access.
        if(args.SequenceEqual(new[]{"/test-runtime-https"})) {
            try {
                if(System.Net.ServicePointManager.SecurityProtocol!=(System.Net.SecurityProtocolType)0) Environment.Exit(2);
                var request=(System.Net.HttpWebRequest)System.Net.WebRequest.Create(PrivateRuntime.Native(Path.GetFullPath(".")).Url);
                request.Method="HEAD";request.AllowAutoRedirect=false;request.Timeout=20000;
                using(var response=(System.Net.HttpWebResponse)request.GetResponse())
                    if(response.StatusCode!=System.Net.HttpStatusCode.OK) Environment.Exit(3);
            } catch(System.Net.WebException ex) {Environment.Exit(10+(int)ex.Status);} catch {Environment.Exit(4);}
            return;
        }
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
            if(remove && installed) return;
            var prior=setup.Previous();
            if((remove || installed) && prior==null) throw new IOException("Setup cannot verify this installation.");
            // Keep the installed launcher busy until hidden startup has confirmed the server.
            using(var lease=installed?File.OpenRead(Self):null)
            using(var window=new Window(setup)) {
                if(remove) window.UninstallPage();
                else if(installed) {
                    bool auto=(Control.ModifierKeys & Keys.Shift)==0;
                    window.Checking();
                    window.Shown+=(s,e)=>window.ToolsPage(auto);
                }
                else if(prior!=null) window.Maintenance(prior);
                else window.Welcome();
                Application.Run(window);
            }
        } catch(Exception e) {MessageBox.Show(e.Message,"Director AI",MessageBoxButtons.OK,MessageBoxIcon.Error);}
    }
}
