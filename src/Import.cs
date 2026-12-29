using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

class PackImport : IDisposable {
 public class ModFile{
  public string path {get;set;}
  public Dictionary<string,string> hashes {get;set;}
  public Dictionary<string,string> env {get;set;}
  public string[] downloads {get;set;}
  public long fileSize {get;set;}
 }
 public class ModIndex{
  public string name {get;set;}
  public string game {get;set;}
  public int formatVersion {get;set;}
  public Dictionary<string,string> dependencies {get;set;}
  public ModFile[] files {get;set;}
 }
 public string Stage {get;}
 public string Dir {get;private set;}
 public ModIndex Index {get;private set;}
 public string Loader, Version, Name;
 public bool ReuseLanPlayers {get;set;}
 string installer;
 public string[] Entries {get;private set;}
 bool committed;
 public PackImport() {
  Directory.CreateDirectory(Instances.Library);
  Stage=Path.Combine(Instances.Library,".import-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(Stage);
  Dir=Stage;
 }
 public void Dispose(){
  if(!committed&&Directory.Exists(Stage))Directory.Delete(Stage,true);
 }
 public void Load(string source,Action<string> progress) {
  Name=Path.GetFileNameWithoutExtension(source.TrimEnd('\\'));
  progress("正在复制或解压服务端包…");
  Extract(source,Stage);
  Dir=Unwrap(Stage);
  var manifestPath=Path.Combine(Dir,"modrinth.index.json");
  if(File.Exists(manifestPath)){
   Index=Instances.Json().Deserialize<ModIndex>(File.ReadAllText(manifestPath));
   if(Index==null||Index.game!="minecraft"||Index.formatVersion!=1||Index.dependencies==null||Index.files==null)
    throw new IOException("无法识别这个 Modrinth 整合包。");
   if(!Index.dependencies.TryGetValue("minecraft",out Version))throw new IOException("整合包清单缺少 Minecraft 版本。");
   Name=string.IsNullOrWhiteSpace(Index.name)?Name:Index.name;
   Loader=LoaderLabel(Index);
   Entries=new string[0];
   return;
  }
  installer=Directory.GetFiles(Dir,"*-installer.jar").FirstOrDefault(
   p=>Regex.IsMatch(Path.GetFileName(p),@"^(forge|neoforge)-",RegexOptions.IgnoreCase));
  if(File.Exists(Path.Combine(Dir,"manifest.json"))&&FindEntries(Dir).Length==0&&installer==null)
   throw new IOException("这是客户端清单包。请使用整合包发布页的 Server Pack，或导入已经安装完毕的服务端目录。");
  Entries=FindEntries(Dir);
  if(installer!=null&&!Entries.Any(e=>e.EndsWith("win_args.txt",StringComparison.OrdinalIgnoreCase)))
   Entries=new[]{Path.GetFileName(installer)}.Concat(Entries).ToArray();
  if(Entries.Length==0)throw new IOException("找不到服务端启动文件。请提供包含可运行 JAR、launch.args 或 Forge / NeoForge win_args.txt 的服务端包。");
  string entry=Entries[0];
  if(entry.IndexOf("neoforge",StringComparison.OrdinalIgnoreCase)>=0)Loader="NeoForge";
  else if(entry.IndexOf("forge",StringComparison.OrdinalIgnoreCase)>=0)Loader="Forge";
  else if(entry.IndexOf("fabric",StringComparison.OrdinalIgnoreCase)>=0)Loader="Fabric";
  var match=Regex.Match(entry,@"(?<v>1\.\d+(?:\.\d+)?)(?=[^0-9.]|\.jar$|$)");
  if(match.Success)Version=match.Groups["v"].Value;
  if(Version==null&&entry.EndsWith(".jar",StringComparison.OrdinalIgnoreCase)){
   using(var jar=ZipFile.OpenRead(Instances.Inside(Dir,entry))){
    var versionEntry=jar.GetEntry("version.json");
    if(versionEntry!=null)using(var reader=new StreamReader(versionEntry.Open())){
     var data=Instances.Json().Deserialize<VersionDetails>(reader.ReadToEnd());
     Version=data.id;
    }
   }
  }
 }
 public static string Unwrap(string root) {
  for(int depth=0;depth<8;depth++){
   var folders=Directory.GetDirectories(root).Where(s=>Path.GetFileName(s)!="__MACOSX").ToArray();
   var files=Directory.GetFiles(root).Where(s=>!Path.GetFileName(s).Equals(".DS_Store",StringComparison.OrdinalIgnoreCase)).ToArray();
   if(folders.Length!=1||files.Any(f=>!Regex.IsMatch(Path.GetFileName(f),@"^(readme|license|licence|changelog)(\.|$)",RegexOptions.IgnoreCase)))return root;
   root=folders[0];
  }
  return root;
 }
 static void Extract(string source,string target) {
  if(Directory.Exists(source)){CopyTree(source,target);return;}
  using(var zip=ZipFile.OpenRead(source)){
   var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(var e in zip.Entries){
    string name=e.FullName.Replace('\\','/').TrimEnd('/');
    if(name==""||name.StartsWith("__MACOSX/"))continue;
    string to=Instances.Inside(target,name);
    if(e.Name.Length==0||e.FullName.EndsWith("\\")||e.FullName.EndsWith("/")){Directory.CreateDirectory(to);continue;}
    if(!paths.Add(to))throw new IOException("压缩包包含重复路径 "+name);
    if((e.ExternalAttributes>>16&0xf000)==0xa000)throw new IOException("压缩包包含符号链接 "+name);
    Directory.CreateDirectory(Path.GetDirectoryName(to));
    using(var input=e.Open())
    using(var output=File.Open(to,FileMode.CreateNew,FileAccess.Write))input.CopyTo(output);
   }
  }
 }
 static void CopyTree(string source,string target,bool overwrite=false,bool world=false) {
  source=Path.GetFullPath(source).TrimEnd('\\','/');
  target=Path.GetFullPath(target);
  if(target.StartsWith(source+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
   throw new IOException("请选具体服务端或存档目录。目标位于所选文件夹内。");
  if(File.GetAttributes(source).HasFlag(FileAttributes.ReparsePoint))throw new IOException("请选择实际文件夹，链接目录无法导入。");
  Directory.CreateDirectory(target);
  foreach(string f in Directory.GetFiles(source)){
   if(File.GetAttributes(f).HasFlag(FileAttributes.ReparsePoint))throw new IOException("无法复制链接文件 "+Path.GetFileName(f));
   if(world&&Path.GetFileName(f).Equals("session.lock",StringComparison.OrdinalIgnoreCase))continue;
   File.Copy(f,Path.Combine(target,Path.GetFileName(f)),overwrite);
  }
  foreach(string folder in Directory.GetDirectories(source))CopyTree(folder,Path.Combine(target,Path.GetFileName(folder)),overwrite,world);
 }
 public static string[] FindEntries(string dir){
  var entries=new List<string>();
  if(File.Exists(Path.Combine(dir,"launch.args")))entries.Add("launch.args");
  string npm=Path.Combine(dir,"libraries","net");
  foreach(var family in new[]{@"minecraftforge\forge",@"neoforged\neoforge",@"neoforged\forge"}){
   string folder=Path.Combine(npm,family);
   if(Directory.Exists(folder))entries.AddRange(Directory.GetFiles(folder,"win_args.txt",SearchOption.AllDirectories)
    .Select(p=>p.Substring(dir.Length+1).Replace('\\','/')));
  }
  var jars=Directory.GetFiles(dir,"*.jar").Where(s=>!Regex.IsMatch(Path.GetFileName(s),@"(installer|sources|client)",RegexOptions.IgnoreCase))
   .Where(HasMain).Select(Path.GetFileName).OrderByDescending(s=>Regex.IsMatch(s,@"^(fabric-server|neoforge-|forge-)",RegexOptions.IgnoreCase));
  entries.AddRange(jars);
  return entries.ToArray();
 }
 static bool HasMain(string jar){
  try{
   using(var z=ZipFile.OpenRead(jar)){
    var e=z.GetEntry("META-INF/MANIFEST.MF");
    if(e==null)return false;
    using(var r=new StreamReader(e.Open()))return r.ReadToEnd().IndexOf("Main-Class:",StringComparison.OrdinalIgnoreCase)>=0;
   }
  }catch(InvalidDataException){return false;}
 }
 static string LoaderLabel(ModIndex index) {
  var loaders=index.dependencies.Where(k=>k.Key!="minecraft").ToArray();
  if(loaders.Length==0)return "原版";
  if(loaders.Length!=1)throw new IOException("整合包要求的加载器不明确，请导入发布者提供的服务端包。");
  var kv=loaders[0];
  switch(kv.Key){
   case "fabric-loader": return "Fabric "+kv.Value;
   case "forge": return "Forge "+kv.Value;
   case "neoforge": return "NeoForge "+kv.Value;
   default: throw new IOException("清单中的 "+kv.Key+" 需使用已安装的服务端目录导入。");
  }
 }
 class Manifest {public VersionDetails[] versions{get;set;}}
 class Artifact {public string sha1{get;set;}public string url{get;set;}public long size{get;set;}}
 class VersionDetails {
  public string id{get;set;}
  public string url{get;set;}
  public string sha1{get;set;}
  public Dictionary<string,Artifact> downloads{get;set;}
  public JavaVersion javaVersion{get;set;}
 }
 class JavaVersion {public int majorVersion{get;set;}}
 class FabricInstaller {public string version{get;set;} public bool stable{get;set;}}
 class FabricProfile {public string mainClass{get;set;}public MavenLibrary[] libraries{get;set;}}
 class MavenLibrary {public string name{get;set;}public string url{get;set;}public string sha1{get;set;}}
 static async Task<VersionDetails> Mojang(string version){
  const string url="https://piston-meta.mojang.com/mc/game/version_manifest_v2.json";
  var m=Instances.Json().Deserialize<Manifest>(await FetchText(url).ConfigureAwait(false));
  var found=m.versions.FirstOrDefault(x=>x.id==version);
  if(found==null)throw new IOException("找不到 Minecraft "+version+" 的官方版本。");
  byte[] data=await Fetch(found.url).ConfigureAwait(false);
  if(Hash(data,"sha1")!=found.sha1)throw new IOException("Minecraft 版本清单校验失败。");
  return Instances.Json().Deserialize<VersionDetails>(System.Text.Encoding.UTF8.GetString(data));
 }
 static string Hash(byte[] input,string algo){
  using(var h=HashAlgorithm.Create(algo))return Hex(h.ComputeHash(input));
 }
 static string Hex(byte[] hash)=>BitConverter.ToString(hash).Replace("-","").ToLowerInvariant();
 static async Task<byte[]> Fetch(string url){
  string name=Path.GetTempFileName();
  try{
   await Download(url,name,null).ConfigureAwait(false);
   return File.ReadAllBytes(name);
  }finally{if(File.Exists(name))File.Delete(name);}
 }
 static async Task<string> FetchText(string url)=>System.Text.Encoding.UTF8.GetString(await Fetch(url).ConfigureAwait(false));
 static void FetchTo(Uri uri,string file,string bytes=null){
  string curl=Path.Combine(Environment.SystemDirectory,"curl.exe");
  var cfg=new ProcessStartInfo(curl,"--fail --silent --show-error --location --proto =https --proto-redir =https "+
   "--connect-timeout 10 --max-time 35 --speed-limit 1024 --speed-time 12 --retry 2 --retry-all-errors --retry-max-time 110 "+
   (bytes==null?"":"--range "+bytes+" ")+ "--output "+
   Instances.Quote(file)+" -- "+Instances.Quote(uri.AbsoluteUri)){
   UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true
  };
  using(var p=Process.Start(cfg)){
   string error=p.StandardError.ReadToEnd();
   p.WaitForExit();
   if(p.ExitCode!=0)throw new IOException("下载失败 "+uri.Host+"："+error.Trim());
  }
 }
 static async Task Download(string url,string dest,string sha,string algo="sha1",long size=0){
  var uri=new Uri(url);
  if(uri.Scheme!="https")throw new IOException("下载地址须使用 HTTPS。");
  Directory.CreateDirectory(Path.GetDirectoryName(dest));
  string file=dest+".download";
  try{
   await Task.Run(()=>FetchFile(uri,file,size)).ConfigureAwait(false);
  }catch{
   if(File.Exists(file))File.Delete(file);
   throw;
  }
  if(!string.IsNullOrWhiteSpace(sha)){
   using(var h=HashAlgorithm.Create(algo))
   using(var f=File.OpenRead(file))
    if(!string.Equals(Hex(h.ComputeHash(f)),sha,StringComparison.OrdinalIgnoreCase))throw new IOException("文件校验失败 "+Path.GetFileName(dest));
  }
  if(File.Exists(dest))File.Replace(file,dest,null);
  else File.Move(file,dest);
 }
 static void FetchFile(Uri uri,string file,long size){
  if(size<16*1024*1024){FetchTo(uri,file);return;}
  try{
   const int partSize=4*1024*1024;
   int count=checked((int)((size+partSize-1)/partSize));
   string[] parts=Enumerable.Range(0,count).Select(n=>file+"."+n).ToArray();
   try{
    Parallel.For(0,count,new ParallelOptions{MaxDegreeOfParallelism=4},part=>{
     long start=(long)part*partSize, end=Math.Min(size,start+partSize)-1;
     FetchTo(uri,parts[part],start+"-"+end);
     if(new FileInfo(parts[part]).Length!=end-start+1)throw new IOException("下载分段长度异常。");
    });
    using(var output=File.Create(file))
     foreach(string piece in parts)using(var part=File.OpenRead(piece))part.CopyTo(output);
   }finally{
    foreach(string part in parts)if(File.Exists(part))File.Delete(part);
   }
  }catch(AggregateException){FetchTo(uri,file);}
 }
 public static bool ServerDownload(ModFile file){
  string declared;
  return file.env==null||!file.env.TryGetValue("server",out declared)||declared!="unsupported";
 }
 async Task DownloadMod(ModFile file,string target){
  string sha;
  if(file.hashes==null||!file.hashes.TryGetValue("sha512",out sha)||!Regex.IsMatch(sha??"",@"^[0-9A-Fa-f]{128}$"))
   throw new IOException("整合包缺少 SHA-512 校验值 "+file.path);
  string destination=Instances.Inside(target,file.path);
  foreach(string u in file.downloads??new string[0]){
   try{await Download(u,destination,sha,"sha512",file.fileSize).ConfigureAwait(false);return;}
   catch(Exception e)when(e is IOException||e is TaskCanceledException||e is TimeoutException){}
  }
  throw new IOException("无法下载或校验 "+file.path+"。请检查网络后重新导入。");
 }
 async Task<string> PrepareIndex(string java,Action<string> progress){
  string build=Path.Combine(Stage,".server");
  Directory.CreateDirectory(build);
  var version=await Mojang(Version).ConfigureAwait(false);
  if(version.javaVersion!=null&&string.IsNullOrWhiteSpace(java))java=Instances.JavaFor(Version,version.javaVersion.majorVersion);
  if(string.IsNullOrWhiteSpace(java)||!File.Exists(java))throw new IOException("找不到这个版本需要的 Java。请手动选择 java.exe。");
  var selected=Index.files.Where(ServerDownload).ToArray();
  var destinations=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var file in selected)
   if(!destinations.Add(Instances.Inside(build,file.path)))throw new IOException("整合包包含重复路径 "+file.path);
  int downloaded=0;
  using(var parallel=new System.Threading.SemaphoreSlim(6)){
   await Task.WhenAll(selected.Select(async file=>{
    await parallel.WaitAsync().ConfigureAwait(false);
    try{await DownloadMod(file,build).ConfigureAwait(false);progress("正在下载整合包文件 "+System.Threading.Interlocked.Increment(ref downloaded)+" / "+selected.Length);}
    finally{parallel.Release();}
   })).ConfigureAwait(false);
  }
  foreach(string layer in new[]{"overrides","server-overrides"}){
   string folder=Path.Combine(Dir,layer);
   if(Directory.Exists(folder))CopyTree(folder,build,true);
  }
  string mods=Path.Combine(build,"mods");
  if(Directory.Exists(mods))foreach(string file in Directory.GetFiles(mods,"*.jar")){
   if(IsClientOnlyFabric(file)){
    string disabled=Path.Combine(Stage,".client-mods");
    Directory.CreateDirectory(disabled);
    File.Move(file,Path.Combine(disabled,Path.GetFileName(file)));
   }
  }
  progress("正在准备 "+Version+" 服务端…");
  string token;
  string game=SafeVersion(Version);
  if(Index.dependencies.TryGetValue("fabric-loader",out token)){
   string loader=SafeVersion(token);
   var server=version.downloads["server"];
   string api="https://meta.fabricmc.net/v2/versions/loader/"+game+"/"+loader;
   if(version.javaVersion!=null && version.javaVersion.majorVersion<9){
    var installers=Instances.Json().Deserialize<FabricInstaller[]>(await FetchText("https://meta.fabricmc.net/v2/versions/installer").ConfigureAwait(false));
    var installer=installers.First(x=>x.stable);
    await Download(api+"/"+SafeVersion(installer.version)+"/server/jar",Path.Combine(build,"fabric-server-launch.jar"),null).ConfigureAwait(false);
    await Download(server.url,Path.Combine(build,game+"-server.jar"),server.sha1,"sha1",server.size).ConfigureAwait(false);
   }else{
    var profile=Instances.Json().Deserialize<FabricProfile>(await FetchText(api+"/server/json").ConfigureAwait(false));
    if(profile.libraries==null||!Regex.IsMatch(profile.mainClass??"",@"^net\.fabricmc\.[A-Za-z0-9.]+$"))
     throw new IOException("Fabric 服务端配置不完整。");
    var maven=profile.libraries.Select(async lib=>{
     var parts=lib.name.Split(':');
     if(parts.Length!=3)throw new IOException("Fabric 依赖名称格式无效。");
     string g=SafeVersion(parts[0]), a=SafeVersion(parts[1]), v=SafeVersion(parts[2]);
     string relative=g.Replace('.','/')+"/"+a+"/"+v+"/"+a+"-"+v+".jar";
     string url=lib.url.TrimEnd('/')+"/"+relative;
     string sha=lib.sha1;
     if(string.IsNullOrEmpty(sha))sha=(await FetchText(url+".sha1").ConfigureAwait(false)).Trim().Split(' ')[0];
     if(!Regex.IsMatch(sha,@"^[0-9a-fA-F]{40}$"))throw new IOException("Fabric 依赖校验值无效。");
     await Download(url,Instances.Inside(build,"libraries/"+relative),sha).ConfigureAwait(false);
     return "libraries/"+relative;
    }).ToArray();
    var vanilla=Download(server.url,Path.Combine(build,"server.jar"),server.sha1,"sha1",server.size);
    var libraries=Task.WhenAll(maven);
    await Task.WhenAll(libraries,vanilla).ConfigureAwait(false);
    string[] cp=libraries.Result;
    Instances.Atomic(Path.Combine(build,"launch.args"),"-Dfabric.gameJarPath=server.jar\n-cp\n"+string.Join(";",cp)+"\n"+profile.mainClass+"\n");
   }
  }else if(Index.dependencies.TryGetValue("forge",out token)||Index.dependencies.TryGetValue("neoforge",out token)){
   bool neo=Index.dependencies.ContainsKey("neoforge");
   string release=SafeVersion(token);
   string coordinate=neo?release:game+"-"+release;
   string baseUrl=neo?"https://maven.neoforged.net/releases/net/neoforged/neoforge/":"https://maven.minecraftforge.net/net/minecraftforge/forge/";
   string installerUrl=baseUrl+coordinate+"/"+(neo?"neoforge-":"forge-")+coordinate+"-installer.jar";
   string jar=Path.Combine(Stage,"loader-installer.jar");
   string hash=(await FetchText(installerUrl+".sha1").ConfigureAwait(false)).Trim().Split(' ')[0];
   await Download(installerUrl,jar,hash).ConfigureAwait(false);
   Install(java,jar,build);
  }else{
   var server=version.downloads["server"];
   await Download(server.url,Path.Combine(build,"server.jar"),server.sha1,"sha1",server.size).ConfigureAwait(false);
  }
  Dir=build;
  return java;
 }
 static string SafeVersion(string s){
  if(!Regex.IsMatch(s??"",@"^[A-Za-z0-9][A-Za-z0-9._+-]{0,59}$"))throw new IOException("清单版本格式无效。");
  return s;
 }
 static void Install(string java,string jar,string target) {
  var cfg=new ProcessStartInfo(java,"-jar "+Instances.Quote(jar)+" --installServer"){
   WorkingDirectory=target,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true
  };
  using(var p=Process.Start(cfg)){
   var output=p.StandardOutput.ReadToEndAsync();
   var error=p.StandardError.ReadToEndAsync();
   p.WaitForExit();
   if(p.ExitCode!=0)throw new IOException("加载器安装失败。\n"+string.Join("\n",(output.Result+"\n"+error.Result).Split('\n').Reverse().Take(12).Reverse()));
  }
 }
 static bool IsClientOnlyFabric(string file){
  using(var zip=ZipFile.OpenRead(file)){
   var entry=zip.GetEntry("fabric.mod.json");
   if(entry==null||entry.Length>1024*1024)return false;
   try{
    using(var r=new StreamReader(entry.Open())){
     var mod=Instances.Json().Deserialize<Dictionary<string,object>>(r.ReadToEnd());
     object env;
     return mod!=null&&mod.TryGetValue("environment",out env)&&(env as string)=="client";
    }
   }catch(ArgumentException){return false;}
  }
 }
 public Instance Save(Instance instance,Action<string> progress){
  if(Index!=null){
   instance.Java=PrepareIndex(instance.Java,progress).GetAwaiter().GetResult();
   instance.Entry=FindEntries(Dir).FirstOrDefault();
  }else if(installer!=null&&string.Equals(instance.Entry,Path.GetFileName(installer),StringComparison.OrdinalIgnoreCase)){
   progress("正在安装服务端加载器…");
   Install(instance.Java,installer,Dir);
   instance.Entry=FindEntries(Dir).FirstOrDefault();
  }
  if(instance.Entry==null||!File.Exists(Instances.Inside(Dir,instance.Entry)))
   throw new IOException("没有找到可启动的服务端入口。");
  string properties=Path.Combine(Dir,"server.properties");
  string existing=Instances.ReadProperty(properties,"level-name","world").Replace('\\','/');
  Instances.Inside(Dir,existing);
  instance.OriginalLevel=existing;
  Instances.WriteProperties(properties,new Dictionary<string,string>{{"level-name",existing}});
  if(ReuseLanPlayers){
   string currentNames=Path.Combine(Instances.Cobblemon.Dir,"whitelist.json");
   if(!File.Exists(currentNames))throw new IOException("找不到宝可梦服的白名单，请重新导入并取消沿用名单。");
   Instances.Atomic(Path.Combine(Dir,"whitelist.json"),File.ReadAllText(currentNames));
   Instances.WriteProperties(properties,new Dictionary<string,string>{
    {"online-mode","false"},{"enforce-secure-profile","false"},{"white-list","true"},{"enforce-whitelist","true"}
   });
  }
  Instances.Atomic(Path.Combine(Dir,"instance.json"),Instances.Json().Serialize(new {
   instance.Id,instance.Name,instance.Version,instance.Loader,instance.Java,instance.Entry,instance.Memory,instance.OriginalLevel
  }));
  // 每个导入实例在本机首次启动时单独接受 EULA。
  Instances.Atomic(Path.Combine(Dir,"eula.txt"),"eula=false\n");
  Directory.Move(Dir,instance.Dir);
  if(Directory.Exists(Stage))Directory.Delete(Stage,true);
  committed=true;
  return instance;
 }
 public static World LoadWorld(string source,Instance target,Action<string> progress,Func<World,bool> accept){
  LevelCompatibility(target);
  string scratch=Path.Combine(target.Dir,".world-import-"+Guid.NewGuid().ToString("N"));
  try{
   string from=source;
   if(!Directory.Exists(source)){
    Directory.CreateDirectory(scratch);
    progress("正在解压存档…");
    string extracted=Path.Combine(scratch,"extracted");
    Directory.CreateDirectory(extracted);
    Extract(source,extracted);
    from=Unwrap(extracted);
   }
   if(!Instances.IsWorld(from))throw new IOException("没有找到 Java 版世界。请选择包含 level.dat 的存档目录或 ZIP。");
   var world=Instances.InspectWorld(from,"");
   if(Instances.CompareVersions(world.Version,target.Version)>0)
    throw new IOException("存档来自 Minecraft "+world.Version+"，实例使用 "+target.Version+"。请选相同或更新的服务端版本。");
   if(!accept(world))return null;
   string lockFile=Path.Combine(from,"session.lock");
   FileStream sourceGuard=null;
   if(File.Exists(lockFile)){
    try{sourceGuard=File.Open(lockFile,FileMode.Open,FileAccess.Read,FileShare.None);}
    catch(IOException){throw new IOException("存档正在使用。请先退出该世界，再导入。");}
   }
   using(sourceGuard){
    if(!Directory.Exists(scratch))Directory.CreateDirectory(scratch);
    string copy=Path.Combine(scratch,"copy-"+Guid.NewGuid().ToString("N"));
    progress("正在复制世界和所有维度…");
    CopyTree(from,copy,false,true);
    if(!Instances.IsWorld(copy))throw new IOException("复制后的存档校验失败。");
    using(Instances.Lock()){
     LevelCompatibility(target);
     string worlds=Path.Combine(target.Dir,"worlds");
     Directory.CreateDirectory(worlds);
     string title=Directory.Exists(source)?Path.GetFileName(source.TrimEnd('\\','/')):Path.GetFileNameWithoutExtension(source);
     title=Regex.Replace(title??"","[^\\p{L}\\p{N} _-]","").Trim();
     if(title.Length>24)title=title.Substring(0,24).TrimEnd();
     world.Path="worlds/world-"+Guid.NewGuid().ToString("N")+(title.Length>0?"-"+title:"");
     Directory.Move(copy,Instances.Inside(target.Dir,world.Path));
    }
   }
   return world;
  }finally{if(Directory.Exists(scratch))Directory.Delete(scratch,true);}
 }
 static void LevelCompatibility(Instance target){
  if(Instances.PortInUse())throw new IOException("请先停服，再导入或选择世界。");
 }
}
