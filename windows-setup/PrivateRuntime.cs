using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Runtime.InteropServices;

// .NET Framework 4.8. Supply a dedicated per-user root. No persistent PATH changes.
internal sealed class PrivateRuntime {
    public const string Version="26.15.1";
    readonly string root, prefix, archiveHash, treeHash, generation;
    public string Url {get {return "https://nodejs.org/dist/v"+Version+"/"+prefix.TrimEnd('/')+".zip";}}

    [DllImport("kernel32.dll")]
    static extern void GetNativeSystemInfo([Out] byte[] info);
    public static PrivateRuntime Native(string root) {
        byte[] info=new byte[64];
        GetNativeSystemInfo(info);
        int arch=BitConverter.ToUInt16(info,0);
        if(arch!=9 && arch!=12) throw new PlatformNotSupportedException("Requires Windows x64 or ARM64.");
        return new PrivateRuntime(root,arch==12);
    }
    internal PrivateRuntime(string directory,bool arm64) {
        if(String.IsNullOrWhiteSpace(directory) || !Path.IsPathRooted(directory)) throw new ArgumentException("Absolute runtime directory required");
        root=new DirectoryInfo(directory).FullName.TrimEnd('\\');
        if(root.Length<4 || root[1]!=':' || root[2]!='\\' || root.Contains(";")) throw new ArgumentException("Use a local runtime directory");
        string arch=arm64?"arm64":"x64";
        prefix="node-v"+Version+"-win-"+arch+"/";
        generation="node-"+Version+"-"+arch+"-";
        archiveHash=arm64?"41319cc1ed09ff2ec785fcc23343867d03e9479c5ebed3546a7fa50fb220729a":"d2547f11d5f9b9d227c73ae32ce7c47ea9acfdf1fe77421268909c5e0c37de1e";
        treeHash=arm64?"65d21a0a6551f5182c495d147205feba8b86ef023e90fd2269a9337b23200665":"dce8b61fbc3b4be357762a9836f5a0e326aba947fc29e2d957a0334767b82a53";
    }

