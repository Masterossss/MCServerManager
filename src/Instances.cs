using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

public class Instance {
 public string Id { get; set; }
 public string Name { get; set; }
 public string Version { get; set; }
 public string Loader { get; set; }
 public string Java { get; set; }
 public string Entry { get; set; }
 public string OriginalLevel { get; set; }
 public int Memory { get; set; }
 public bool BuiltIn => Id == "cobblemon";
 public string Dir => BuiltIn ? Path.Combine(Host.Root,"server") : Path.Combine(Instances.Library,Id);
 public string Properties => Path.Combine(Dir,"server.properties");
 public string Summary => Version + "  ·  " + Loader;
 public string Level => Instances.ReadProperty(Properties,"level-name","world").Replace('\\','/');
 public string StartupLog => Path.Combine(Dir,"panel-startup.log");
 public string Log {
  get {
   string modern=Path.Combine(Dir,"logs","latest.log");
   string legacy=Path.Combine(Dir,"server.log");
   return File.Exists(modern)?modern:File.Exists(legacy)?legacy:StartupLog;
  }
 }
}

public class World {
 public string Path { get; set; }
 public string Name { get; set; }
 public string Version { get; set; }
 public string Label {
  get {
   var copy=Regex.Match(Path??"",@"^worlds/world-([a-f0-9]{8})[a-f0-9]{24}(?:-(.*))?$");
   string tag=copy.Success?"副本 "+copy.Groups[1].Value:Path=="world"?"原世界":Path;
   string title=copy.Success&&copy.Groups[2].Success?copy.Groups[2].Value:Name;
   return tag+"  ·  "+title+(string.IsNullOrEmpty(Version)?"":"  ·  "+Version);
  }
 }
}

