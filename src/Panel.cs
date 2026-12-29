using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Threading;
class Panel {
 Window w;
 Feed feed=new Feed();
 Process java,starter;
 Instance pending,starting;
 bool pendingWifi;
 DateTime switchingAt;
 Host.Players status;
 DateTime last=DateTime.MinValue,lastCpu,noticeEnd,updated;
 double previous;
 string ip="",note="",namesSig="",lastcmd="";
 int tab,failures;bool ready,busy,paused,stopping,scan=true;
 long drawn=-1;
 DispatcherTimer timer=new DispatcherTimer();
 T Get<T>(string name) where T:FrameworkElement => (T)w.FindName(name);
 Button Btn(string key)=>Get<Button>(key);
 TextBlock Txt(string key)=>Get<TextBlock>(key);
 TextBox input=>Get<TextBox>("Input");
 static Brush Col(string c)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(c));
 void Button(string key,Action act){Btn(key).Click+=(s,e)=>{try{act();}catch(Exception x){Info(x.Message);}};}
 void Info(string s){note=s;noticeEnd=DateTime.Now.AddSeconds(7);Footer();}
 void Footer(){
  string s=note;
  if(DateTime.Now>=noticeEnd)s=paused?"日志显示已暂停，服务器继续运行":scan?"正在查找本机服务器…":java==null?(starter!=null?"正在准备启动，请稍候":"选择 Wi-Fi 或 Radmin 开服，也可以打开实例管理"):
   (ready?"更新于 "+updated.ToString("HH:mm:ss")+"    ·    关闭面板不会停服":stopping?"正在保存，请等待服务端退出":"等待服务器响应，请勿重复开服");
  Txt("Notice").Text=s;Txt("Notice").ToolTip=s;
 }
 [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr h,int a,ref int x,int size);
 [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr h,int c);
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
 string preview;
 public Panel(string snap){
  preview=snap;
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Panel.xaml")) w=(Window)XamlReader.Load(stream);
  w.ShowActivated=false;
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Cobblemon.ico"))
   w.Icon=new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames.Last();
  w.Width=Math.Max(w.MinWidth,Math.Min(w.Width,SystemParameters.WorkArea.Width-28));
  w.Height=Math.Max(w.MinHeight,Math.Min(w.Height,SystemParameters.WorkArea.Height-25));
  if(preview!=null){w.ShowInTaskbar=false;w.ShowActivated=false;w.Opacity=0;}
  w.SourceInitialized+=(s,e)=>{int val=1;DwmSetWindowAttribute(new WindowInteropHelper(w).Handle,20,ref val,4);};
  Grid banner=Get<Grid>("Banner");banner.SizeChanged+=(s,e)=>banner.Clip=new RectangleGeometry(new Rect(banner.RenderSize),13,13);
  Get<Image>("Scene").Source=Art.Horizon();
  Button("Copy",()=>{Clipboard.SetText(ip+":25565");Info("已复制  "+ip+":25565");});
  Button("Files",()=>Process.Start("explorer.exe",Instances.Quote(Host.Current.Dir)));
  Button("Raw",()=>Process.Start("notepad.exe","\""+Host.Log+"\""));
  Button("StartWifi",()=>AskStart(true));Button("StartVpn",()=>AskStart(false));
  Button("Manage",()=>new Manager(w,()=>java!=null?Host.Current:null,()=>java!=null||starter!=null||pending!=null||Instances.PortInUse(),RequestStart).Show());
  Button("Stop",()=>Command("stop"));Button("Tick",()=>Command("tick query"));Button("Save",()=>Command("save-all"));
  Button("Key",()=>Choose(0));Button("Warn",()=>Choose(1));Button("All",()=>Choose(2));
  Button("Pause",()=>{paused=!paused;Btn("Pause").Content=paused?"继续":"暂停";if(!paused)RenderLogs();noticeEnd=DateTime.MinValue;Footer();});
  Button("Send",()=>Command(input.Text));
  input.TextChanged+=(s,e)=>Txt("Hint").Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Hidden;
  input.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter){Command(input.Text);e.Handled=true;}else if(e.Key==Key.Up&&input.Text==""){input.Text=lastcmd;input.CaretIndex=input.Text.Length;}};
  var list=Get<ListBox>("Lines");list.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.C&&Keyboard.Modifiers==ModifierKeys.Control&&list.SelectedItem is Entry item){try{Clipboard.SetText(item.Detail);Info("已复制所选日志");}catch{Info("剪贴板正在使用");}e.Handled=true;}};
  Choose(0);Display();
  timer.Interval=TimeSpan.FromSeconds(1);
  timer.Tick+=async(s,e)=>await Poll();
  w.Loaded+=async(s,e)=>{
   await Poll();timer.Start();
   if(preview!=null){
    await Task.Delay(1400);await Poll();await Task.Delay(550);
    timer.Stop();
    Snap(preview);
    Choose(1);w.Width=900;w.Height=662;await Task.Delay(220);Snap(preview+".small.png");
    w.Close();
   }
  };
  w.Closed+=(s,e)=>timer.Stop();
 }
 void Snap(string file){
  w.UpdateLayout();var v=(FrameworkElement)w.Content;
  var img=new RenderTargetBitmap((int)w.ActualWidth,(int)w.ActualHeight-34,96,96,PixelFormats.Pbgra32);
  var dv=new DrawingVisual();using(var dc=dv.RenderOpen()){
   dc.DrawRectangle(w.Background,null,new Rect(0,0,img.Width,img.Height));
   dc.DrawRectangle(new VisualBrush(v),null,new Rect(22,18,v.ActualWidth,v.ActualHeight));
  }
  img.Render(dv);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(img));using(var f=File.Create(file))enc.Save(f);
 }
 void AskStart(bool wifi){
  if(!Host.Current.BuiltIn&&Instances.ReadProperty(Path.Combine(Host.Current.Dir,"eula.txt"),"eula","false")!="true"){
   new Manager(w,()=>null,()=>starter!=null||Instances.PortInUse(),RequestStart).Show();
   return;
  }
  RequestStart(Host.Current,wifi);
 }
 bool RequestStart(Instance instance,bool wifi){
  if(stopping||pending!=null||scan||starter!=null&&java==null)return false;
  Instances.Address(wifi);
  Instances.ValidateStart(instance);
  if(java==null){Start(instance,wifi);return true;}
  if(instance.Id==Host.Current.Id)return false;
  if(!ready)throw new IOException("当前服务器正在启动或等待响应。请在服务器就绪后切换。");
  string question="切换至「"+instance.Name+"」？\n当前有 "+status.online+" 位玩家在线。控制台会保存当前世界，停服后启动所选实例。";
  if(MessageBox.Show(w,question,"切换服务器实例",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return false;
  Host.Send(java,"stop");
  pending=instance;pendingWifi=wifi;switchingAt=DateTime.Now;stopping=true;ready=false;
  Info("正在保存当前世界，随后启动 "+instance.Name);
  Display();
  return true;
 }
 void Start(Instance instance,bool wifi){
  if(java!=null||starter!=null)return;
  if(Instances.PortInUse())throw new IOException("25565 正在使用，请先停止当前服务器。");
  Instances.ValidateStart(instance);
  Host.Current=instance;
  starting=instance;feed.Clear();RenderLogs();
  string error=instance.BuiltIn?Path.Combine(Host.Root,"panel-error.txt"):Path.Combine(instance.Dir,"panel-error.txt");
  if(File.Exists(error))File.Delete(error);
  starter=Host.Start(instance,wifi);last=DateTime.MinValue;
  Info("正在启动 "+instance.Name+" · "+(wifi?"Wi-Fi":"Radmin VPN"));Display();
 }
 void Command(string cmd){
  cmd=cmd.Trim().TrimStart('/').Trim();
  if(cmd==""||java==null||stopping||(!ready&&!cmd.Equals("stop",StringComparison.OrdinalIgnoreCase)))return;
  bool stop=cmd.Equals("stop",StringComparison.OrdinalIgnoreCase);
  if(stop&&MessageBox.Show(w,(ready?"当前有 "+status.online+" 位玩家在线。":"暂时无法确认在线人数。")+"保存世界并停止服务器？","安全停服",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  try{
   Host.Send(java,cmd);
   if(stop){stopping=true;ready=false;Display();}
   if(cmd!="tick query"&&cmd!="save-all"&&!stop)Choose(2);
   else Choose(0);
   lastcmd=cmd;input.Clear();Info(stop?"停服指令已发送，正在保存世界":"已发送  /"+cmd);
  }catch(Exception e){Info(e.Message);}
 }
 void Choose(int n){
  tab=n;drawn=-1;
  var ids=new[]{"Key","Warn","All"};
  for(int i=0;i<3;i++){var b=Btn(ids[i]);b.Background=Col(i==n?"#23443F":"#192231");b.Foreground=Col(i==n?"#81ECCC":"#B8C6DD");}
  RenderLogs();
 }
 void RenderLogs(){
  if(paused||feed.Changed==drawn)return;
  drawn=feed.Changed;
  var source=tab==0?feed.Events:tab==1?feed.Issues:feed.Logs;
  var l=Get<ListBox>("Lines");
  var rows=source.Skip(Math.Max(0,source.Count-700)).ToList();
  if(rows.Count==0)rows.Add(new Entry{Time="—",Tag="提示",Tint="#97B9F2",Message=tab==1?"暂无异常记录":"等待服务器日志…"});
  l.ItemsSource=rows;l.ScrollIntoView(rows.Last());
  l.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
   if(!paused&&l.Template.FindName("PART_ScrollViewer",l) is ScrollViewer sv)sv.ScrollToEnd();
   else if(!paused&&VisualTreeHelper.GetChildrenCount(l)>0){
    var box=VisualTreeHelper.GetChild(l,0) as Border;
    if(box!=null&&box.Child is ScrollViewer scroll)scroll.ScrollToEnd();
   }
  }));
 }
 void People(){
  string[] names=Host.Names();
  var online=ready&&status.sample!=null?status.sample.Select(x=>x.name).ToArray():new string[0];
  string sig=string.Join(",",names)+"|"+string.Join(",",online)+"|"+ready;
  if(sig==namesSig)return;
  namesSig=sig;var panel=Get<StackPanel>("People");panel.Children.Clear();
  Txt("WhiteCount").Text=names.Length+" 人";
  foreach(string name in names.Union(online).OrderByDescending(x=>online.Contains(x))){
   bool on=online.Contains(name);
   var row=new DockPanel{Height=45,LastChildFill=true};
   var avatar=new Image{Width=32,Height=32,Source=Art.Avatar(name),Margin=new Thickness(0,0,11,0)};
   RenderOptions.SetBitmapScalingMode(avatar,BitmapScalingMode.NearestNeighbor);
   avatar.Clip=new RectangleGeometry(new Rect(0,0,32,32),6,6);
   row.Children.Add(avatar);
   var state=new TextBlock{Text=on?"在线":(java!=null&&!ready||ready&&status.online>online.Length)?"未知":"离线",Foreground=Col(on?"#71E5BD":"#A4B3CA"),FontSize=13,VerticalAlignment=VerticalAlignment.Center};
   DockPanel.SetDock(state,Dock.Right);row.Children.Add(state);
   var label=new TextBlock{Text=name,ToolTip=name,FontSize=15,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};
   row.Children.Add(label);panel.Children.Add(row);
  }
  if(names.Length==0)panel.Children.Add(new TextBlock{Text="开服后输入 whitelist add 游戏名",Foreground=Col("#B2C3DA"),TextWrapping=TextWrapping.Wrap});
 }
 void Display(){
  bool live=java!=null,opening=starter!=null&&!live;
  string color=ready?"#70ECC0":live||opening?"#FFD38C":"#C0CCDE";
  Txt("InstanceName").Text=Host.Current.Name;
  Txt("InstanceName").ToolTip=Host.Current.Name;
  Txt("InstanceVersion").Text=Host.Current.Version;
  Txt("InstanceSummary").Text="Minecraft "+Host.Current.Summary;
  Btn("Manage").IsEnabled=!scan;
  Txt("State").Text=ready?"运行中":stopping?"正在停服":scan?"正在连接":opening||live&&!feed.Loaded?"启动中":live?"等待响应":"未启动";
  Txt("State").Foreground=Get<System.Windows.Shapes.Ellipse>("Light").Fill=Col(color);
  Txt("Network").Text=live?(ip.StartsWith("26.")?"Radmin VPN":"Wi-Fi"):"局域网联机";
  Txt("Address").Text=live?ip+":25565":"";
  Btn("Copy").Visibility=live?Visibility.Visible:Visibility.Collapsed;
  foreach(var key in new[]{"StartWifi","StartVpn"}){Btn(key).Visibility=live?Visibility.Collapsed:Visibility.Visible;Btn(key).IsEnabled=!opening&&!scan&&pending==null;}
  Btn("Stop").Visibility=live?Visibility.Visible:Visibility.Collapsed;
  foreach(var key in new[]{"Save","Tick","Stop","Send"})Btn(key).IsEnabled=ready&&!stopping;
  bool modernTick=Instances.CompareVersions(Host.Current.Version,"1.20.3")>=0;
  Btn("Tick").IsEnabled=ready&&!stopping&&modernTick;
  Btn("Tick").ToolTip=modernTick?"查询平均每刻耗时":"此 Minecraft 版本没有 tick query 指令。";
  Btn("Stop").IsEnabled=live&&!stopping&&(ready||feed.Loaded&&failures>=2);
  input.IsEnabled=ready&&!stopping;
  Txt("Count").Text=ready?status.online+" / "+status.max:"—";
  if(!live)foreach(var k in new[]{"Uptime","Memory","Cpu"})Txt(k).Text="—";
  Footer();
 }
 async Task Poll(){
  if(busy)return;busy=true;
  try{
   DateTime now=DateTime.Now;
   if(java!=null&&java.HasExited){
    java.Dispose();java=null;ready=stopping=false;namesSig="";status=null;last=DateTime.MinValue;
    Info("服务器已退出，请查看日志确认保存结果。");
   }
   if(starter!=null&&starter.HasExited){
    int code=starter.ExitCode;starter.Dispose();starter=null;
    if(code!=0){
     pending=null;
     var failed=starting??Host.Current;
     string err=failed.BuiltIn?Path.Combine(Host.Root,"panel-error.txt"):Path.Combine(failed.Dir,"panel-error.txt");
     Info(File.Exists(err)?File.ReadAllText(err):"服务器退出，代码 "+code+"。可打开完整日志查看。");
     if(preview==null&&File.Exists(err))Process.Start("notepad.exe",Instances.Quote(err));
     else if(preview==null&&File.Exists(failed.StartupLog))Process.Start("notepad.exe",Instances.Quote(failed.StartupLog));
    }
    starting=null;
   }
   if(java==null&&starter==null&&pending!=null&&Instances.SlotAvailable()){
    var next=pending;
    pending=null;
    Start(next,pendingWifi);
   }
   if(pending!=null&&(DateTime.Now-switchingAt).TotalSeconds>120){
    pending=null;
    Info("等待停服超时。确认原实例已退出后，可以重新选择目标实例。");
   }
   if(java==null&&(now-last).TotalSeconds>(starter==null?4:1)){
    last=now;
    var live=await Task.Run(()=>{Instance instance;var process=Instances.Find(out instance);return Tuple.Create(process,instance);});
    java=live.Item1;scan=false;
    if(java!=null){Host.Current=live.Item2;ip=Host.Ip();lastCpu=DateTime.MinValue;last=DateTime.MinValue;failures=0;feed.Clear();namesSig="";}
   }
   feed.Read();RenderLogs();
   if(java!=null&&!java.HasExited){
    java.Refresh();
    var uptime=now-java.StartTime;var use=java.TotalProcessorTime.TotalSeconds;
    if(lastCpu!=DateTime.MinValue&&(now-lastCpu).TotalSeconds>.1)Txt("Cpu").Text=Math.Max(0,Math.Min(100,(use-previous)/(now-lastCpu).TotalSeconds*100/Environment.ProcessorCount)).ToString("0.0")+" %";
    lastCpu=now;previous=use;
    Txt("Memory").Text=(java.WorkingSet64/1073741824.0).ToString("0.00")+" GB";
    Txt("Uptime").Text=(int)uptime.TotalHours+uptime.ToString(@"\:mm\:ss");
    if(feed.Stopping&&ready&&java.StartTime.ToUniversalTime()<=File.GetCreationTimeUtc(Host.Log).AddSeconds(5)){stopping=true;ready=false;}
    if(!stopping&&(now-last).TotalSeconds>=4&&w.WindowState!=WindowState.Minimized){
     last=now;
     try{
      var r=await Task.Run(()=>Host.Ping(ip));if(r==null)throw new IOException();
      status=r;updated=DateTime.Now;ready=!stopping;failures=0;
     }catch{if(++failures>=2)ready=false;}
    }
   }
   Display();People();
  }catch(Exception ex){Info("刷新失败  "+ex.Message);}finally{busy=false;}
 }
 [STAThread]static void Main(string[] args){
  try{
   if(args.Length==4&&args[0]=="--run-instance"){
    Host.Root=Path.GetFullPath(args[3]);
    Environment.ExitCode=Instances.Run(args[1],args[2]=="WiFi");
    return;
   }
   bool snap=args.Length==2&&args[0]=="--preview";
   bool first;
   using(var mutex=new Mutex(true,snap?"Local\\LGCMPreview":"Local\\LGCMPanel61",out first)){
    if(!first){
     foreach(var p in Process.GetProcessesByName(Process.GetCurrentProcess().ProcessName))if(p.Id!=Process.GetCurrentProcess().Id&&p.MainWindowHandle!=IntPtr.Zero){ShowWindow(p.MainWindowHandle,9);SetForegroundWindow(p.MainWindowHandle);break;}return;
    }
    var app=new Application();
    var ui=new Panel(snap?args[1]:null);app.Run(ui.w);
   }
  }catch(Exception ex){
   File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"panel-fault.txt"),ex.ToString());
   if(args.Length==0)MessageBox.Show("面板未能打开，请查看 panel-fault.txt。\n"+ex.Message);
  }
 }
}



