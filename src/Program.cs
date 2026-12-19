using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml.Linq;

namespace ItemDelayFix {
    public sealed class Profile {
        public string Name, ProcessName, Sha256;
        public long ExpectedRva;
        public byte[] Pattern, Replacement;
        public bool[] Mask;
        public static Profile Load(string path) {
            XElement x = XDocument.Load(path).Root;
            string[] words = ((string)x.Element("Pattern")).Split(new char[]{' ','\r','\n','\t'}, StringSplitOptions.RemoveEmptyEntries);
            Profile p = new Profile { Name=(string)x.Element("Name"), ProcessName=(string)x.Element("Process"),
                Sha256=((string)x.Element("TargetSha256")??"").Trim().ToLowerInvariant(),
                Pattern=new byte[words.Length], Mask=new bool[words.Length] };
            for(int i=0;i<words.Length;i++) { p.Mask[i]=words[i]!="??"; if(p.Mask[i])p.Pattern[i]=Convert.ToByte(words[i],16); }
            p.Replacement=((string)x.Element("Replacement")).Split(new char[]{' ','\r','\n','\t'},StringSplitOptions.RemoveEmptyEntries).Select(s=>Convert.ToByte(s,16)).ToArray();
            string expected=((string)x.Element("ExpectedRva")??"").Trim();
            p.ExpectedRva=expected.Length==0?0:Convert.ToInt64(expected.StartsWith("0x",StringComparison.OrdinalIgnoreCase)?expected.Substring(2):expected,16);
            if(p.ExpectedRva<0)throw new InvalidDataException("Invalid expected RVA");
            if(p.Pattern.Length<6 || p.Pattern.Length>4096 || !p.Mask.Any(v=>v) || p.Replacement.Length==0 || p.Replacement.Length>p.Pattern.Length)throw new InvalidDataException("Invalid pattern/replacement");
            if(p.Sha256.Length!=0 && (p.Sha256.Length!=64 || p.Sha256.Any(c=>!Uri.IsHexDigit(c))))throw new InvalidDataException("Invalid SHA256");
            if(String.IsNullOrWhiteSpace(p.ProcessName))throw new InvalidDataException("Missing process name");
            return p;
        }
    }
    public static class Matcher {
        public static IEnumerable<int> Find(byte[] data,int length,Profile p) {
            for(int i=0;i<=length-p.Pattern.Length;i++) {
                bool match=true;
                for(int j=0;j<p.Pattern.Length;j++)if(p.Mask[j] && data[i+j]!=p.Pattern[j]){match=false;break;}
                if(match)yield return i;
            }
        }
    }
    internal static class Native {
        [DllImport("kernel32.dll",SetLastError=true)] internal static extern IntPtr OpenProcess(uint access,bool inherit,int id);
        [DllImport("kernel32.dll",SetLastError=true)] internal static extern bool ReadProcessMemory(IntPtr process,IntPtr address,byte[] buffer,UIntPtr count,out UIntPtr read);
        [DllImport("kernel32.dll",SetLastError=true)] internal static extern bool WriteProcessMemory(IntPtr process,IntPtr address,byte[] buffer,UIntPtr count,out UIntPtr written);
        [DllImport("kernel32.dll",SetLastError=true)] internal static extern bool FlushInstructionCache(IntPtr process,IntPtr address,UIntPtr count);
        [DllImport("kernel32.dll",SetLastError=true)] internal static extern bool VirtualProtectEx(IntPtr process,IntPtr address,UIntPtr count,uint protection,out uint previous);
        [DllImport("kernel32.dll")] internal static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll",SetLastError=true)] internal static extern UIntPtr VirtualQueryEx(IntPtr process,IntPtr address,out MemoryInfo info,UIntPtr size);
        [StructLayout(LayoutKind.Sequential)] internal struct MemoryInfo {
            internal IntPtr BaseAddress,AllocationBase;
            internal uint AllocationProtect;
            internal UIntPtr RegionSize;
            internal uint State,Protect,Type;
        }
    }
    public sealed class ScanResult {
        public int ProcessId;
        public long Address;
        public string Path,Hash;
        public byte[] Before;
        public bool CanApply;
        public bool AlreadyApplied;
    }
    public static class Engine {
        public static string HashFile(string path) { using(var s=File.OpenRead(path))using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(s)).Replace("-","").ToLowerInvariant(); }
        public static ScanResult Scan(Profile profile) {
            Process[] processes=Process.GetProcessesByName(profile.ProcessName);
            try {
                if(processes.Length!=1)throw new InvalidOperationException("Expected one "+profile.ProcessName+" process; found "+processes.Length);
                Process target=processes[0];
                ProcessModule module=target.MainModule;
                string path=module.FileName, hash=HashFile(path);
                bool approved=profile.Sha256.Length==64 && String.Equals(profile.Sha256,hash,StringComparison.OrdinalIgnoreCase);
                IntPtr handle=Native.OpenProcess(0x410,false,target.Id);
                if(handle==IntPtr.Zero)throw new System.ComponentModel.Win32Exception();
                var matches=new HashSet<long>();
                try {
                    // A hash-pinned profile can validate its exact address without scanning the module.
                    if(approved && profile.ExpectedRva>0) {
                        if(profile.ExpectedRva>module.ModuleMemorySize-profile.Pattern.Length)
                            throw new InvalidOperationException("Profile address is outside the module");
                        long pinnedAddress=module.BaseAddress.ToInt64()+profile.ExpectedRva;
                        byte[] bytes=new byte[profile.Pattern.Length];UIntPtr bytesRead;
                        if(!Native.ReadProcessMemory(handle,new IntPtr(pinnedAddress),bytes,(UIntPtr)bytes.Length,out bytesRead)
                            || bytesRead.ToUInt64()!=(ulong)bytes.Length)throw new System.ComponentModel.Win32Exception();
                        bool patched=IsPatched(profile,bytes);
                        if(!patched && !Matcher.Find(bytes,bytes.Length,profile).Any())
                            throw new InvalidOperationException("Target bytes do not match the pinned profile");
                        return new ScanResult {ProcessId=target.Id,Address=pinnedAddress,Path=path,Hash=hash,
                            Before=bytes.Take(profile.Replacement.Length).ToArray(),CanApply=true,AlreadyApplied=patched};
                    }
                    long cursor=module.BaseAddress.ToInt64(), end=cursor+module.ModuleMemorySize;
                    int overlap=profile.Pattern.Length-1;
                    byte[] buffer=new byte[1024*1024+overlap];
                    while(cursor<end) {
                        Native.MemoryInfo region;
                        if(Native.VirtualQueryEx(handle,new IntPtr(cursor),out region,(UIntPtr)Marshal.SizeOf(typeof(Native.MemoryInfo)))==UIntPtr.Zero)throw new System.ComponentModel.Win32Exception();
                        long regionEnd=Math.Min(end,checked(region.BaseAddress.ToInt64()+(long)region.RegionSize.ToUInt64()));
                        if(regionEnd<=cursor)throw new InvalidOperationException("Invalid region boundary");
                        uint protection=region.Protect & 0xFF;
                        bool readable=protection==0x02 || protection==0x04 || protection==0x08 || protection==0x20 || protection==0x40 || protection==0x80;
                        if(region.State==0x1000 && (region.Protect&0x100)==0 && readable) {
                            while(cursor<regionEnd) {
                                int count=(int)Math.Min(buffer.Length,regionEnd-cursor);
                                UIntPtr read;
                                if(!Native.ReadProcessMemory(handle,new IntPtr(cursor),buffer,(UIntPtr)count,out read) || read.ToUInt64()!=(ulong)count)throw new System.ComponentModel.Win32Exception();
                                foreach(int offset in Matcher.Find(buffer,count,profile))matches.Add(cursor+offset);
                                if(matches.Count>1)throw new InvalidOperationException("Ambiguous signature: multiple matches");
                                cursor+=count==regionEnd-cursor ? count : count-overlap;
                            }
                        } else cursor=regionEnd;
                    }
                    if(matches.Count==0) {
                        if(approved && profile.ExpectedRva>0 && profile.ExpectedRva<=module.ModuleMemorySize-profile.Pattern.Length) {
                            long patchedAddress=module.BaseAddress.ToInt64()+profile.ExpectedRva;
                            byte[] patched=new byte[profile.Pattern.Length];UIntPtr bytesRead;
                            if(Native.ReadProcessMemory(handle,new IntPtr(patchedAddress),patched,(UIntPtr)patched.Length,out bytesRead)
                                && bytesRead.ToUInt64()==(ulong)patched.Length && IsPatched(profile,patched))
                                return new ScanResult {ProcessId=target.Id,Address=patchedAddress,Path=path,Hash=hash,
                                    Before=profile.Replacement.ToArray(),CanApply=true,AlreadyApplied=true};
                        }
                        if(!approved && profile.Sha256.Length==64)
                            throw new InvalidOperationException("Несовместимая сборка Minecraft: "+module.FileVersionInfo.FileVersion+". Профиль: "+profile.Name+".");
                        throw new InvalidOperationException("Signature not found. This profile does not match the running build.");
                    }
                    byte[] before=new byte[profile.Replacement.Length]; UIntPtr got;
                    long address=matches.Single();
                    if(profile.ExpectedRva!=0 && address-module.BaseAddress.ToInt64()!=profile.ExpectedRva)throw new InvalidOperationException("Signature found at unexpected RVA; profile rejected");
                    if(!Native.ReadProcessMemory(handle,new IntPtr(address),before,(UIntPtr)before.Length,out got) || got.ToUInt64()!=(ulong)before.Length)throw new System.ComponentModel.Win32Exception();
                    return new ScanResult { ProcessId=target.Id,Address=address,Path=path,Hash=hash,Before=before,
                        CanApply=approved };
                } finally { Native.CloseHandle(handle); }
            } finally { foreach(Process p in processes)p.Dispose(); }
        }
        static bool IsPatched(Profile profile,byte[] bytes) {
            for(int i=0;i<bytes.Length;i++) {
                if(i<profile.Replacement.Length) {
                    if(bytes[i]!=profile.Replacement[i])return false;
                } else if(profile.Mask[i] && bytes[i]!=profile.Pattern[i])return false;
            }
            return true;
        }
        public static void Apply(Profile profile,ScanResult result) {
            if(!result.CanApply || HashFile(result.Path)!=profile.Sha256)throw new InvalidOperationException("Target SHA256 is not approved by profile");
            // Revalidate the process, hash and target bytes immediately before writing.
            ScanResult fresh=Scan(profile);
            if(fresh.ProcessId!=result.ProcessId || fresh.Address!=result.Address || !fresh.CanApply)throw new InvalidOperationException("Target changed; rescan required");
            if(fresh.AlreadyApplied)return;
            if(result.AlreadyApplied || !fresh.Before.SequenceEqual(result.Before))throw new InvalidOperationException("Target changed; rescan required");
            IntPtr h=Native.OpenProcess(0x438,false,result.ProcessId);
            if(h==IntPtr.Zero)throw new System.ComponentModel.Win32Exception();
            try {
                byte[] current=new byte[result.Before.Length]; UIntPtr read,written;
                if(!Native.ReadProcessMemory(h,new IntPtr(result.Address),current,(UIntPtr)current.Length,out read) || read.ToUInt64()!=(ulong)current.Length || !current.SequenceEqual(result.Before))throw new InvalidOperationException("Target bytes changed");
                uint oldProtection;
                if(!Native.VirtualProtectEx(h,new IntPtr(result.Address),(UIntPtr)current.Length,0x40,out oldProtection))throw new System.ComponentModel.Win32Exception();
                try {
                bool wrote=Native.WriteProcessMemory(h,new IntPtr(result.Address),profile.Replacement,(UIntPtr)profile.Replacement.Length,out written);
                byte[] check=new byte[profile.Replacement.Length];
                bool valid=wrote && written.ToUInt64()==(ulong)check.Length && Native.ReadProcessMemory(h,new IntPtr(result.Address),check,(UIntPtr)check.Length,out read) && read.ToUInt64()==(ulong)check.Length && check.SequenceEqual(profile.Replacement);
                if(!valid) {
                    UIntPtr restored;
                    bool rollback=Native.WriteProcessMemory(h,new IntPtr(result.Address),result.Before,(UIntPtr)result.Before.Length,out restored);
                    Native.FlushInstructionCache(h,new IntPtr(result.Address),(UIntPtr)current.Length);
                    throw new InvalidOperationException("Write verification failed; rollback "+(rollback && restored.ToUInt64()==(ulong)current.Length?"written":"FAILED"));
                }
                if(!Native.FlushInstructionCache(h,new IntPtr(result.Address),(UIntPtr)check.Length))throw new System.ComponentModel.Win32Exception();
                } finally {
                    uint ignored;
                    if(!Native.VirtualProtectEx(h,new IntPtr(result.Address),(UIntPtr)current.Length,oldProtection,out ignored))throw new System.ComponentModel.Win32Exception();
                }
            } finally { Native.CloseHandle(h); }
        }
    }
    public static class Program {
        [STAThread] public static int Main(string[] args) {
            if(args.Length==2 && args[0]=="--preview") {
                Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
                using(var form=new MainForm(true))using(var bitmap=new System.Drawing.Bitmap(form.Width,form.Height)){
                    form.ShowInTaskbar=false;form.Opacity=0;form.Show();form.DrawToBitmap(bitmap,new System.Drawing.Rectangle(0,0,form.Width,form.Height));bitmap.Save(args[1],System.Drawing.Imaging.ImageFormat.Png);form.Hide();
                }
                return 0;
            }
            if(args.Length==3 && args[0]=="--inspect") {
                try {
                    Profile profile=Profile.Load(BundledFiles.Get("original.xml",Path.Combine("profiles","original.xml")));
                    File.WriteAllText(args[2],FileAnalysis.Analyze(args[1],profile),System.Text.Encoding.UTF8);
                    return 0;
                }catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
            }
            if(args.Length==1 && args[0]=="--self-test") {
                var p=new Profile {Pattern=new byte[]{1,0,3},Mask=new bool[]{true,false,true}};
                if(!Matcher.Find(new byte[]{9,1,8,3},4,p).SequenceEqual(new int[]{1}))return 1;
                if(Matcher.Find(new byte[]{1,8},2,p).Any())return 2;
                if(Matcher.Find(new byte[]{1,8,2},3,p).Any())return 3;
                if(!Matcher.Find(new byte[]{1,8,3,1,7,3},6,p).SequenceEqual(new int[]{0,3}))return 4;
                Console.WriteLine("PASS: wildcard, last offset, short buffer, mismatch, multiple matches");return 0;
            }
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Application.Run(new MainForm());return 0;
        }
    }
}
