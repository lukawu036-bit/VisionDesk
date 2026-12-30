using System;
using System.IO;
using System.Threading;

namespace VisionDesk {
    // Local data handoff. Events only set a flag; the existing UI tick coalesces
    // bursts of file changes. No directory polling, file reads per frame or IPC.
    internal sealed class GuideUpdates : IDisposable {
        FileSystemWatcher watcher;
        int changed;
        long last=-3000;
        public bool Active {get{return watcher!=null;}}
        public GuideUpdates(string directory){
            try{
                string path=Path.GetFullPath(directory);
                if(path.StartsWith(@"\\",StringComparison.Ordinal) || new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Network)return;
                var d=new DirectoryInfo(path);
                for(var p=d;p!=null;p=p.Parent)
                    if(p.Exists && (p.Attributes&FileAttributes.ReparsePoint)!=0)return;
                d.Create();
                watcher=new FileSystemWatcher(path,"*.json") {
                    NotifyFilter=NotifyFilters.FileName|NotifyFilters.LastWrite|NotifyFilters.Size,
                    IncludeSubdirectories=false
                };
                watcher.Created+=Flag;watcher.Deleted+=Flag;watcher.Changed+=Flag;watcher.Renamed+=Flag;
                watcher.Error+=delegate{Interlocked.Exchange(ref changed,1);};
                watcher.EnableRaisingEvents=true;
            }catch{Dispose();}
        }
        void Flag(object sender,FileSystemEventArgs e){Interlocked.Exchange(ref changed,1);}
        public bool Consume(long now){
            if(!Active || now-last<2500 || Interlocked.Exchange(ref changed,0)==0)return false;
            last=now;return true;
        }
        public void Dispose(){
            if(watcher!=null){watcher.Dispose();watcher=null;}
        }
    }
}
