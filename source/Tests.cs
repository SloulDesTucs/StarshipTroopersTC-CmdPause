using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
namespace CmdPause {
 public static class Tests {
  static int checks;
  static void Check(bool value,string name){if(!value)throw new Exception("FAILED: "+name);checks++;Console.WriteLine("PASS "+name);}
  static long Target(byte[] code,int displacement,long address){return address+displacement+4+BitConverter.ToInt32(code,displacement);}
  [STAThread] public static int Main(){return Run();}
  public static int Run(){
   string scratch=Path.Combine(Path.GetTempPath(),"CmdPauseTests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(scratch);string old=Profiles.Root;
   try{
    Check(Runtime.Reserved((int)Keys.Space),"Space is reserved");
    Check(!Runtime.Reserved((int)Keys.P)&&!Runtime.Reserved((int)Keys.F11),"Other keys remain native");
    string library=Path.Combine(scratch,"Steam library with spaces");Directory.CreateDirectory(Path.Combine(scratch,"steamapps"));File.WriteAllText(Path.Combine(scratch,"steamapps","libraryfolders.vdf"),"\"libraryfolders\" { \"1\" { \"path\" \""+library.Replace("\\","\\\\")+"\" } }");
    Check(Discovery.SteamLibraries(scratch).Contains(library),"Steam library VDF handles spaces and escaped paths");
    string fake=Path.Combine(scratch,Discovery.Exe);File.WriteAllText(fake,"");Check(!Discovery.Valid(fake),"Executable alone is not a valid installation");
    Profiles.Root=scratch;Check(LaunchOptions.LoadSkip(),"Skip launcher enabled on first run");
    LaunchOptions.SaveSkip(false);Check(!LaunchOptions.LoadSkip(),"Unchecked launcher preference persists");
    LaunchOptions.SaveSkip(true);Check(LaunchOptions.LoadSkip(),"Checked launcher preference persists");
    Check(LaunchOptions.Manuals(fake)==Path.Combine(scratch,"Manuals"),"Manuals follow the selected installation");
    Check(LaunchOptions.StartInfo(fake,true).FileName==fake,"Direct launch chooses game executable");
    File.WriteAllText(Path.Combine(scratch,"Launcher.exe"),"");
    Check(LaunchOptions.StartInfo(fake,false).FileName==Path.Combine(scratch,"Launcher.exe"),"Unchecked option chooses Slitherine launcher");
    File.WriteAllText(Path.Combine(scratch,"Launcher.exe.config"),"<configuration><appSettings><add key='Platform' value='Steam'/></appSettings></configuration>");
    Check(LaunchOptions.StartInfo(fake,true).EnvironmentVariables["SteamAppId"]=="1202130","Direct Steam launch supplies application context");
    string binary=Path.Combine(scratch,"GameAssembly.dll");File.WriteAllText(binary,"unsupported");bool rejected=false;try{PatchSession.ValidateFile(binary);}catch(InvalidOperationException){rejected=true;}Check(rejected,"Unknown game build refused before patching");
    Check(PatchSession.PatchRva+7+BitConverter.ToInt32(PatchSession.Replacement,3)==0x1A156E0,"Patch call reaches NormalState.Start");
    Check(PatchSession.PatchRva+12+BitConverter.ToInt32(PatchSession.Replacement,8)==0x1A16192,"Patch jump reaches original epilogue");
    Check(PatchSession.Patches.Length==5&&PatchSession.Patches.All(x=>x.Original.Length==x.Replacement.Length),"All five patch regions preserve instruction footprint");
    Check(PatchSession.Patches.Skip(1).Take(2).All(x=>x.Original[0]==0xe8&&x.Rva+5+BitConverter.ToInt32(x.Original,1)==0x1A0FAE0),"Mouse fixes target only the gesture pause-query calls");
    Check(PatchSession.Patches.Skip(3).All(x=>x.Original[0]==0xe8&&x.Rva+5+BitConverter.ToInt32(x.Original,1)==0x1EDDA20&&x.Replacement.All(b=>b==0x90)),"Audio fixes bypass only pause/resume music-state calls");
    foreach(long module in new long[]{0x170000000L,0x7ff900000000L}){
     long address=module+0x10000000;byte[] code=PatchSession.BuildPreviewCode(address,module);
     Check(Target(code,2,address)+1==address+4096&&Target(code,144,address)+1==address+4096,"Both preview gates use the separate writable flag page");
     Check(Target(code,9,address)==address+48&&Target(code,57,address)==module+0x1850514,"Unpaused preview gate returns to the native visibility check");
     Check(Target(code,138,address)==module+0x18502D0&&Target(code,162,address)==module+0x1850DB5&&Target(code,170,address)==module+0x1850DB5,"Queue initialization preserves the null exit and native loop entry");
     Check(Target(code,262,address)==address+287&&Target(code,283,address)==module+0x1850DE4&&Target(code,293,address)==module+0x18519F1&&Target(code,298,address)==module+0x1850DCA,"Active preview bypasses indexing; queued orders retain bounds checking");
    }
    Check(PatchSession.PreviewSites[1]+PatchSession.PreviewOriginal[1].Length==0x1850DB5,"Preview hook leaves the native loop backedge intact");
    Console.WriteLine("ALL "+checks+" CHECKS PASSED");return 0;
   }catch(Exception ex){Console.WriteLine(ex);return 1;}
   finally{Profiles.Root=old;/* Test fixtures remain in their uniquely named temp directory. */}
  }
 }
}
