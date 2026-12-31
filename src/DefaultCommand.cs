using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;

// Opt-in from the user's own shell. Only the dedicated codex.exe directory is
// prioritized. Never move a shared tools directory or edit a vendor installation.
internal static class DefaultCommand {
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr SendMessageTimeout(IntPtr window,uint message,IntPtr wParam,string text,
                                            uint options,uint timeout,out IntPtr result);

    internal static string ChangePath(string original,string directory,bool remove){
        if(directory.IndexOfAny(new[]{';','%'})>=0 || !Path.IsPathRooted(directory))
            throw new InvalidOperationException("Unsupported Orbit folder name.");
        var parts=original.Split(';').Where(p=>!String.Equals(p.Trim().Trim('"').TrimEnd('\\'),
            directory,StringComparison.OrdinalIgnoreCase)).ToArray();
        string remaining=String.Join(";",parts);
        if(remove)return remaining;
        return remaining.Length==0?directory:directory+";"+remaining;
    }

    static bool SameFile(string a,string b){
        return new FileInfo(a).Length==new FileInfo(b).Length &&
            File.ReadAllBytes(a).SequenceEqual(File.ReadAllBytes(b));
    }
    internal static void Prepare(string source,string dir){
        Directory.CreateDirectory(dir);
        string file=Path.Combine(dir,"codex.exe");
        if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0 ||
            Directory.GetFileSystemEntries(dir).Any(p=>!String.Equals(p,file,StringComparison.OrdinalIgnoreCase)))
            throw new IOException("Orbit needs a dedicated command directory.");
        if(File.Exists(file)){
            if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0 || !SameFile(source,file))
                throw new IOException("A different codex.exe is already in the Orbit folder.");
        }else File.Copy(source,file,false);
    }

    internal static void Apply(bool remove){
        string user=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if(String.IsNullOrEmpty(user)||!String.Equals(user,Environment.GetEnvironmentVariable("USERPROFILE"),
            StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Run this once in your normal Windows PowerShell account.");
        string dir=Path.Combine(user,@".local\orbit-terminal\bin");
        string source=typeof(DefaultCommand).Assembly.Location;
        using(var key=Registry.CurrentUser.OpenSubKey("Environment",true)){
            if(key==null)throw new IOException("Cannot access this user's environment.");
            var raw=key.GetValue("Path",null,RegistryValueOptions.DoNotExpandEnvironmentNames);
            if(!(raw is string))throw new IOException("No existing user PATH could be verified.");
            string current=(string)raw;
            var kind=key.GetValueKind("Path");
            if(kind!=RegistryValueKind.String && kind!=RegistryValueKind.ExpandString)
                throw new IOException("Unexpected PATH type.");
            string next=ChangePath(current,dir,remove);
            if(!remove)Prepare(source,dir);
            if(current!=next){
                if(!Object.Equals(key.GetValue("Path",null,RegistryValueOptions.DoNotExpandEnvironmentNames),current))
                    throw new IOException("PATH changed during setup. Try again.");
                key.SetValue("Path",next,kind);
                if(!Object.Equals(key.GetValue("Path",null,RegistryValueOptions.DoNotExpandEnvironmentNames),next))
                    throw new IOException("Could not verify the PATH change.");
            }
        }
        IntPtr ignored;
        SendMessageTimeout(new IntPtr(0xffff),0x1a,IntPtr.Zero,"Environment",2,1000,out ignored);
        if(remove){
            string file=Path.Combine(dir,"codex.exe");
            if(File.Exists(file)&&!String.Equals(source,file,StringComparison.OrdinalIgnoreCase)
                &&SameFile(source,file))File.Delete(file);
        }
        Console.WriteLine(remove?"Removed Orbit's priority from your user PATH.":
            "Orbit is first on your user PATH. Restart Windows Terminal for future sessions. Opening Codex now.");
    }
}
