using System;
using System.Text;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
class Entry {
 public string Time{get;set;} public string Tag{get;set;} public string Message{get;set;} public string Tint{get;set;} public string Detail{get;set;}
 public string Key;public int Repeat=1;
}
class Feed{
 public List<Entry> Events=new List<Entry>(),Issues=new List<Entry>(),Logs=new List<Entry>();
 public long Changed; public bool Loaded,Stopping;
 long offset;DateTime created;string pending="";
 static Regex header=new Regex(@"^\[(\d\d:\d\d:\d\d)\] \[(.+?)/(INFO|WARN|ERROR|FATAL|DEBUG)\]: (.*)$",RegexOptions.Compiled);
 public void Clear(){offset=0;Loaded=Stopping=false;pending="";Events.Clear();Issues.Clear();Logs.Clear();Changed++;}
 public void Read(){
  if(!File.Exists(Host.Log))return;
  using(var f=new FileStream(Host.Log,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
   var dt=File.GetCreationTimeUtc(Host.Log);
   if(dt!=created||offset>f.Length){Clear();created=dt;}
   if(offset==f.Length)return;
   if(f.Length-offset>4000000)offset=f.Length-4000000;
   f.Position=offset;
   using(var r=new StreamReader(f,Encoding.UTF8)){
    var parts=(pending+r.ReadToEnd()).Split('\n');pending=parts.Last();offset=f.Position;
    foreach(var line in parts.Take(parts.Length-1))Parse(line.TrimEnd('\r'));
   }
  }
 }
 void Append(List<Entry> rows,string t,string tag,string msg,string color,string detail,string id=""){
  Entry last=rows.LastOrDefault();
  if(id!=""&&last!=null&&last.Key==id){
   last.Repeat++;last.Time=t;last.Message=msg+"  × "+last.Repeat;last.Detail=detail;Changed++;return;
  }
  rows.Add(new Entry{Time=t,Tag=tag,Message=msg,Tint=color,Detail=detail,Key=id});
  if(rows.Count>1300)rows.RemoveRange(0,200);Changed++;
 }
 public void Local(string m){Append(Events,DateTime.Now.ToString("HH:mm:ss"),"面板",m,"#A6BFFF",m);}
 public void Parse(string s){
  if(string.IsNullOrWhiteSpace(s))return;
  var h=header.Match(s);
  string t=h.Success?h.Groups[1].Value:"", level=h.Groups[3].Value, m=h.Success?h.Groups[4].Value:s.Trim();
  bool err=level=="ERROR"||level=="FATAL",warn=level=="WARN";
  string c=err?"#FFA39F":warn?"#FFCF86":"#9CB8E3";
  Append(Logs,t,err?"错误":warn?"警告":h.Success?"信息":"详情",m,c,s);
  if(err||warn){
   string id=Regex.Replace(m,@"^\.old File .+? for ","旧备份缺失或异常  ");
   if(m.StartsWith("No data fixer registered"))id="部分模组未注册数据转换器";
   if(m.Contains("ThreadLocalRandom accessed"))id="区块生成时检测到跨线程访问随机数";
   if(m.StartsWith("java.nio.file.FileAlreadyExistsException"))id="全局数据包路径已存在";
   Append(Issues,t,err?"错误":"警告",id,c,s,id);
  }
  var a=Regex.Match(m,@"^([^\s<>]+) (joined the game|left the game|has made the advancement|has completed the challenge|has reached the goal)(.*)");
  string text="",tag="系统",tone="#92BBFF";
  if(a.Success){
   string p=a.Groups[1].Value,what=a.Groups[2].Value;
   tag="玩家";tone="#6CE0BB";text=p+(what.StartsWith("joined")?" 加入了游戏":what.StartsWith("left")?" 离开了游戏":" 达成进度 "+a.Groups[3].Value.Trim());
   if(what.StartsWith("left"))tone="#F3BD88";
   if(what.StartsWith("has")){tag="成就";tone="#C6A7FF";}
  }else if(m.StartsWith("Done (")){Loaded=true;text="世界加载完成";tone="#6CE0BB";}
  else if(m.StartsWith("Starting Minecraft server on "))text="开始监听 "+m.Substring("Starting Minecraft server on ".Length);
  else if(m.StartsWith("Loading Minecraft ")&&m.Contains("Fabric Loader"))text="正在启动 Minecraft 与 Fabric";
  else if(m.StartsWith("Stopping server")){Stopping=true;text="正在停止服务并保存世界";}
  else if(m.Contains("All dimensions are saved"))text="所有维度已保存";
  else if(m.StartsWith("Saved the game"))text="世界已保存";
  else if(m.StartsWith("Can't keep up!")){text="服务器短时落后 "+Regex.Match(m,@"\d+ms").Value;tag="性能";tone="#FFCB87";}
  else if(m.StartsWith("Average time per tick:")){t=Logs.Count>1?Logs[Logs.Count-2].Time:"";text="平均每刻 "+Regex.Match(m,@"[\d.]+ms").Value+"   /   目标 50 ms 以内";tag="性能";tone="#8DDCCE";}
  else if(m.Contains("whitelisted player(s):"))text="白名单  "+m.Substring(m.IndexOf("player(s):")+10).Trim();
  else if(m.StartsWith("Loaded ")&&m.Contains(" chapter groups,"))text="已加载 "+Regex.Match(m,@"(\d+) quests").Groups[1].Value+" 个任务";
  else if(m.StartsWith("Loaded ")&&m.Contains(" Pokémon species"))text="已加载 "+Regex.Match(m,@"\d+").Value+" 种宝可梦";
  else if(m.Contains("OutOfMemoryError")||level=="FATAL"||m.Contains("FAILED TO BIND")||m.Contains("Encountered an unexpected exception")){tag="错误";text=m;tone="#FFA39F";}
  else if(m.StartsWith("<")&&m.Contains(">")){tag="聊天";text=m;tone="#C6A7FF";}
  if(text!="")Append(Events,t,tag,text,tone,s);
 }
}
