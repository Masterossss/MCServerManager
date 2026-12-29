using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Management;
using System.Net.Sockets;
using System.Net;
using System.Web.Script.Serialization;
using System.Text;
using System.Text.RegularExpressions;

static class Host {
 public static string Root=AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
 public static string RunnerPath=System.Reflection.Assembly.GetExecutingAssembly().Location;
 public static string Dir=>Path.Combine(Root,"server");
 public static string Log=>Current.Log;
 public static Instance Current=Instances.Cobblemon;
 public static string Ip(){return Instances.ReadProperty(Current.Properties,"server-ip","");}
 public static string[] Names(){
  string path=Path.Combine(Current.Dir,"whitelist.json");
  return File.Exists(path)?Instances.Json().Deserialize<Dictionary<string,string>[]>(File.ReadAllText(path)).Select(x=>x["name"]).ToArray():new string[0];
 }
 public static Process Find(){
  using(var q=new ManagementObjectSearcher("SELECT ProcessId, ParentProcessId,CommandLine FROM Win32_Process WHERE Name='java.exe' AND CommandLine LIKE '%@launch.args%'"))
   using(var list=q.Get()) foreach(ManagementObject row in list)try{
    int id=Convert.ToInt32(row["ProcessId"]),parent=Convert.ToInt32(row["ParentProcessId"]);
    using(var pp=new ManagementObject("Win32_Process.Handle='"+parent+"'")){
     string cmd=Convert.ToString(pp["CommandLine"]);
     if(cmd.IndexOf("\""+Root+"\\Launch.ps1\"",StringComparison.OrdinalIgnoreCase)<0 || !string.Equals((string)pp["Name"],"powershell.exe",StringComparison.OrdinalIgnoreCase))continue;
    }
    var p=Process.GetProcessById(id);
    if(p.SessionId==Process.GetCurrentProcess().SessionId && p.ProcessName=="java" && !p.HasExited)return p;
   }catch(ArgumentException){}catch(ManagementException){}
  return null;
 }
 public class Player{public string name{get;set;}}
 public class Players{public int online{get;set;} public int max{get;set;} public Player[] sample{get;set;}}
 public class Reply{public Players players{get;set;}}
 static int ReadVar(Stream s){int n=0;for(int i=0;i<5;i++){int x=s.ReadByte();if(x<0)throw new EndOfStreamException();n|=(x&127)<<(7*i);if(x<128)return n;}throw new IOException();}
 public static Players Ping(string ip){
  IPAddress address=IPAddress.Parse(ip);
  if(!NetworkLocal(address)) throw new IOException();
  using(var tcp=new TcpClient()){
   tcp.ReceiveTimeout=1600;tcp.SendTimeout=1500;
   var ar=tcp.BeginConnect(address,25565,null,null);
   using(var wait=ar.AsyncWaitHandle)if(!wait.WaitOne(1200))throw new TimeoutException();
   tcp.EndConnect(ar);
   using(var s=tcp.GetStream()){
    var b=new byte[]{(byte)(ip.Length+7),0,255,5,(byte)ip.Length}.Concat(Encoding.ASCII.GetBytes(ip)).Concat(new byte[]{99,221,1,1,0}).ToArray();
    s.Write(b,0,b.Length);ReadVar(s);if(ReadVar(s)!=0)throw new IOException();int len=ReadVar(s);if(len<2||len>1048576)throw new IOException();
    b=new byte[len];int n=0;while(n<len){int r=s.Read(b,n,len-n);if(r<=0)throw new IOException();n+=r;}
    return new JavaScriptSerializer().Deserialize<Reply>(Encoding.UTF8.GetString(b)).players;
   }
  }
 }
 static bool NetworkLocal(IPAddress ip){return System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Any(dev=>dev.OperationalStatus==System.Net.NetworkInformation.OperationalStatus.Up&&dev.GetIPProperties().UnicastAddresses.Any(a=>a.Address.Equals(ip)));}
 [DllImport("kernel32.dll")]static extern bool AttachConsole(uint id);
 [DllImport("kernel32.dll")]static extern bool FreeConsole();
 [DllImport("kernel32.dll")]static extern uint GetConsoleProcessList([Out] uint[] ids,uint count);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern IntPtr CreateFile(string filename,uint access,int share,IntPtr security,int creation,int flags,IntPtr template);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr h);
 [DllImport("kernel32.dll")]static extern bool SetConsoleCtrlHandler(IntPtr handler,bool ignore);
 [DllImport("user32.dll")]static extern uint MapVirtualKey(uint k,uint type);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern short VkKeyScanW(char ch);
 [StructLayout(LayoutKind.Explicit,Size=20)]struct Key{
  [FieldOffset(0)]public ushort Kind;
  [FieldOffset(4)]public int Down;
  [FieldOffset(8)]public ushort Repeat;
  [FieldOffset(10)]public ushort Code;
  [FieldOffset(12)]public ushort Scan;
  [FieldOffset(14)]public ushort Glyph;
 }
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool WriteConsoleInputW(IntPtr input,Key[] keys,int n,out int written);
 public static void Send(Process target,string text){
  if(target==null||target.HasExited||text.Length==0||text.Length>500||text.Any(char.IsControl))throw new Exception("没有可用的服务器，或指令含有换行。");
  if(!AttachConsole((uint)target.Id)) throw new Exception("无法连接开服窗口，请在原窗口输入指令。");
  try{
   SetConsoleCtrlHandler(IntPtr.Zero,true);
   var ids=new uint[32];uint len=GetConsoleProcessList(ids,32);
   if(len>32||!ids.Contains((uint)target.Id)||target.HasExited)throw new Exception("服务端已退出。");
   IntPtr file=CreateFile("CONIN$",0xc0000000,3,IntPtr.Zero,3,0,IntPtr.Zero);
   if(file==new IntPtr(-1))throw new Exception("无法访问开服控制台。");
   try{
    var keys=new List<Key>();
    foreach(char ch in text+"\r"){
     short key=VkKeyScanW(ch);ushort code=key<0?(ushort)0xE7:(ushort)(key&255);
     var k=new Key{Kind=1,Down=1,Repeat=1,Code=code,Scan=(ushort)MapVirtualKey(code,0),Glyph=ch};
     keys.Add(k);k.Down=0;keys.Add(k);
    }
    int written;
    if(target.HasExited||!WriteConsoleInputW(file,keys.ToArray(),keys.Count,out written)||written!=keys.Count)throw new Exception("发送失败，请确认服务器仍在运行。");
   }finally{CloseHandle(file);}
  }finally{FreeConsole();}
 }
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct Startup{
  public int cb;public string reserved,desktop,title;public int x,y,w,h,xcount,ycount,fill,flags;public short show,cb2;public IntPtr r2,input,output,error;
 }
 [StructLayout(LayoutKind.Sequential)]struct ProcInfo{public IntPtr process,thread;public int pid,tid;}
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool CreateProcess(string name,StringBuilder cmd,IntPtr p,IntPtr t,bool inherit,uint flags,IntPtr env,string cwd,ref Startup startup,out ProcInfo pi);
 public static Process Start(Instance instance,bool wifi){
  bool original=instance.BuiltIn;
  string exe=original?Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"):
   RunnerPath;
  string mode=wifi?"WiFi":"Radmin";
  string arguments=original?"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "+Instances.Quote(Path.Combine(Root,"Launch.ps1"))+" -Panel -Mode "+mode:
   "--run-instance "+instance.Id+" "+mode+" "+Instances.Quote(Root);
  var args=new StringBuilder(Instances.Quote(exe)+" "+arguments);
  Startup st=new Startup{cb=Marshal.SizeOf(typeof(Startup)),flags=1,show=0};ProcInfo pi;
  if(!CreateProcess(exe,args,IntPtr.Zero,IntPtr.Zero,false,16,IntPtr.Zero,Root,ref st,out pi))throw new System.ComponentModel.Win32Exception();
  try{var child=Process.GetProcessById(pi.pid);var handle=child.Handle;return child;}finally{CloseHandle(pi.process);CloseHandle(pi.thread);}
 }
}

