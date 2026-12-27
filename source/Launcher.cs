using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CmdPause {
 public static class Discovery {
  public const string Exe="Starship Troopers.exe";
  public static string SavedPath{get{return Path.Combine(Profiles.Root,"installation.txt");}}
  public static bool Valid(string path){try{return File.Exists(path)&&Path.GetFileName(path).Equals(Exe,StringComparison.OrdinalIgnoreCase)&&File.Exists(Path.Combine(Path.GetDirectoryName(path),"GameAssembly.dll"))&&Directory.Exists(Path.Combine(Path.GetDirectoryName(path),"Starship Troopers_Data"));}catch{return false;}}
  static string Candidate(string path){if(string.IsNullOrWhiteSpace(path))return null;try{string file=Directory.Exists(path)?Path.Combine(path,Exe):path;return Valid(file)?Path.GetFullPath(file):null;}catch{return null;}}
  public static Process Running(string path){foreach(var p in Process.GetProcessesByName("Starship Troopers")){try{if(Path.GetFullPath(p.MainModule.FileName).Equals(Path.GetFullPath(path),StringComparison.OrdinalIgnoreCase))return p;}catch{}p.Dispose();}return null;}
  public static IEnumerable<string> SteamLibraries(string root){
   var results=new List<string>();if(string.IsNullOrWhiteSpace(root))return results;results.Add(root);
   try{string vdf=File.ReadAllText(Path.Combine(root,"steamapps","libraryfolders.vdf"));foreach(Match m in Regex.Matches(vdf,"\"(?:path|\\d+)\"\\s+\"([^\"\\r\\n]+)\"")){string path=m.Groups[1].Value.Replace("\\\\","\\");if(Path.IsPathRooted(path))results.Add(path);}}catch{}
   return results.Distinct(StringComparer.OrdinalIgnoreCase);
  }
  public static string Detect(){
   string found;try{found=Candidate(File.ReadAllText(SavedPath).Trim());if(found!=null)return found;}catch{}
   foreach(var p in Process.GetProcessesByName("Starship Troopers")){try{found=Candidate(p.MainModule.FileName);if(found!=null)return found;}catch{}finally{p.Dispose();}}
   var candidates=new List<string>();var steam=new List<string>();var parents=new List<string>();
   foreach(var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})foreach(var view in new[]{RegistryView.Registry32,RegistryView.Registry64}){
    try{using(var root=RegistryKey.OpenBaseKey(hive,view)){
     using(var valve=root.OpenSubKey(@"SOFTWARE\Valve\Steam")){if(valve!=null)foreach(string key in new[]{"SteamPath","InstallPath"}){var v=valve.GetValue(key) as string;if(!string.IsNullOrEmpty(v))steam.Add(v);}}
     foreach(string key in new[]{@"SOFTWARE\GOG.com\Games",@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"})using(var list=root.OpenSubKey(key)){
      if(list==null)continue;foreach(string sub in list.GetSubKeyNames())try{using(var entry=list.OpenSubKey(sub)){
       if(entry==null)continue;bool gog=key.Contains("GOG.com");string name=Convert.ToString(entry.GetValue("DisplayName"));
       if(gog||Regex.IsMatch(name,"Starship.*Troopers",RegexOptions.IgnoreCase))foreach(string field in new[]{"path","installationPath","InstallLocation"}){string v=entry.GetValue(field) as string;if(!string.IsNullOrEmpty(v))candidates.Add(v);}
      }}catch{}
     }
    }}catch{}
   }
   foreach(string program in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)}){
    if(string.IsNullOrEmpty(program))continue;steam.Add(Path.Combine(program,"Steam"));foreach(string sub in new[]{"","GOG Galaxy\\Games","GOG Games","Slitherine"})parents.Add(Path.Combine(program,sub));
   }
   foreach(var d in DriveInfo.GetDrives())try{if(d.IsReady&&d.DriveType==DriveType.Fixed){foreach(string sub in new[]{"Games","GOG Games","GOG Galaxy\\Games","Games\\GOG Galaxy\\Games"})parents.Add(Path.Combine(d.RootDirectory.FullName,sub));foreach(string sub in new[]{"Steam","SteamLibrary","Games\\Steam"})steam.Add(Path.Combine(d.RootDirectory.FullName,sub));}}catch{}
   foreach(string root in steam.Distinct(StringComparer.OrdinalIgnoreCase))foreach(string library in SteamLibraries(root)){
    string common=Path.Combine(library,"steamapps","common");parents.Add(common);
    try{string manifest=File.ReadAllText(Path.Combine(library,"steamapps","appmanifest_1202130.acf"));var m=Regex.Match(manifest,"\"installdir\"\\s+\"([^\"\\r\\n]+)\"");if(m.Success)candidates.Add(Path.Combine(common,m.Groups[1].Value));}catch{}
   }
   foreach(string parent in parents.Distinct(StringComparer.OrdinalIgnoreCase))foreach(string name in new[]{"Starship Troopers - Terran Command","Starship Troopers Terran Command","Starship Troopers"})candidates.Add(Path.Combine(parent,name));
   foreach(string path in candidates.Distinct(StringComparer.OrdinalIgnoreCase)){found=Candidate(path);if(found!=null)return found;}return "";
  }
  public static void Save(string path){if(!Valid(path))throw new IOException("Select Starship Troopers.exe in a complete game installation.");Directory.CreateDirectory(Profiles.Root);string temp=SavedPath+".tmp";File.WriteAllText(temp,Path.GetFullPath(path));if(File.Exists(SavedPath))File.Replace(temp,SavedPath,null);else File.Move(temp,SavedPath);}
 }
 public static class LaunchOptions {
  static string SettingsPath{get{return Path.Combine(Profiles.Root,"skip-launcher.txt");}}
  public static bool LoadSkip(){try{return File.ReadAllText(SettingsPath).Trim()!="false";}catch{return true;}}
  public static void SaveSkip(bool value){Directory.CreateDirectory(Profiles.Root);File.WriteAllText(SettingsPath,value?"true":"false");}
  public static string Manuals(string exe){return Path.Combine(Path.GetDirectoryName(exe),"Manuals");}
  public static ProcessStartInfo StartInfo(string exe,bool skip){
   string folder=Path.GetDirectoryName(exe),target=skip?exe:Path.Combine(folder,"Launcher.exe");
   if(!File.Exists(target))throw new FileNotFoundException(skip?"Game executable was not found.":"Slitherine launcher was not found. Enable Skip Slitherine launcher to start the game directly.",target);
   var info=new ProcessStartInfo(target){WorkingDirectory=folder,UseShellExecute=false};
   // Preserve the Steam application context when starting its game executable
   // directly, instead of asking Steam to relaunch the default launcher entry.
   if(skip){try{var config=new System.Xml.XmlDocument();config.Load(Path.Combine(folder,"Launcher.exe.config"));
    var platform=config.SelectSingleNode("/configuration/appSettings/add[@key='Platform']/@value");
    if(platform!=null&&platform.Value.Equals("Steam",StringComparison.OrdinalIgnoreCase)){
     info.EnvironmentVariables["SteamAppId"]="1202130";info.EnvironmentVariables["SteamGameId"]="1202130";
    }
   }catch{}}
   return info;
  }
 }
 public sealed class MechEmblem : Control {
  public MechEmblem(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);AccessibleName="Wireframe combat mech";}
  static PointF[] Points(float[] xy){var p=new PointF[xy.Length/2];for(int i=0;i<p.Length;i++)p[i]=new PointF(xy[i*2],xy[i*2+1]);return p;}
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   float scale=Math.Min(Width/140f,Height/108f);g.TranslateTransform((Width-140*scale)/2,(Height-108*scale)/2);g.ScaleTransform(scale,scale);
   using(var edge=new Pen(Color.FromArgb(245,199,66),1.25f))using(var fine=new Pen(Color.FromArgb(160,196,148,65),0.7f))using(var bright=new Pen(Color.FromArgb(255,232,173),1f)){
    // Broad armored torso and recessed cockpit, inspired by the reference mech.
    g.DrawLines(edge,Points(new float[]{43,29,53,19,64,15,76,15,87,19,97,29,91,51,82,63,58,63,49,51,43,29}));
    g.DrawLines(bright,Points(new float[]{57,24,63,20,77,20,83,24,81,31,59,31,57,24}));
    g.DrawLine(fine,70,20,70,31);g.DrawLine(fine,54,34,86,34);
    g.DrawLines(edge,Points(new float[]{58,39,68,39,68,57,56,55,54,44,58,39}));
    g.DrawLines(edge,Points(new float[]{72,39,82,39,86,44,84,55,72,57,72,39}));
    for(int y=43;y<=53;y+=3){g.DrawLine(fine,58,y,65,y);g.DrawLine(fine,75,y,82,y);}
    // Mirrored shoulder shells, arm joints, and articulated legs.
    for(int side=0;side<2;side++){
     var state=g.Save();if(side==1){g.TranslateTransform(140,0);g.ScaleTransform(-1,1);}
     g.DrawLines(edge,Points(new float[]{45,24,27,25,18,32,20,41,42,43,48,35,45,24}));
     g.DrawLine(fine,22,34,42,30);g.DrawLine(fine,22,39,39,36);
     g.DrawEllipse(bright,25,32,6,6);g.DrawEllipse(fine,35,30,7,7);
     g.DrawLines(edge,Points(new float[]{28,25,27,8,31,6,34,25}));g.DrawEllipse(bright,27,5,5,4);
     g.DrawLines(fine,Points(new float[]{25,43,23,50,28,56,36,53,38,43}));
     g.DrawEllipse(edge,25,48,8,8);g.DrawLine(fine,29,56,25,61);
     g.DrawLines(edge,Points(new float[]{59,62,49,66,45,76,54,81,63,72,64,64}));
     g.DrawEllipse(bright,45,76,10,9);
     g.DrawLines(edge,Points(new float[]{46,83,40,96,41,100,55,100,58,94,54,83}));
     g.DrawLines(fine,Points(new float[]{49,85,46,94,53,95,54,86}));
     g.DrawLines(edge,Points(new float[]{41,97,34,101,34,104,56,104,55,100}));
     g.DrawLine(fine,49,68,58,72);g.Restore(state);
    }
    g.DrawLines(edge,Points(new float[]{58,63,62,69,78,69,82,63}));
    // Heavy arm weapon on the left; long barrel on the right.
    g.DrawLines(edge,Points(new float[]{15,56,30,56,34,62,30,70,14,70,11,65,15,56}));
    g.DrawEllipse(bright,8,58,10,11);g.DrawEllipse(fine,10,60,6,7);
    g.DrawLine(fine,18,60,30,60);g.DrawLine(fine,18,65,30,65);
    g.DrawLines(edge,Points(new float[]{106,56,118,56,122,61,119,68,107,68,104,62,106,56}));
    g.DrawLines(bright,Points(new float[]{120,59,136,57,137,61,121,64}));
    g.DrawLines(fine,Points(new float[]{6,22,6,14,16,14}));g.DrawLines(fine,Points(new float[]{124,98,134,98,134,88}));
   }
  }
 }
 public sealed class Launcher : Form {
  TextBox path;Label status;Button play,detect,browse,manual;CheckBox skipLauncher;bool busy;
  public Launcher(){
   Text="Starship Troopers TC - CmdPause";Font=new Font("Segoe UI",9);BackColor=Color.FromArgb(245,243,237);StartPosition=FormStartPosition.CenterScreen;AutoScaleMode=AutoScaleMode.Dpi;MinimumSize=new Size(780,478);ClientSize=new Size(820,440);
   var header=new Panel{Dock=DockStyle.Top,Width=820,Height=124,BackColor=Color.FromArgb(31,39,50)};
   header.Controls.Add(new Panel{Dock=DockStyle.Top,Height=4,BackColor=Color.FromArgb(245,199,66)});
   header.Controls.Add(new MechEmblem{Location=new Point(22,22),Size=new Size(160,86)});
   header.Controls.Add(new Label{Text="Starship Troopers TC",Location=new Point(202,29),AutoSize=true,ForeColor=Color.White,Font=new Font("Segoe UI",22,FontStyle.Bold)});
   header.Controls.Add(new Label{Text="CmdPause",Location=new Point(205,74),AutoSize=true,ForeColor=Color.FromArgb(245,199,66),Font=new Font("Segoe UI",15,FontStyle.Bold)});
   var about=new Button{Text="About",Size=new Size(90,32),Location=new Point(704,23),Anchor=AnchorStyles.Top|AnchorStyles.Right,FlatStyle=FlatStyle.Flat,ForeColor=Color.FromArgb(245,199,66)};about.Click+=(s,e)=>{using(var d=new AboutDialog())d.ShowDialog(this);};header.Controls.Add(about);
   var main=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(28,18,28,20),ColumnCount=1,RowCount=4};
   main.RowStyles.Add(new RowStyle(SizeType.Absolute,26));main.RowStyles.Add(new RowStyle(SizeType.Absolute,36));main.RowStyles.Add(new RowStyle(SizeType.Absolute,40));main.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   main.Controls.Add(new Label{Text="GAME INSTALLATION",AutoSize=true,Font=new Font("Segoe UI",10,FontStyle.Bold)},0,0);
   var paths=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,Margin=new Padding(0)};paths.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));paths.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,88));paths.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,88));
   path=new TextBox{Dock=DockStyle.Fill,ReadOnly=true,BackColor=Color.White,AccessibleName="Game executable path",Margin=new Padding(0,4,7,0)};browse=new Button{Text="Browse...",Dock=DockStyle.Fill};detect=new Button{Text="Detect",Dock=DockStyle.Fill};paths.Controls.Add(path);paths.Controls.Add(browse);paths.Controls.Add(detect);main.Controls.Add(paths,0,1);
   status=new Label{Text="Looking for Terran Command...",UseMnemonic=false,Dock=DockStyle.Fill,ForeColor=Color.FromArgb(70,91,85),Padding=new Padding(0,6,0,0)};main.Controls.Add(status,0,2);
   var summary=new Label{AutoSize=true,Anchor=AnchorStyles.Top|AnchorStyles.Left,Margin=new Padding(0),Text="Tactical pause bound to Space\r\nJump to action bound to P",Font=new Font("Segoe UI",12),Padding=new Padding(12),BackColor=Color.White};
   skipLauncher=new CheckBox{Text="Skip Slitherine launcher",Checked=LaunchOptions.LoadSkip(),AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(0)};
   skipLauncher.CheckedChanged+=(s,e)=>{try{LaunchOptions.SaveSkip(skipLauncher.Checked);}catch(Exception ex){status.Text=ex.Message;}};
   var bottom=new TableLayoutPanel{Dock=DockStyle.Top,Height=120,ColumnCount=2,RowCount=3,Margin=new Padding(0)};
   bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,200));
   bottom.RowStyles.Add(new RowStyle(SizeType.Absolute,32));bottom.RowStyles.Add(new RowStyle(SizeType.Absolute,44));bottom.RowStyles.Add(new RowStyle(SizeType.Absolute,44));
   bottom.Controls.Add(summary,0,0);bottom.SetRowSpan(summary,3);bottom.Controls.Add(skipLauncher,1,0);
   manual=new Button{Text="Game Manual",Dock=DockStyle.Fill,Margin=new Padding(0,0,0,6)};
   manual.Click+=(s,e)=>{try{if(!Discovery.Valid(path.Text))throw new IOException("Select the game installation first.");string folder=LaunchOptions.Manuals(path.Text);if(!Directory.Exists(folder))throw new DirectoryNotFoundException("The Manuals folder was not found in this installation.");Process.Start(new ProcessStartInfo(folder){UseShellExecute=true});}catch(Exception ex){MessageBox.Show(this,ex.Message,"Game Manual");}};
   bottom.Controls.Add(manual,1,1);
   play=new Button{Text="Launch",Dock=DockStyle.Fill,Margin=new Padding(0),FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(196,148,65),ForeColor=Color.White,Font=new Font("Segoe UI",10,FontStyle.Bold)};
   play.FlatAppearance.BorderSize=0;bottom.Controls.Add(play,1,2);main.Controls.Add(bottom,0,3);
   Controls.Add(main);Controls.Add(header);
   browse.Click+=(s,e)=>{using(var d=new OpenFileDialog{Title="Select Starship Troopers.exe",Filter="Terran Command|Starship Troopers.exe|Executable files|*.exe",CheckFileExists=true}){if(Discovery.Valid(path.Text))d.InitialDirectory=Path.GetDirectoryName(path.Text);if(d.ShowDialog(this)==DialogResult.OK){if(!Discovery.Valid(d.FileName)){MessageBox.Show(this,"Choose Starship Troopers.exe in the game installation (beside GameAssembly.dll).","Invalid game folder");return;}path.Text=d.FileName;Discovery.Save(path.Text);Ready();}}};
   detect.Click+=async(s,e)=>await Detect();play.Click+=async(s,e)=>await Play();
   Shown+=async(s,e)=>await Detect();
   FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};
   Height=Math.Min(Height,Screen.FromControl(this).WorkingArea.Height-40);
  }
  void SetBusy(bool value){busy=value;browse.Enabled=detect.Enabled=play.Enabled=manual.Enabled=skipLauncher.Enabled=!value;}
  void Ready(){using(var p=Discovery.Valid(path.Text)?Discovery.Running(path.Text):null){status.Text=Discovery.Valid(path.Text)?(p==null?"Installation found. Ready to launch.":"Game running. Launch will attach to this session."):"Game not found. Click Browse and select Starship Troopers.exe.";}}
  async Task Detect(){SetBusy(true);status.Text="Checking running game, saved path, Steam libraries, GOG and installed-program records...";try{path.Text=await Task.Run(()=>Discovery.Detect());Ready();}catch(Exception ex){status.Text=ex.Message;}finally{SetBusy(false);}}
  async Task Play(){
   if(!Discovery.Valid(path.Text)){status.Text="Select a valid game executable first.";return;}
   SetBusy(true);string exe=path.Text;
   try{
    Discovery.Save(exe);status.Text="Checking game compatibility...";
    await Task.Run(()=>PatchSession.ValidateFile(Path.Combine(Path.GetDirectoryName(exe),"GameAssembly.dll")));
    using(var running=Discovery.Running(exe)){
     int pid;
     if(running!=null)pid=running.Id;
     else{
      status.Text="Starting Terran Command...";
      using(var started=Process.Start(LaunchOptions.StartInfo(exe,skipLauncher.Checked))){}
      pid=await Task.Run(()=>{for(int i=0;i<1200;i++){using(var p=Discovery.Running(exe)){if(p!=null){try{if(p.MainWindowHandle!=IntPtr.Zero&&p.Modules.Cast<ProcessModule>().Any(m=>m.ModuleName.Equals("GameAssembly.dll",StringComparison.OrdinalIgnoreCase)))return p.Id;}catch{}}}System.Threading.Thread.Sleep(250);}throw new IOException("Game launch timed out. Open the game normally, then click Launch to attach.");});
     }
     status.Text="Applying tactical pause...";
     await Task.Run(()=>Profiles.Start(pid,"tc"));
    }
    busy=false;Close();
   }catch(Exception ex){status.Text="Mod did not start. The game may still be open.";MessageBox.Show(this,ex.Message,"CmdPause could not start",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
   finally{if(!IsDisposed)SetBusy(false);}
  }
 }
}

