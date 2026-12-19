using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using ItemDelayFix;
public static class IntegrationTest {
 [DllImport("kernel32.dll",SetLastError=true)] static extern IntPtr VirtualAlloc(IntPtr address,UIntPtr size,uint allocation,uint protection);
 [DllImport("kernel32.dll")] static extern bool VirtualFree(IntPtr address,UIntPtr size,uint type);
 [UnmanagedFunctionPointer(CallingConvention.Winapi)] delegate void SetCooldown(IntPtr instance,long value);
 static void CheckCooldownSetter() {
  var profile=Profile.Load(Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","..","profiles","original.xml")));
  IntPtr code=VirtualAlloc(IntPtr.Zero,(UIntPtr)4096,0x3000,0x40),instance=Marshal.AllocHGlobal(0x400);
  if(code==IntPtr.Zero)throw new System.ComponentModel.Win32Exception();
  try {
   Marshal.Copy(profile.Pattern,0,code,profile.Pattern.Length);
   var setter=(SetCooldown)Marshal.GetDelegateForFunctionPointer(code,typeof(SetCooldown));
   setter(instance,1234567);
   if(Marshal.ReadInt64(instance,0x338)!=1234567)throw new Exception("Original cooldown setter semantics changed");
   Marshal.Copy(profile.Replacement,0,code,profile.Replacement.Length);
   Native.FlushInstructionCache(Process.GetCurrentProcess().Handle,code,(UIntPtr)profile.Replacement.Length);
   foreach(long value in new long[]{0,200000000,Int64.MaxValue,Int64.MinValue}) {
    Marshal.WriteInt64(instance,0x338,1234567);setter(instance,value);
    if(Marshal.ReadInt64(instance,0x338)!=0)throw new Exception("Cooldown setter must clear the shared deadline");
   }
   Console.WriteLine("PASS: original and patched cooldown setter executed on own allocated memory");
  } finally {VirtualFree(code,UIntPtr.Zero,0x8000);Marshal.FreeHGlobal(instance);}
 }
 public static int Main(string[] args) {
  CheckCooldownSetter();
  var process=Process.Start(new ProcessStartInfo(args[0]){UseShellExecute=false,CreateNoWindow=true});
  try {
   var profile=new Profile {Name="Own inert fixture",ProcessName="PatchFixture",Sha256=Engine.HashFile(args[0]),Pattern=new byte[]{0xF1,0xE2,0xD3,0xC4,0xB5,0xA6,0x97,0x88,0x79,0x6A,0x5B,0x4C,0x3D,0x2E,0x1F,0x10,0xF0,0xE1,0xD2,0xC3,0xB4,0xA5,0x96,0x87,0x78,0x69,0x5A,0x4B,0x3C,0x2D,0x1E,0x0F},Replacement=new byte[]{0x90,0x90,0x90,0x90,0x90,0x90},Mask=Enumerable.Repeat(true,32).ToArray()};
   System.Threading.Thread.Sleep(400);
   var result=Engine.Scan(profile);
   if(!result.CanApply)throw new Exception("Expected hash match");
   profile.ExpectedRva=1;
   bool rejected=false;
   try{Engine.Scan(profile);}catch(InvalidOperationException){rejected=true;}
   if(!rejected)throw new Exception("Wrong RVA not rejected");
   profile.ExpectedRva=0;
   profile.Sha256=new string('0',64);
   if(Engine.Scan(profile).CanApply)throw new Exception("Wrong hash accepted");
   profile.Sha256=Engine.HashFile(args[0]);
   profile.ExpectedRva=result.Address-process.MainModule.BaseAddress.ToInt64();
   Engine.Apply(profile,result);
   var applied=Engine.Scan(profile);
   if(!applied.CanApply || !applied.AlreadyApplied || applied.Address!=result.Address)throw new Exception("Existing patch not detected");
   Engine.Apply(profile,result);
   Engine.Apply(profile,applied);
   IntPtr handle=Native.OpenProcess(0x410,false,result.ProcessId);
   try {
    byte[] actual=new byte[6];UIntPtr read;
    if(!Native.ReadProcessMemory(handle,new IntPtr(result.Address),actual,(UIntPtr)6,out read) || read.ToUInt64()!=6 || !actual.SequenceEqual(profile.Replacement))throw new Exception("Patched bytes mismatch");
   }finally{Native.CloseHandle(handle);}
   if(Engine.HashFile(args[0])!=profile.Sha256)throw new Exception("Disk file changed");
   Console.WriteLine("PASS: live scan, wrong RVA rejection, wrong hash rejection, memory write/readback, disk unchanged (own inert fixture only)");
   return 0;
  } finally {if(!process.HasExited)process.Kill();process.Dispose();}
 }
}