    static void Plain(string path) {
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) throw new IOException("Linked runtime path refused.");
    }
    void CheckParents() {
        for(var d=new DirectoryInfo(root);d!=null;d=d.Parent)
            if(d.Exists) Plain(d.FullName);
    }
    static string Digest(Stream input,CancellationToken token) {
        using(var sha=SHA256.Create()) {
            byte[] block=new byte[32768];
            int n;
            while((n=input.Read(block,0,block.Length))>0) {
                token.ThrowIfCancellationRequested();
                sha.TransformBlock(block,0,n,block,0);
            }
            sha.TransformFinalBlock(block,0,0);
            return BitConverter.ToString(sha.Hash).Replace("-","").ToLowerInvariant();
        }
    }
    static void Inventory(string path,string relative,List<string> rows,CancellationToken token) {
        if(relative.Length>180) throw new IOException("Unexpected nesting.");
        foreach(string child in Directory.EnumerateFileSystemEntries(path)) {
            token.ThrowIfCancellationRequested();
            Plain(child);
            string name=relative+Path.GetFileName(child);
            if(Directory.Exists(child)) Inventory(child,name+"/",rows,token);
            else {
                if(rows.Count>=1939 || new FileInfo(child).Length>200000000) throw new IOException("Unexpected runtime contents.");
                using(var f=File.OpenRead(child)) rows.Add(name+"\t"+Digest(f,token)+"\n");
            }
        }
    }
    bool Valid(string path,CancellationToken token) {
        Plain(path);
        foreach(string name in new[]{"node.exe","npm.cmd","npx.cmd",@"node_modules\npm\bin\npm-cli.js",@"node_modules\npm\bin\npx-cli.js"})
            if(!File.Exists(Path.Combine(path,name))) return false;
        var rows=new List<string>();
        Inventory(path,"",rows,token);
        rows.Sort(StringComparer.Ordinal);
        using(var data=new MemoryStream(Encoding.UTF8.GetBytes(String.Concat(rows))))
            return rows.Count==1939 && Digest(data,token)==treeHash;
    }
    IEnumerable<string> Generations() {
        foreach(var path in Directory.EnumerateDirectories(root,generation+"*")) {
            string name=Path.GetFileName(path);
            if(name.StartsWith(generation,StringComparison.Ordinal) && name.Length==generation.Length+8 &&
                name.Substring(generation.Length).All(c=>c>='0' && c<='9')) yield return path;
        }
    }
    // Returns a validated directory, or null. Call on a worker thread.
    public string Detect(CancellationToken token) {
        token.ThrowIfCancellationRequested();
        CheckParents();
        if(!Directory.Exists(root)) return null;
        foreach(string path in Generations().OrderByDescending(s=>s,StringComparer.Ordinal)) {
            try {if(Valid(path,token)) return path;}
            catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
        return null;
    }
    public static string ChildPath(string validatedDirectory,string inherited) {
        return validatedDirectory+(String.IsNullOrEmpty(inherited)?"":";"+inherited);
    }
    internal string Relative(string name) {
        if(!name.StartsWith(prefix,StringComparison.Ordinal)) throw new InvalidDataException("Wrong archive root.");
        string tail=name.Substring(prefix.Length);
        if(tail=="") return "";
        if(tail.EndsWith("/")) tail=tail.Substring(0,tail.Length-1);
        foreach(string part in tail.Split('/')) {
            if(part.Length==0 || part.TrimEnd(' ','.')!=part || part.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
                System.Text.RegularExpressions.Regex.IsMatch(part,@"^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])(\.|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                throw new InvalidDataException("Unsafe archive name.");
        }
        return tail.Replace('/','\\');
    }

    // Staging and publication share a volume. A single directory rename commits the replacement.
    // Never remove a previous generation, even if damaged, unknown or currently running.
    internal string Publish(Stream source,CancellationToken token,Action<string> progress) {
        token.ThrowIfCancellationRequested();
        if(Digest(source,token)!=archiveHash) throw new InvalidDataException("Node ZIP verification failed.");
        source.Position=0;
        CheckParents();
        Directory.CreateDirectory(root);
        Plain(root);
        string stage=Path.Combine(root,".stage-"+Guid.NewGuid().ToString("N"));
        var created=new List<string>();
        var dirs=new HashSet<string>();
        Directory.CreateDirectory(stage);
        try {
            Plain(stage);
            if(progress!=null) progress("Extracting Node.js, npm and npx");
            using(var zip=new ZipArchive(source,ZipArchiveMode.Read,true)) {
                long total=0;
                foreach(var entry in zip.Entries) {
                    token.ThrowIfCancellationRequested();
                    string rel=Relative(entry.FullName);
                    if(rel=="" || entry.Name=="") continue;
                    if(entry.Length>200000000 || (total+=entry.Length)>350000000) throw new InvalidDataException("Runtime size limit.");
                    string file=Path.Combine(stage,rel);
                    string parent=Path.GetDirectoryName(file);
                    Directory.CreateDirectory(parent);
                    for(string p=parent;p!=stage;p=Path.GetDirectoryName(p)) {
                        Plain(p);
                        dirs.Add(p);
                    }
                    using(var input=entry.Open())
                    using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write)) {
                        created.Add(file);
                        byte[] block=new byte[32768];
                        int n;
                        while((n=input.Read(block,0,block.Length))>0) {
                            token.ThrowIfCancellationRequested();
                            output.Write(block,0,n);
                        }
                    }
                }
            }
            if(progress!=null) progress("Checking extracted files");
            if(!Valid(stage,token)) throw new InvalidDataException("Runtime files failed verification.");
            int next=Generations().Select(p=>Int32.Parse(p.Substring(p.Length-8))).DefaultIfEmpty(0).Max()+1;
            string target;
            do {
                if(next>99999999) throw new IOException("No free runtime slot.");
                target=Path.Combine(root,generation+(next++).ToString("D8",System.Globalization.CultureInfo.InvariantCulture));
            } while(File.Exists(target) || Directory.Exists(target));
            token.ThrowIfCancellationRequested();
            Directory.Move(stage,target);
            return target;
        } catch {
            foreach(var file in created) try {File.Delete(file);} catch(IOException) {} catch(UnauthorizedAccessException) {}
            foreach(var dir in dirs.OrderByDescending(s=>s.Length).Concat(new[]{stage}))
                try {Directory.Delete(dir,false);} catch(IOException) {} catch(UnauthorizedAccessException) {}
            throw;
        }
    }

    // Only call after consent. Pass progress through IProgress or BeginInvoke from the worker.
    public string Install(CancellationToken token,Action<string> progress) {
        string found=Detect(token);
        if(found!=null) return found;
        Directory.CreateDirectory(root);
        Plain(root);
        string zip=Path.Combine(root,Guid.NewGuid().ToString("N")+".part");
        using(var file=new FileStream(zip,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,65536,FileOptions.DeleteOnClose)) {
            if(progress!=null) progress("Downloading Node.js from nodejs.org");
            var request=(HttpWebRequest)WebRequest.Create(Url);
            request.AllowAutoRedirect=false;
            request.Timeout=request.ReadWriteTimeout=30000;
            try {
                using(token.Register(request.Abort))
                using(var response=(HttpWebResponse)request.GetResponse())
                using(var input=response.GetResponseStream()) {
                    if(response.StatusCode!=HttpStatusCode.OK) throw new IOException("Node archive unavailable.");
                    byte[] bytes=new byte[65536];
                    int n;
                    while((n=input.Read(bytes,0,bytes.Length))>0) {
                        token.ThrowIfCancellationRequested();
                        if(file.Length+n>100000000) throw new InvalidDataException("Download too large.");
                        file.Write(bytes,0,n);
                    }
                }
            } catch(WebException) {token.ThrowIfCancellationRequested();throw;}
              catch(IOException) {token.ThrowIfCancellationRequested();throw;}
            file.Position=0;
            return Publish(file,token,progress);
        }
    }
}
