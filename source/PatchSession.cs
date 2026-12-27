using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace CmdPause {
 public sealed class PatchSession : IDisposable {
  public const string SupportedHash="1BB33BA52542419C7606536BA7E7AD5032FE642268C3029E688229B1E69D116B";
  public const int PatchRva=0x1A1613A;
  public static readonly byte[] Original={0x33,0xc9,0xe8,0xef,0xfd,0xe0,0xff,0x48,0x85,0xc0,0x74,0x51};
  // PauseState.Start: call NormalState.Start (minimap + hotkeys), then its own epilogue.
  // BattleTimeKeeper.SetPause(true) has already run. No simulation gate is changed.
  public static readonly byte[] Replacement={0x33,0xc9,0xe8,0x9f,0xf5,0xff,0xff,0xe9,0x4c,0,0,0};
  public sealed class CodePatch {
   public readonly int Rva; public readonly byte[] Original,Replacement;
   public CodePatch(int rva,byte[] original,byte[] replacement){Rva=rva;Original=original;Replacement=replacement;}
  }
  public static readonly CodePatch[] Patches={
   new CodePatch(PatchRva,Original,Replacement),
   // Only these mouse-gesture handlers ignore IsPaused. The global pause query,
   // simulation clock, physics pause, and menu blocking remain unchanged.
   new CodePatch(0x18E2CCA,new byte[]{0xe8,0x11,0xce,0x12,0},new byte[]{0x31,0xc0,0x90,0x90,0x90}),
   new CodePatch(0x18E3072,new byte[]{0xe8,0x69,0xca,0x12,0},new byte[]{0x31,0xc0,0x90,0x90,0x90}),
   // Keep battle audio continuous across tactical pause/resume.
   new CodePatch(0x1A16117,new byte[]{0xe8,0x04,0x79,0x4c,0},new byte[]{0x90,0x90,0x90,0x90,0x90}),
   new CodePatch(0x1A1623F,new byte[]{0xe8,0xdc,0x77,0x4c,0},new byte[]{0x90,0x90,0x90,0x90,0x90})
  };
  IntPtr handle; long previewMemory; CodePatch[] activePatches=Patches; long imageBase; bool applied; int serviceIndex=-1;
  [DllImport("kernel32.dll",SetLastError=true)]static extern IntPtr OpenProcess(uint rights,bool inherit,int pid);
  [DllImport("kernel32.dll",SetLastError=true)]static extern bool ReadProcessMemory(IntPtr h,IntPtr a,byte[] b,UIntPtr n,out UIntPtr got);
  [DllImport("kernel32.dll",SetLastError=true)]static extern bool WriteProcessMemory(IntPtr h,IntPtr a,byte[] b,UIntPtr n,out UIntPtr got);
  [DllImport("kernel32.dll",SetLastError=true)]static extern bool VirtualProtectEx(IntPtr h,IntPtr a,UIntPtr n,uint protect,out uint previous);
  [DllImport("kernel32.dll",SetLastError=true)]static extern bool FlushInstructionCache(IntPtr h,IntPtr a,UIntPtr n);
  [DllImport("kernel32.dll",SetLastError=true)]static extern IntPtr VirtualAllocEx(IntPtr h,IntPtr address,UIntPtr size,uint type,uint protection);
  [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr h);
  public static void ValidateFile(string file){
   using(var sha=SHA256.Create())using(var stream=File.OpenRead(file)){
    string hash=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
    if(hash!=SupportedHash)throw new InvalidOperationException("This game build is not supported by CmdPause.\r\nSupported: Terran Command 6.5.0 (580b8e7586).\r\nNo patch was applied.\r\n\r\nGameAssembly SHA-256: "+hash);
   }
  }
  public PatchSession(int pid){
   using(var p=Process.GetProcessById(pid)){
    if(!string.Equals(Path.GetFileName(p.MainModule.FileName),Discovery.Exe,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("The selected process is not Terran Command.");
    var module=p.Modules.Cast<ProcessModule>().FirstOrDefault(m=>m.ModuleName.Equals("GameAssembly.dll",StringComparison.OrdinalIgnoreCase));
    if(module==null)throw new InvalidOperationException("Game runtime is not ready. Wait for the game window, then click Save & Play again.");
    ValidateFile(module.FileName);imageBase=module.BaseAddress.ToInt64();
   }
   handle=OpenProcess(0x438,false,pid);
   if(handle==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error(),"Cannot access the game. Run the game and CmdPause at the same privilege level.");
  }
  byte[] Read(long address,int size){
   if(address<0x10000||size<0||size>65536)throw new IOException("Invalid game memory address.");
   var b=new byte[size];UIntPtr got;
   if(!ReadProcessMemory(handle,new IntPtr(address),b,new UIntPtr((uint)size),out got)||got.ToUInt64()!=(ulong)size)throw new IOException("Game memory is unavailable.");return b;
  }
  long Ptr(long address){return BitConverter.ToInt64(Read(address,8),0);}
  string ClassName(long instance){long type=Ptr(instance);long name=Ptr(type+0x10);byte[] b=Read(name,96);int end=Array.IndexOf(b,(byte)0);return Encoding.UTF8.GetString(b,0,end<0?b.Length:end);}
  void Write(int rva,byte[] bytes){
   IntPtr address=new IntPtr(imageBase+rva);UIntPtr size=new UIntPtr((uint)bytes.Length);uint old;
   if(!VirtualProtectEx(handle,address,size,0x40,out old))throw new Win32Exception(Marshal.GetLastWin32Error());
   try{UIntPtr got;if(!WriteProcessMemory(handle,address,bytes,size,out got)||got.ToUInt64()!=(ulong)bytes.Length)throw new IOException("Could not apply the temporary patch.");}
   finally{uint ignored;VirtualProtectEx(handle,address,size,old,out ignored);FlushInstructionCache(handle,address,size);}
   if(!Read(imageBase+rva,bytes.Length).SequenceEqual(bytes))throw new IOException("Patch verification failed.");
  }
  public static readonly int[] PreviewSites={0x185050C,0x1850DA4,0x1850DC0,0x1965288,0x1F63AB0,0x1F63E10,0x1965C60};
  public static readonly byte[][] PreviewOriginal={
   new byte[]{0x49,0x8b,0x4c,0x24,0x38,0x48,0x85,0xc9},
   new byte[]{0x4c,0x8b,0xa4,0x24,0xf0,0x07,0,0,0x0f,0x84,0x1e,0xf5,0xff,0xff,0x45,0x33,0xe4},
   new byte[]{0x45,0x3b,0x65,0x18,0x0f,0x8d,0x27,0x0c,0,0},
   new byte[]{0x48,0x8b,0x44,0xd9,0x20},
   new byte[]{0x48,0x89,0x5c,0x24,0x10},
   new byte[]{0x48,0x89,0x5c,0x24,0x08},
   new byte[]{0x48,0x89,0x5c,0x24,0x18}};
  sealed class MachineCode {
   public List<byte> Bytes=new List<byte>(); public long Address;
   public MachineCode(long address){Address=address;}
   public void Add(params byte[] bytes){Bytes.AddRange(bytes);}
   public void Rel(long target){Bytes.AddRange(BitConverter.GetBytes(checked((int)(target-(Address+Bytes.Count+4)))));}
   public void Pad(int size){while(Bytes.Count<size)Add(0x90);if(Bytes.Count!=size)throw new InvalidOperationException("Code section overflow.");}
   public void Jump(long target){Add(0xe9);Rel(target);}
   public void Condition(byte code,long target){Add(0x0f,code);Rel(target);}
   public void Flag(long flag){Add(0x80,0x3d);Rel(flag-1);Add(0);}
  }
  public static byte[] BuildPreviewCode(long address,long module){
   byte[] result=new byte[4096];long flag=address+4096;
   var a=new MachineCode(address);a.Flag(flag);
   // Paused: reuse native queued-order drawing with the active order first.
   a.Condition(0x84,address+48);
   a.Add(0x0f,0x57,0xc0,0x0f,0x11,0x44,0x24,0x60);
   a.Add(0x48,0x8b,0x84,0x24,0xe8,0,0,0,0x4c,0x8b,0x68,0x10,0x4c,0x89,0x6c,0x24,0x48);
   a.Jump(module+0x1850CD6);
   while(a.Bytes.Count<48)a.Add(0x90);
   a.Add(PreviewOriginal[0]);a.Jump(module+0x1850514);a.Bytes.CopyTo(result,0);
   var b=new MachineCode(address+128);
   // Preserve the preceding test's flags, and leave DB5 (every loop backedge)
   // intact. -1 is a synthetic active-order index, never passed to get_Item.
   b.Add(0x4c,0x8b,0xa4,0x24,0xf0,0x07,0,0);b.Condition(0x84,module+0x18502D0);
   b.Flag(flag);b.Condition(0x84,address+166);
   b.Add(0x41,0xbc,0xff,0xff,0xff,0xff);b.Jump(module+0x1850DB5);
   b.Add(0x45,0x33,0xe4);b.Jump(module+0x1850DB5);b.Bytes.CopyTo(result,128);
   var c=new MachineCode(address+256);c.Add(0x41,0x83,0xfc,0xff);c.Condition(0x85,address+287);
   // The native prologue copies only the trailing 128 active-order bytes to
   // the queue-item scratch area. Supply its missing type/target first.
   c.Add(0x0f,0x10,0x84,0x24,0x50,0x04,0,0,0x0f,0x11,0x84,0x24,0x70,0x05,0,0);c.Jump(module+0x1850DE4);
   c.Add(0x45,0x3b,0x65,0x18);c.Condition(0x8d,module+0x18519F1);c.Jump(module+0x1850DCA);c.Bytes.CopyTo(result,256);
   // Native binding lookup: Pause is fixed to unmodified Space in slot zero;
   // vanilla/legacy JumpToPing Space resolves to P; other Space binds are inert.
   var d=new MachineCode(address+384);d.Add(PreviewOriginal[3]);d.Add(0x83,0xfe,0x0d);d.Condition(0x85,address+424);
   d.Add(0x31,0xc0,0x85,0xdb);d.Condition(0x85,address+472);d.Add(0xb8,0x20,0,0,0);d.Jump(address+472);
   d.Pad(40);d.Add(0x83,0xf8,0x20);d.Condition(0x85,address+472);d.Add(0x83,0xfe,0x0f);d.Condition(0x85,address+464);
   d.Add(0xb8,0x70,0,0,0);d.Jump(address+472);d.Pad(80);d.Add(0x31,0xc0);d.Pad(88);d.Jump(module+0x196528D);d.Bytes.CopyTo(result,384);
   // Reject Space before the Controls UI can clear conflicting assignments.
   var e=new MachineCode(address+512);e.Add(0x83,0xfa,0x20);e.Condition(0x84,address+608);
   e.Add(0x48,0x8b,0x41,0x78,0x48,0x85,0xc0);e.Condition(0x84,address+560);
   e.Add(0x83,0x78,0x40,0x0d);e.Condition(0x84,address+608);
   e.Pad(48);e.Add(PreviewOriginal[4]);e.Jump(module+0x1F63AB5);e.Pad(96);e.Add(0xc3);e.Bytes.CopyTo(result,512);
   // Do not enter key capture for Pause (including its secondary binding).
   var f=new MachineCode(address+640);f.Add(0x48,0x85,0xd2);f.Condition(0x84,address+688);
   f.Add(0x83,0x7a,0x40,0x0d);f.Condition(0x84,address+736);
   f.Pad(48);f.Add(PreviewOriginal[5]);f.Jump(module+0x1F63E15);f.Pad(96);f.Add(0xc3);f.Bytes.CopyTo(result,640);
   // Enforce the same rule at the native binding setter, including clear/reset.
   var g=new MachineCode(address+768);g.Add(0x83,0xfa,0x0d);g.Condition(0x84,address+864);
   g.Add(0x41,0x83,0xf8,0x20);g.Condition(0x84,address+864);
   g.Add(PreviewOriginal[6]);g.Jump(module+0x1965C65);g.Pad(96);g.Add(0xc3);g.Bytes.CopyTo(result,768);
   return result;
  }
  void PreparePreview(){
   foreach(int i in Enumerable.Range(0,PreviewSites.Length))if(!Read(imageBase+PreviewSites[i],PreviewOriginal[i].Length).SequenceEqual(PreviewOriginal[i]))throw new InvalidOperationException("Order display code has been modified. No patch was applied.");
   for(long distance=0x10000000;distance<0x70000000&&previewMemory==0;distance+=0x10000){
    var allocation=VirtualAllocEx(handle,new IntPtr((imageBase+distance)&~0xffffL),new UIntPtr(8192),0x3000,4);
    previewMemory=allocation.ToInt64();
   }
   if(previewMemory==0)throw new Win32Exception(Marshal.GetLastWin32Error(),"Cannot allocate order preview code.");
   byte[] code=BuildPreviewCode(previewMemory,imageBase);UIntPtr written;
   if(!WriteProcessMemory(handle,new IntPtr(previewMemory),code,new UIntPtr((uint)code.Length),out written)||written.ToUInt64()!=(ulong)code.Length)throw new IOException("Cannot write order preview code.");
   uint old;if(!VirtualProtectEx(handle,new IntPtr(previewMemory),new UIntPtr(4096),0x20,out old))throw new Win32Exception(Marshal.GetLastWin32Error());
   FlushInstructionCache(handle,new IntPtr(previewMemory),new UIntPtr(4096));
   var all=new List<CodePatch>(Patches);
   for(int i=0;i<PreviewSites.Length;i++){var hook=new MachineCode(imageBase+PreviewSites[i]);hook.Jump(previewMemory+i*128);while(hook.Bytes.Count<PreviewOriginal[i].Length)hook.Add(0x90);all.Add(new CodePatch(PreviewSites[i],PreviewOriginal[i],hook.Bytes.ToArray()));}
   activePatches=all.ToArray();
  }
  public void SetOrderPreview(bool paused){
   if(previewMemory==0)return;UIntPtr written;byte[] flag={(byte)(paused?1:0)};
   if(!WriteProcessMemory(handle,new IntPtr(previewMemory+4096),flag,new UIntPtr(1),out written)||written.ToUInt64()!=1)throw new IOException("Cannot update order preview state.");
  }
  public void Apply(){
   foreach(var patch in Patches){
    byte[] current=Read(imageBase+patch.Rva,patch.Original.Length);
    if(!current.SequenceEqual(patch.Original)&&!current.SequenceEqual(patch.Replacement))throw new InvalidOperationException("Unexpected game code: another mod may already modify this function. No patch was applied.");
   }
   PreparePreview();int touched=0;
   try{foreach(var patch in activePatches){touched++;Write(patch.Rva,patch.Replacement);}applied=true;}
   catch{for(int i=touched-1;i>=0;i--)try{Write(activePatches[i].Rva,activePatches[i].Original);}catch{}throw;}
  }
  long BattleService(){
    // App static fields -> composite DI container -> resolved service array.
    long type=Ptr(imageBase+0x3C22EE8),fields=Ptr(type+0xB8),container=Ptr(fields+0x30),array=Ptr(container+0x10);
    int count=BitConverter.ToInt32(Read(array+0x18,4),0);if(count<1||count>4096)return 0;
    long service=0;
    if(serviceIndex>=0&&serviceIndex<count){service=Ptr(array+0x20+serviceIndex*8);if(service==0||ClassName(service)!="BattleStateServiceV2"){service=0;serviceIndex=-1;}}
    if(service==0){byte[] items=Read(array+0x20,count*8);for(int i=0;i<count;i++){long item=BitConverter.ToInt64(items,i*8);if(item!=0&&ClassName(item)=="BattleStateServiceV2"){serviceIndex=i;service=item;break;}}}
    return service;
  }
  public bool IsTacticalPaused(){try{long service=BattleService();return service!=0&&ClassName(Ptr(service+0x10))=="PauseState";}catch{return false;}}
  public bool RequestTacticalPauseToggle(){
   long service;
   try { service=BattleService();if(service==0)return false;long active=Ptr(service+0x10);if(active==0)return false;
    string state=ClassName(active);if(state!="NormalState"&&state!="PauseState")return false;
   } catch(IOException) { return false; }
   // Same single-byte request as BattleStateServiceV2.RequestPauseToggle.
   // The game consumes it on its own update thread; no UI button/SFX is invoked.
   UIntPtr written;byte[] request={1};
   if(!WriteProcessMemory(handle,new IntPtr(service+0x1A),request,new UIntPtr(1),out written)||written.ToUInt64()!=1)throw new IOException("Could not request tactical pause.");
   return true;
  }
  public void Dispose(){
   if(handle==IntPtr.Zero)return;
   try{SetOrderPreview(false);}catch{}
   // Keep the small code allocation until game exit: a render thread may still
   // be returning through it while the entry instructions are restored.
   if(applied)foreach(var patch in activePatches.Reverse())try{if(Read(imageBase+patch.Rva,patch.Replacement.Length).SequenceEqual(patch.Replacement))Write(patch.Rva,patch.Original);}catch{}
   CloseHandle(handle);handle=IntPtr.Zero;applied=false;
  }
 }
 public sealed class PauseBadge : NativeWindow, IDisposable {
  [StructLayout(LayoutKind.Sequential)]struct POINT{public int X,Y;public POINT(int x,int y){X=x;Y=y;}}
  [StructLayout(LayoutKind.Sequential)]struct SIZE{public int X,Y;public SIZE(int x,int y){X=x;Y=y;}}
  [StructLayout(LayoutKind.Sequential)]struct RECT{public int Left,Top,Right,Bottom;}
  [StructLayout(LayoutKind.Sequential,Pack=1)]struct BLEND{public byte Op,Flags,Alpha,Format;}
  [DllImport("user32.dll")]static extern bool GetClientRect(IntPtr w,out RECT r);
  [DllImport("user32.dll")]static extern bool ClientToScreen(IntPtr w,ref POINT p);
  [DllImport("user32.dll")]static extern bool IsIconic(IntPtr w);
  [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr w,int command);
  [DllImport("user32.dll",SetLastError=true)]static extern bool SetWindowPos(IntPtr w,IntPtr after,int x,int y,int cx,int cy,uint flags);
  [DllImport("user32.dll")]static extern IntPtr GetDC(IntPtr w);
  [DllImport("user32.dll")]static extern int ReleaseDC(IntPtr w,IntPtr dc);
  [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr dc);
  [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
  [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
  [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr dc);
  [DllImport("user32.dll",SetLastError=true)]static extern bool UpdateLayeredWindow(IntPtr w,IntPtr screen,ref POINT pos,ref SIZE size,IntPtr source,ref POINT origin,uint key,ref BLEND blend,uint flags);
  bool visible;const int Width=240,Height=48;
  public PauseBadge(Process game){
   // Native popup only: no Form.Show, child controls, focus, or activation.
   CreateHandle(new CreateParams{Parent=game.MainWindowHandle,Caption="CmdPause status",Style=unchecked((int)0x80000000),ExStyle=0x080800A8,Width=Width,Height=Height});
   using(var bitmap=new Bitmap(Width,Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb)){
    using(var g=Graphics.FromImage(bitmap))using(var path=new System.Drawing.Drawing2D.GraphicsPath())using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})using(var family=new FontFamily("Segoe UI")){
     g.Clear(Color.Transparent);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
     path.AddString("Paused",family,(int)FontStyle.Bold,26,new Rectangle(0,0,Width,Height),format);
     using(var outline=new Pen(Color.FromArgb(220,0,0,0),2)){g.DrawPath(outline,path);}using(var yellow=new SolidBrush(Color.FromArgb(255,220,30))){g.FillPath(yellow,path);}
    }
    IntPtr screen=GetDC(IntPtr.Zero),memory=CreateCompatibleDC(screen),pixels=bitmap.GetHbitmap(Color.FromArgb(0)),old=SelectObject(memory,pixels);
    try{var pos=new POINT(0,0);var size=new SIZE(Width,Height);var origin=new POINT(0,0);var blend=new BLEND{Alpha=255,Format=1};if(!UpdateLayeredWindow(Handle,screen,ref pos,ref size,memory,ref origin,0,ref blend,2))throw new Win32Exception(Marshal.GetLastWin32Error());}
    finally{SelectObject(memory,old);DeleteObject(pixels);DeleteDC(memory);ReleaseDC(IntPtr.Zero,screen);}
   }
  }
  protected override void WndProc(ref Message m){if(m.Msg==0x84){m.Result=new IntPtr(-1);return;}if(m.Msg==0x21){m.Result=new IntPtr(3);return;}base.WndProc(ref m);}
  public void RefreshState(Process game,bool focused,bool paused,bool typing){
   game.Refresh();IntPtr window=game.MainWindowHandle;
   if(!focused||!paused||window==IntPtr.Zero||IsIconic(window)){if(visible){ShowWindow(Handle,0);visible=false;}return;}
   RECT r;var origin=new POINT(0,0);if(!GetClientRect(window,out r)||!ClientToScreen(window,ref origin))return;
   var next=new Point(origin.X+(r.Right-r.Left-Width)/2,origin.Y+12);
   if(!visible)ShowWindow(Handle,4);
   if(SetWindowPos(Handle,new IntPtr(-1),next.X,next.Y,Width,Height,0x10|0x40)){visible=true;}
  }
  public void Dispose(){if(Handle!=IntPtr.Zero)DestroyHandle();}
 }
}