static class Instances {
 public static readonly Instance Cobblemon = new Instance { Id="cobblemon",Name="宝可梦冒险",Version="1.21.1",Loader="Fabric 0.19.1",Entry="launch.args",Memory=8 };
 public static string Library => Path.Combine(Host.Root,"instances");
 public static string Lease => Path.Combine(Host.Root,"active-instance.txt");
 public static JavaScriptSerializer Json()=>new JavaScriptSerializer {MaxJsonLength=16*1024*1024};
 public static bool ValidId(string value)=>value!=null && Regex.IsMatch(value,@"^[0-9a-f]{32}$");
 public static List<Instance> All() {
  var list=new List<Instance>{Cobblemon};
  if(!Directory.Exists(Library))return list;
  foreach(string dir in Directory.GetDirectories(Library)){
   string id=Path.GetFileName(dir);
   if(ValidId(id))list.Add(Get(id));
  }
  return list.OrderBy(i=>!i.BuiltIn).ThenBy(i=>i.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
 }
 public static Instance Get(string id) {
  if(id=="cobblemon")return Cobblemon;
  if(!ValidId(id))throw new IOException("实例编号无效。");
  var i=Json().Deserialize<Instance>(File.ReadAllText(Inside(Library,id+"/instance.json")));
  if(i==null||i.Id!=id)throw new IOException("实例配置与目录不匹配。");
  return i;
 }
 public static string Inside(string root,string relative) {
  if(string.IsNullOrWhiteSpace(relative)||Path.IsPathRooted(relative)||relative.Contains(":"))
   throw new IOException("文件路径无效。");
  var parts=relative.Replace('\\','/').Split('/');
  if(parts.Any(p=>p==""||p=="."||p==".."||p.EndsWith(".")||p.EndsWith(" ")||
   p.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
   Regex.IsMatch(p,@"^(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³])(\.|$)",RegexOptions.IgnoreCase)))
   throw new IOException("无法导入路径 "+relative);
  string result=Path.GetFullPath(Path.Combine(root,relative));
  if(!result.StartsWith(Path.GetFullPath(root).TrimEnd('\\','/')+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
   throw new IOException("文件路径超出实例目录。");
  return result;
 }
 public static string ReadProperty(string file,string key,string fallback) {
  if(!File.Exists(file))return fallback;
  string result=fallback;
  string[] lines;
  try{lines=File.ReadAllLines(file,new UTF8Encoding(false,true));}
  catch(DecoderFallbackException){lines=File.ReadAllLines(file,Encoding.GetEncoding(28591));}
  foreach(string line in lines){
   var match=Regex.Match(line,@"^\s*"+Regex.Escape(key)+@"(?:\s*[:=]\s*|\s+)(.*)$");
   if(match.Success)result=Regex.Replace(match.Groups[1].Value.Trim(),@"\\(u[0-9a-fA-F]{4}|[\\ :=#!])",
    m=>m.Groups[1].Value.Length==5?((char)Convert.ToInt32(m.Groups[1].Value.Substring(1),16)).ToString():m.Groups[1].Value);
  }
  return result;
 }
 public static void WriteProperties(string file,Dictionary<string,string> updates) {
  var encoding=Encoding.GetEncoding(28591);
  var lines=File.Exists(file)?File.ReadAllLines(file,encoding).ToList():new List<string>();
  foreach(var kv in updates){
   var regex=new Regex(@"^\s*"+Regex.Escape(kv.Key)+@"(?:\s*[:=]|\s|$)");
   lines.RemoveAll(l=>regex.IsMatch(l));
   string escaped=Regex.Replace(kv.Value,@"[\\]|[^\x20-\x7e]",m=>m.Value=="\\"?"\\\\":"\\u"+((int)m.Value[0]).ToString("X4"));
   lines.Add(kv.Key+"="+escaped);
  }
  Atomic(file,string.Join(Environment.NewLine,lines)+Environment.NewLine,encoding);
 }
 public static void Atomic(string path,string value,Encoding encoding=null) {
  string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  File.WriteAllText(temp,value,encoding??new UTF8Encoding(false));
  try{
   if(File.Exists(path))File.Replace(temp,path,null);
   else File.Move(temp,path);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 public static FileStream Lock() {
  try{return File.Open(Path.Combine(Host.Root,"running.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
  catch(IOException){throw new IOException("另一个实例正在启动、运行或停服，请等它退出。");}
 }
 public static bool PortInUse()=>IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(x=>x.Port==25565);
 public static bool SlotAvailable(){
  try{using(Lock())return !PortInUse();}
  catch(IOException){return false;}
 }
 public static string Address(bool wifi) {
  string name=wifi?"WLAN":"Radmin VPN";
  var dev=NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(x=>x.Name==name&&x.OperationalStatus==OperationalStatus.Up);
  if(dev==null)throw new IOException("找不到已连接的 "+name+" 网卡。");
  var addresses=dev.GetIPProperties().UnicastAddresses.Select(a=>a.Address.ToString()).Where(a=>wifi?
   Regex.IsMatch(a,@"^(10\.|192\.168\.|172\.(1[6-9]|2[0-9]|3[01])\.)"):a.StartsWith("26.")).ToArray();
  if(addresses.Length!=1)throw new IOException("无法确定 "+name+" 的局域网 IPv4 地址。");
  return addresses[0];
 }
 public static Process Find(out Instance instance) {
  instance=Cobblemon;
  try{
   if(File.Exists(Lease)){
    var s=File.ReadAllLines(Lease);
    var p=Process.GetProcessById(int.Parse(s[1]));
    if(!p.HasExited&&p.StartTime.ToUniversalTime().Ticks==long.Parse(s[2])){
     instance=Get(s[0]);
     return p;
    }
    p.Dispose();
   }
  }catch(ArgumentException){}catch(InvalidOperationException){}catch(IOException){}catch(FormatException){}catch(IndexOutOfRangeException){}catch(OverflowException){}
  return Host.Find();
 }
 public static int Run(string id,bool wifi) {
  Instance i=Get(id);
  try{
   using(Lock()){
    if(PortInUse())throw new IOException("25565 正在使用，请先结束其他服务器。");
    string ip=Address(wifi);
    ValidateStart(i);
    if(ReadProperty(Path.Combine(i.Dir,"eula.txt"),"eula","false")!="true")
     throw new IOException("请先在实例管理中确认 Minecraft EULA。");
    WriteProperties(i.Properties,new Dictionary<string,string>{{"server-ip",ip},{"server-port","25565"},{"enable-rcon","false"}});
    string args=Arguments(i);
    using(var log=new StreamWriter(i.StartupLog,false,new UTF8Encoding(false))){
     log.AutoFlush=true;
     object sync=new object();
     var start=new ProcessStartInfo(i.Java,args){WorkingDirectory=i.Dir,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true};
     start.StandardOutputEncoding=start.StandardErrorEncoding=new UTF8Encoding(false);
     using(var java=new Process{StartInfo=start}){
      java.OutputDataReceived+=(s,e)=>{if(e.Data!=null)lock(sync)log.WriteLine(e.Data);};
      java.ErrorDataReceived+=(s,e)=>{if(e.Data!=null)lock(sync)log.WriteLine(e.Data);};
      java.Start();
      try{
       java.BeginOutputReadLine();
       java.BeginErrorReadLine();
       Atomic(Lease,string.Join("\n",id,java.Id.ToString(),java.StartTime.ToUniversalTime().Ticks.ToString()));
      }finally{
       // 保留锁直到 Java 完成保存，避免第二个实例在退服时启动。
       java.WaitForExit();
      }
      if(File.Exists(Lease))File.Delete(Lease);
      return java.ExitCode;
     }
    }
   }
  }catch(Exception e){
   Atomic(Path.Combine(i.Dir,"panel-error.txt"),e.Message);
   return 1;
  }
 }
 public static string Arguments(Instance i) {
  string heap="-Dfile.encoding=UTF-8 -Xms1G -Xmx"+i.Memory+"G";
  string entry=i.Entry.Replace('\\','/');
  if(entry.EndsWith(".jar",StringComparison.OrdinalIgnoreCase))return heap+" -jar "+Quote(entry)+" nogui";
  if(Path.GetFileName(entry).Equals("win_args.txt",StringComparison.OrdinalIgnoreCase)){
   string userArgs=Path.Combine(i.Dir,"user_jvm_args.txt");
   string packFlags=File.Exists(userArgs)?Quote("@user_jvm_args.txt")+" ":"";
   return packFlags+heap+" "+Quote("@"+entry)+" nogui";
  }
  bool hasNoGui=File.ReadLines(Inside(i.Dir,entry)).Any(line=>Regex.IsMatch(line,@"(^|\s)--?nogui(\s|$)|(^|\s)nogui(\s|$)",RegexOptions.IgnoreCase));
  return heap+" "+Quote("@"+entry)+(hasNoGui?"":" nogui");
 }
 public static string Quote(string s)=>"\""+s+"\"";
 public static string JavaFor(string mc,int? preferred=null) {
  var nums=VersionParts(mc);
  int major=preferred??(nums==null?21:nums[0]>1?25:nums[1]>20||(nums[1]==20&&nums[2]>=5)?21:nums[1]>=18?17:nums[1]==17?16:8);
  var known=new List<string>();
  var runtime=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),".minecraft","runtime");
  if(Directory.Exists(runtime))known.AddRange(Directory.GetFiles(runtime,"release",SearchOption.AllDirectories));
  string installed=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Eclipse Adoptium");
  if(Directory.Exists(installed))known.AddRange(Directory.GetDirectories(installed).Select(x=>Path.Combine(x,"release")).Where(File.Exists));
  string javaHome=Environment.GetEnvironmentVariable("JAVA_HOME");
  if(!string.IsNullOrEmpty(javaHome)&&File.Exists(Path.Combine(javaHome,"release")))known.Add(Path.Combine(javaHome,"release"));
  foreach(string r in known){
   string version=ReadProperty(r,"JAVA_VERSION","").Trim('"');
   if(version.StartsWith("1."))version=version.Substring(2);
   if(!Regex.IsMatch(version,@"^"+major+@"(\D|$)"))continue;
   string java=Path.Combine(Path.GetDirectoryName(r),"bin","java.exe");
   if(File.Exists(java))return java;
  }
  return "";
 }
 public static int[] VersionParts(string value) {
  var m=Regex.Match(value??"",@"^(\d+)\.(\d+)(?:\.(\d+))?$");
  if(!m.Success)return null;
  try{return Enumerable.Range(1,3).Select(i=>m.Groups[i].Success?int.Parse(m.Groups[i].Value):0).ToArray();}
  catch(OverflowException){return null;}
 }
 public static int CompareVersions(string a,string b) {
  var left=VersionParts(a);var right=VersionParts(b);
  if(left==null||right==null)return 0;
  for(int j=0;j<left.Length;j++)if(left[j]!=right[j])return left[j].CompareTo(right[j]);
  return 0;
 }
 public static List<World> Worlds(Instance i) {
  var list=new List<World>();
  string active=i.Level;
  string current=Inside(i.Dir,active);
  if(File.Exists(Path.Combine(current,"level.dat")))list.Add(InspectWorld(current,active));
  else list.Add(new World{Path=active,Name="新世界（开服时生成）"});
  var other=Directory.GetDirectories(i.Dir).Concat(
   string.IsNullOrEmpty(i.OriginalLevel)?new string[0]:new[]{Inside(i.Dir,i.OriginalLevel)}).Concat(
   Directory.Exists(Path.Combine(i.Dir,"worlds"))?Directory.GetDirectories(Path.Combine(i.Dir,"worlds")):new string[0]);
  foreach(string dir in other.Distinct(StringComparer.OrdinalIgnoreCase)){
   string relative=dir.Substring(i.Dir.Length+1).Replace('\\','/');
   if(!string.Equals(relative,active,StringComparison.OrdinalIgnoreCase)&&File.Exists(Path.Combine(dir,"level.dat")))
    list.Add(InspectWorld(dir,relative));
  }
  return list;
 }
 public static World InspectWorld(string path,string relative) {
  World w=new World{Path=relative,Name=Path.GetFileName(path)};
  try{
   var nbt=WorldNbt.Read(Path.Combine(path,"level.dat"));
   if(!string.IsNullOrWhiteSpace(nbt.Name))w.Name=nbt.Name;
   w.Version=nbt.Version;
  }catch(IOException){}catch(InvalidDataException){}catch(ArgumentException){}
  return w;
 }
 public static bool IsWorld(string dir){
  string path=Path.Combine(dir,"level.dat");
  if(!File.Exists(path))return false;
  try{WorldNbt.Read(path);return true;}
  catch(InvalidDataException){return false;}
  catch(EndOfStreamException){return false;}
 }
 static void CheckWorld(Instance i,string relative,bool allowNew){
  string dir=Inside(i.Dir,relative);
  string path=Path.Combine(dir,"level.dat");
  if(!File.Exists(path)){
   if(allowNew&&!File.Exists(Path.Combine(dir,"level.dat_old"))&&!Directory.Exists(Path.Combine(dir,"region"))
      &&!relative.StartsWith("worlds/world-",StringComparison.OrdinalIgnoreCase)&&(!i.BuiltIn||relative!="world"))return;
   throw new IOException("找不到 "+relative+" 的 level.dat。请确认存档完整，或重新选择世界。");
  }
  var data=WorldNbt.Read(path);
  if(CompareVersions(data.Version,i.Version)>0)
   throw new IOException("存档来自 Minecraft "+data.Version+"，不能用 "+i.Version+" 降级打开。");
 }
 public static void ValidateStart(Instance i){
  if(!File.Exists(Inside(i.Dir,i.Entry))||(!i.BuiltIn&&!File.Exists(i.Java)))
   throw new IOException("找不到所选 Java 或服务端启动文件。");
  CheckWorld(i,i.Level,true);
 }
 public static void SetLevel(Instance i,World world) {
  using(Lock()){
   if(PortInUse())throw new IOException("请先停服，再更换世界。");
   CheckWorld(i,world.Path,false);
   WriteProperties(i.Properties,new Dictionary<string,string>{{"level-name",world.Path}});
  }
 }
}
