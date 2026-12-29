using System;
using System.IO;
using System.Linq;
using System.Threading;

class RuntimeChecks {
    static CancellationToken none=CancellationToken.None;
    static void Check(bool condition,string name) {
        if(!condition) throw new Exception(name);
        Console.WriteLine("PASS "+name);
    }
    static void Main() {
        string root=Path.GetFullPath(".cache\\t"+Guid.NewGuid().ToString("N").Substring(0,8));
        Directory.CreateDirectory(root);
        Console.WriteLine("Fixture "+root);
        var runtime=PrivateRuntime.Native(root);
        Check(runtime.Detect(none)==null,"no runtime initially");
        foreach(string entry in new[]{"../x","a/../../x","C:/x","a\\b","file:ads","/root","CON.txt","bad./file","a//b"}) {
            try {runtime.Relative(Path.GetFileNameWithoutExtension(runtime.Url)+"/"+entry);throw new Exception(entry);}
            catch(InvalidDataException){}
        }
        Check(true,"unsafe paths rejected");
        try {runtime.Publish(new MemoryStream(new byte[]{1,2}),none,null);throw new Exception("corrupt");}
        catch(InvalidDataException){}
        Check(!Directory.EnumerateFileSystemEntries(root).Any(),"bad archive refused before staging");
        try {runtime.Install(new CancellationToken(true),null);throw new Exception("cancel");}
        catch(OperationCanceledException){}
        Check(!Directory.EnumerateFileSystemEntries(root).Any(),"pre-cancel has no side effects");
        string unknown=Path.Combine(root,"notes.txt");
        File.WriteAllText(unknown,"keep");
        foreach(bool arm in new[]{false,true}) {
            var r=new PrivateRuntime(root,arm);
            string arch=arm?"arm64":"x64";
            using(var file=File.OpenRead(".cache\\"+arch+".zip")) {
                string first=r.Publish(file,none,Console.WriteLine);
                Check(r.Detect(none)==first && File.Exists(Path.Combine(first,"npm.cmd")) && File.Exists(Path.Combine(first,"npx.cmd")),arch+" complete verified runtime");
                Check(PrivateRuntime.ChildPath(first,"old")==first+";old","child PATH priority");
                if(arm) continue;
                string damaged=Path.Combine(first,@"node_modules\npm\bin\npm-cli.js");
                File.WriteAllText(damaged,"broken");
                Check(r.Detect(none)==null,"npm payload corruption detected");
                string other=Path.Combine(first,"notes.txt");
                File.WriteAllText(other,"keep");
                file.Position=0;
                using(var cancel=new CancellationTokenSource()) {
                    try {r.Publish(file,cancel.Token,s=>{if(s.StartsWith("Checking")) cancel.Cancel();});throw new Exception("cancel");}
                    catch(OperationCanceledException){}
                }
                Check(!Directory.EnumerateDirectories(root,".stage-*").Any() && File.Exists(other),"late cancellation rolls back staging");
                file.Position=0;
                try {r.Publish(file,none,s=>{
                    if(s.StartsWith("Checking")) File.Delete(Path.Combine(Directory.GetDirectories(root,".stage-*").Single(),"npx.cmd"));
                });throw new Exception("missing npx");}
                catch(InvalidDataException){}
                Check(File.Exists(other) && r.Detect(none)==null,"incomplete stage rejected, old copy retained");
                file.Position=0;
                using(File.Open(Path.Combine(first,"node.exe"),FileMode.Open,FileAccess.Read,FileShare.None)) {
                    string next=r.Publish(file,none,null);
                    Check(next!=first && r.Detect(none)==next,"retry succeeds beside locked damaged copy");
                    Check(File.ReadAllText(other)=="keep" && File.ReadAllText(unknown)=="keep","unknown files preserved");
                    string aux=Path.Combine(next,"npx.cmd");
                    File.Move(aux,aux+".held");
                    Check(r.Detect(none)==null,"missing npx detected");
                    File.Move(aux+".held",aux);
                    Check(r.Detect(none)==next,"recovery after restoring npx");
                }
            }
        }
        if(Path.GetDirectoryName(root)==Path.GetFullPath(".cache")) Directory.Delete(root,true);
    }
}
