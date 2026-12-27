using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Xml.Serialization;

namespace CmdPause {
 public static class Profiles {
  public static string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"StarshipTroopersTC-CmdPause");
  public static bool Start(int pid,string game) {
   Mutex active; if(Mutex.TryOpenExisting("Local\\StarshipTC_CmdPause_"+pid,out active)){active.Dispose();return true;}
   string ready="Local\\CmdPauseReady_"+Guid.NewGuid().ToString("N");
   using(var signal=new EventWaitHandle(false,EventResetMode.ManualReset,ready)) {
    var si=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"--run "+pid+" "+game+" "+ready);
    si.UseShellExecute=false;si.CreateNoWindow=true;si.WindowStyle=ProcessWindowStyle.Hidden;
    using(var child=Process.Start(si)) {
     for(int i=0;i<100;i++){if(signal.WaitOne(100))return true;if(child.HasExited)throw new Exception("Hotkey helper could not start. See its error message.");}
     if(!child.HasExited)child.Kill();throw new Exception("Hotkey helper did not become ready.");
    }
   }
  }
 }
 public sealed class AboutDialog : Form {
  static readonly Color Gold=Color.FromArgb(245,199,66);
  public AboutDialog(){
   Text="About Starship Troopers TC - CmdPause";ClientSize=new Size(660,730);StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;Font=new Font("Segoe UI",10);BackColor=Color.FromArgb(34,35,37);ForeColor=Color.FromArgb(220,223,227);AutoScaleMode=AutoScaleMode.Dpi;
   var header=new Panel{Dock=DockStyle.Top,Height=132,BackColor=Color.FromArgb(17,18,20)};
   header.Controls.Add(new Panel{Dock=DockStyle.Top,Height=4,BackColor=Gold});
   header.Controls.Add(new Label{Text="Starship Troopers TC",AutoSize=true,Location=new Point(36,22),ForeColor=Color.FromArgb(249,246,238),Font=new Font("Segoe UI",20,FontStyle.Bold)});
   header.Controls.Add(new Label{Text="CmdPause",AutoSize=true,Location=new Point(36,72),ForeColor=Gold,Font=new Font("Segoe UI",20,FontStyle.Bold)});
   var bottom=new Panel{Dock=DockStyle.Bottom,Width=660,Height=64};
   var close=new Button{Text="Close",DialogResult=DialogResult.Cancel,Size=new Size(128,36),Location=new Point(496,14),Anchor=AnchorStyles.Right|AnchorStyles.Top,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(58,59,61),ForeColor=Color.White};bottom.Controls.Add(close);CancelButton=close;
   var body=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(36,24,28,12)};
   AddText(body,"MOD AUTHOR",true);AddText(body,"Sloul Des Tucs",false);
   AddText(body,"CREDITS",true);AddText(body,"Developed with assistance from OpenAI Codex.",false);
   AddText(body,"DISCLAIMER",true);AddText(body,"Starship Troopers TC - CmdPause is an unofficial fan-made utility for Starship Troopers: Terran Command. It is not affiliated with or endorsed by The Artistocrats or Slitherine. Starship Troopers and related trademarks belong to their respective owners. No game assets are included. Intended for single-player play; multiplayer use is unsupported.",false);
   AddText(body,"Join us !",true);AddText(body,"Join us at Pause Tacticality for more games and RTS featuring tactical pause:",false);
   var link=new LinkLabel{Text="https://steamcommunity.com/groups/pausetacticality",AutoSize=true,MaximumSize=new Size(570,0),LinkColor=Color.FromArgb(0,190,215),ActiveLinkColor=Gold,Margin=new Padding(0,0,0,12)};
   link.LinkClicked+=(sender,e)=>{try{Process.Start(new ProcessStartInfo("https://steamcommunity.com/groups/pausetacticality"){UseShellExecute=true});}catch(Exception ex){MessageBox.Show(this,ex.Message,"Could not open link");}};body.Controls.Add(link);
   Controls.Add(body);Controls.Add(bottom);Controls.Add(header);
   Height=Math.Min(Height,Screen.FromControl(this).WorkingArea.Height-40);
  }
  static void AddText(Control parent,string text,bool title){parent.Controls.Add(new Label{Text=text,AutoSize=true,MaximumSize=new Size(570,0),ForeColor=title&&text!="Join us !"?Gold:Color.FromArgb(220,223,227),Font=new Font("Segoe UI",10,title?FontStyle.Bold:FontStyle.Regular),Margin=new Padding(0,text=="Join us !"?18:0,0,text.StartsWith("Join us at Pause Tacticality")?0:(title?12:22))});}
 }

 public sealed class Runtime : ApplicationContext {
  delegate IntPtr HookProc(int code,IntPtr message,IntPtr data);
  [StructLayout(LayoutKind.Sequential)]struct KBD{public uint vk,scan,flags,time;public UIntPtr extra;}
  [DllImport("user32.dll",SetLastError=true)]static extern IntPtr SetWindowsHookEx(int id,HookProc proc,IntPtr module,uint thread);
  [DllImport("user32.dll")]static extern bool UnhookWindowsHookEx(IntPtr hook);
  [DllImport("user32.dll")]static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr message,IntPtr data);
  [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
  [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern IntPtr GetModuleHandle(string name);
  Process game;PatchSession patch;PauseBadge badge;HookProc callback;IntPtr hook;EventWaitHandle stopSignal;
  System.Windows.Forms.Timer timer;NotifyIcon tray;bool held,requested,cleaned;
  bool Focus(){uint pid;GetWindowThreadProcessId(GetForegroundWindow(),out pid);return pid==(uint)game.Id;}
  public static bool Reserved(int vk){return vk==(int)Keys.Space;}
  bool PlainSpace(){return (GetAsyncKeyState(16)&0x8000)==0&&(GetAsyncKeyState(17)&0x8000)==0&&(GetAsyncKeyState(18)&0x8000)==0;}
  IntPtr Handle(int code,IntPtr message,IntPtr data){
   if(code<0)return CallNextHookEx(hook,code,message,data);
   KBD key=(KBD)Marshal.PtrToStructure(data,typeof(KBD));
   if(!Reserved((int)key.vk))return CallNextHookEx(hook,code,message,data);
   bool up=(key.flags&0x80)!=0;
   if(held){if(up)held=false;return (IntPtr)1;}
   if(!Focus()||up)return CallNextHookEx(hook,code,message,data);
   held=true;if(PlainSpace())requested=true;return (IntPtr)1;
  }
  public Runtime(int pid){try{
   game=Process.GetProcessById(pid);patch=new PatchSession(pid);patch.Apply();
   stopSignal=new EventWaitHandle(false,EventResetMode.ManualReset,"Local\\StarshipTC_CmdPause_Stop_"+pid);
   badge=new PauseBadge(game);callback=Handle;hook=SetWindowsHookEx(13,callback,GetModuleHandle(null),0);
   if(hook==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error());
   tray=new NotifyIcon{Icon=SystemIcons.Application,Visible=true,Text="CmdPause: Space tactical pause"};
   var menu=new ContextMenuStrip();menu.Items.Add("Open CmdPause",null,(s,e)=>Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location){UseShellExecute=true}));
   menu.Items.Add("Stop mod and restore game code",null,(s,e)=>ExitThread());tray.ContextMenuStrip=menu;
   timer=new System.Windows.Forms.Timer{Interval=100};timer.Tick+=(s,e)=>{
    if(game.HasExited||stopSignal.WaitOne(0)){ExitThread();return;}
    try{
     if(requested){requested=false;if(Focus())patch.RequestTacticalPauseToggle();}
     bool paused=patch.IsTacticalPaused();patch.SetOrderPreview(paused);badge.RefreshState(game,Focus(),paused,false);
     tray.Text=paused?"CmdPause: PAUSED | orders enabled":"CmdPause: Space tactical pause";
    }catch(Exception ex){ExitThread();MessageBox.Show(ex.Message,"CmdPause stopped");}
   };timer.Start();
  }catch{Cleanup();throw;}}
  void Cleanup(){if(cleaned)return;cleaned=true;if(timer!=null){timer.Stop();timer.Dispose();}if(hook!=IntPtr.Zero){UnhookWindowsHookEx(hook);hook=IntPtr.Zero;}if(tray!=null){tray.Visible=false;tray.Dispose();}if(stopSignal!=null)stopSignal.Dispose();if(badge!=null)badge.Dispose();if(patch!=null)patch.Dispose();if(game!=null)game.Dispose();}
  protected override void ExitThreadCore(){Cleanup();base.ExitThreadCore();}
  protected override void Dispose(bool disposing){if(disposing)Cleanup();base.Dispose(disposing);}
 }
 public static class Entry {
  [STAThread]public static int Main(string[] args){
   try{
    Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
    if(args.Length==0){Application.Run(new Launcher());return 0;}
    if(args.Length==1&&args[0]=="--self-test")return Tests.Run(); if(args.Length==2&&args[0]=="--stop"){using(var signal=EventWaitHandle.OpenExisting("Local\\StarshipTC_CmdPause_Stop_"+int.Parse(args[1])))signal.Set();return 0;}
    if(args.Length!=4||args[0]!="--run")return 2;
    int pid=int.Parse(args[1]);bool created;
    using(var mutex=new Mutex(true,"Local\\StarshipTC_CmdPause_"+pid,out created)){
     if(!created)throw new Exception("CmdPause is already running for this game. Saved keybinds apply automatically.");
     try{using(var runtime=new Runtime(pid)){using(var signal=EventWaitHandle.OpenExisting(args[3]))signal.Set();Application.Run(runtime);}}
     finally{mutex.ReleaseMutex();}
    }
    return 0;
   }catch(Exception ex){MessageBox.Show(ex.Message,"Starship Troopers TC - CmdPause",MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;}
  }
 }
}


