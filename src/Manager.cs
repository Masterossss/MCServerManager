using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Threading.Tasks;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

class Manager {
 readonly Window owner;
 readonly Func<Instance> active;
 readonly Func<bool> occupied;
 readonly Func<Instance,bool,bool> launch;
 readonly Window window;
 readonly ListBox list=new ListBox();
 readonly StackPanel detail=new StackPanel();
 readonly TextBlock tip;
 readonly Button import;
 bool processing;
 static Brush Bg=>BrushOf("#10151F");
 static Brush Surface=>BrushOf("#192231");
 static Brush Text=>BrushOf("#F2F5FC");
 static Brush Sub=>BrushOf("#ACB9CE");
 static Brush Mint=>BrushOf("#76E5C4");
 static Brush BrushOf(string c)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(c));
 static Window Dialog(Window parent,string title,double width,double height){
  var dlg=new Window{Owner=parent,Title=title,Width=width,Height=height,Background=Bg,Foreground=Text,
   FontFamily=parent.FontFamily,FontSize=14,WindowStartupLocation=WindowStartupLocation.CenterOwner,
   ResizeMode=ResizeMode.CanResize,ShowInTaskbar=false,MinWidth=Math.Min(480,width),MinHeight=Math.Min(410,height)};
  dlg.Resources.MergedDictionaries.Add(parent.Resources);
  dlg.SourceInitialized+=(s,e)=>{int dark=1;DarkTitle(new WindowInteropHelper(dlg).Handle,20,ref dark,4);};
  return dlg;
 }
 [System.Runtime.InteropServices.DllImport("dwmapi.dll",EntryPoint="DwmSetWindowAttribute")]
 static extern int DarkTitle(IntPtr window,int attribute,ref int value,int size);
 static TextBlock Label(string value,double size=14,Brush brush=null)=>new TextBlock{
  Text=value,FontSize=size,Foreground=brush??Text,TextWrapping=TextWrapping.Wrap
 };
 static Button Btn(string label,Action click,bool primary=false){
  var b=new Button{Content=label,Height=43,Margin=new Thickness(0,0,8,0)};
  if(primary){b.Background=Mint;b.Foreground=Bg;b.FontWeight=FontWeights.SemiBold;}
  b.Click+=(s,e)=>click();return b;
 }
 static Border Card(UIElement child)=>new Border(){Background=Surface,BorderBrush=BrushOf("#344258"),
  BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(11),Padding=new Thickness(17),Child=child};
 static void AddRow(Grid grid,UIElement child,int row){Grid.SetRow(child,row);grid.Children.Add(child);}
 public Manager(Window parent,Func<Instance> current,Func<bool> busy,Func<Instance,bool,bool> onStart){
  owner=parent;active=current;occupied=busy;launch=onStart;
  window=Dialog(owner,"实例管理",860,610);
  window.MinWidth=800;
  var main=new Grid{Margin=new Thickness(24,18,24,17)};
  foreach(var h in new[]{64d,0,48})main.RowDefinitions.Add(new RowDefinition{Height=h==0?new GridLength(1,GridUnitType.Star):new GridLength(h)});
  var header=new DockPanel{LastChildFill=false};
  var heading=Label("服务器实例",25);heading.FontWeight=FontWeights.SemiBold;heading.VerticalAlignment=VerticalAlignment.Center;header.Children.Add(heading);
  import=Btn("导入整合包",()=>ImportPack(),true);
  DockPanel.SetDock(import,Dock.Right);header.Children.Add(import);
  AddRow(main,header,0);
  var body=new Grid();
  body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(270)});
  body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(14)});
  body.ColumnDefinitions.Add(new ColumnDefinition());
  list.Background=Bg;list.Foreground=Text;list.BorderThickness=new Thickness(0);
  list.ItemContainerStyle=(Style)owner.FindResource("InstanceRow");
  list.HorizontalContentAlignment=HorizontalAlignment.Stretch;
  ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
  body.Children.Add(list);
  var right=Card(new ScrollViewer{Content=detail,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  Grid.SetColumn(right,2);body.Children.Add(right);AddRow(main,body,1);
  tip=Label("同一时间可运行一个实例。玩家在 PCL 选择对应整合包后，使用原联机地址。",13,Sub);
  tip.VerticalAlignment=VerticalAlignment.Bottom;AddRow(main,tip,2);
  window.Content=main;
  window.Closing+=(s,e)=>{if(processing){tip.Text="导入还在进行，请等完成后再关闭窗口。";e.Cancel=true;}};
  list.SelectionChanged+=(s,e)=>Attempt(Draw);
  Populate(active()?.Id??Host.Current.Id);
 }
 void Populate(string id){
  list.Items.Clear();
  foreach(var i in Instances.All()){
   var rows=new StackPanel{Margin=new Thickness(12,9,10,9)};
   var label=Label(i.Name,16);label.FontWeight=FontWeights.SemiBold;
   rows.Children.Add(label);
   rows.Children.Add(Label(i.Summary,12,Sub));
   if(active()?.Id==i.Id)rows.Children.Add(Label("正在使用",12,Mint));
   else if(i.BuiltIn)rows.Children.Add(Label("现有世界",12,Sub));
   var item=new ListBoxItem{Background=Surface,Padding=new Thickness(0),Margin=new Thickness(0,0,0,8),Content=rows,Tag=i};
   System.Windows.Automation.AutomationProperties.SetName(item,i.Name);
   list.Items.Add(item);
   if(i.Id==id)list.SelectedItem=item;
  }
  if(list.SelectedIndex<0)list.SelectedIndex=0;
 }
 public void Show()=>window.ShowDialog();
 Instance Selection => (list.SelectedItem as ListBoxItem)?.Tag as Instance;
 void Draw(){
  detail.Children.Clear();
  var i=Selection;
  if(i==null)return;
  var title=Label(i.Name,24);title.FontWeight=FontWeights.SemiBold;detail.Children.Add(title);
  var stack=Label(i.Summary,14,Mint);stack.Margin=new Thickness(0,4,0,16);detail.Children.Add(stack);
  StopSpacing();
  var worlds=Instances.Worlds(i);
  bool canChange=!processing&&!occupied();
  detail.Children.Add(Label("开服世界",13,Sub));
  var worldList=new ComboBox{Height=38,ItemsSource=worlds,DisplayMemberPath="Label",SelectedIndex=0,Margin=new Thickness(0,5,0,9),
   Foreground=BrushOf("#142232"),Background=Brushes.White};
  System.Windows.Automation.AutomationProperties.SetName(worldList,"开服世界");
  worldList.IsEnabled=canChange;
  worldList.ToolTip=worlds[0].Path;
  detail.Children.Add(worldList);
  var worldActions=new WrapPanel{Margin=new Thickness(0,2,0,15)};
  var worldSet=Btn("设为开服世界",()=>{
   var chosen=(World)worldList.SelectedItem;
   if(ApproveWorld(chosen,i)){Attempt(()=>{Instances.SetLevel(i,chosen);Draw();tip.Text="下次将加载 "+chosen.Name;});}
  });
  worldSet.IsEnabled=false;
  worldActions.Children.Add(worldSet);
  var importWorld=Btn("导入存档",()=>ImportWorld(i));
  importWorld.IsEnabled=canChange;worldActions.Children.Add(importWorld);
  detail.Children.Add(worldActions);
  if(occupied()){
   detail.Children.Add(Label("停服后可以导入存档或更换开服世界。",12,Sub));
  }else if(i.BuiltIn){
   detail.Children.Add(Label("原宝可梦世界保存在 world，可以随时选回。",12,Sub));
  }else{
   detail.Children.Add(Label("同一实例的备选世界共用这套模组配置。",12,Sub));
  }
  var path=Label(i.Dir,12,Sub);path.Margin=new Thickness(0,16,0,13);detail.Children.Add(path);
  var actions=new WrapPanel();
  string mode=active()==null?"":Instances.ReadProperty(active().Properties,"server-ip","").StartsWith("26.")?"Radmin":"Wi-Fi";
  if(active()==null){
   var wifi=Btn("Wi-Fi 开服",()=>Start(i,true),true);
   var vpn=Btn("Radmin 开服",()=>Start(i,false));
   wifi.IsEnabled=vpn.IsEnabled=canChange;
   worldList.SelectionChanged+=(s,e)=>{
    bool pending=worldList.SelectedIndex>0;
    worldSet.IsEnabled=pending&&canChange;
    wifi.IsEnabled=vpn.IsEnabled=importWorld.IsEnabled=canChange&&!pending;
    if(worldList.SelectedItem is World selected)worldList.ToolTip=selected.Path;
    tip.Text=pending?"请点击「设为开服世界」确认选择，或选回列表第一项取消。":"下次将加载 "+worlds[0].Label;
   };
   actions.Children.Add(wifi);actions.Children.Add(vpn);
  }else if(active().Id!=i.Id){
   var change=Btn("保存并切换 · "+mode,()=>Start(i,mode=="Wi-Fi"),true);
   change.IsEnabled=!processing;actions.Children.Add(change);
  }else{
   var state=Label("当前实例",14,Mint);state.Margin=new Thickness(4,0,12,0);state.VerticalAlignment=VerticalAlignment.Center;actions.Children.Add(state);
  }
  var folder=Btn("打开目录",()=>Attempt(()=>System.Diagnostics.Process.Start("explorer.exe",Instances.Quote(i.Dir))));
  actions.Children.Add(folder);
  detail.Children.Add(actions);
 }
 void StopSpacing(){
  var line=new Border{Height=1,Background=BrushOf("#344258"),Margin=new Thickness(0,0,0,15)};
  detail.Children.Add(line);
 }
 void Attempt(Action f){
  try{f();}
  catch(Exception ex){tip.Text=ex.Message;}
 }
 bool ApproveWorld(World w,Instance i) {
  try{
   if(Instances.CompareVersions(w.Version,i.Version)>0)throw new IOException("这个世界的保存版本比此实例更新。请选相同或更新的服务端版本。");
   string v=string.IsNullOrWhiteSpace(w.Version)?"无法读取世界版本":w.Version+" → "+i.Version;
   return MessageBox.Show(window,"加载这个世界前，请确认实例安装了它所需的模组和数据包。\n"+v,
    "核对世界兼容性",MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)==MessageBoxResult.OK;
  }catch(Exception ex){tip.Text=ex.Message;return false;}
 }
 void Start(Instance instance,bool wifi) {
  Attempt(()=>{
   Instances.Address(wifi);
   if(!instance.BuiltIn&&Instances.ReadProperty(Path.Combine(instance.Dir,"eula.txt"),"eula","false")!="true"){
    var consent=Dialog(window,"Minecraft EULA",510,260);
    consent.ResizeMode=ResizeMode.NoResize;
    consent.MinHeight=0;
    var rows=new StackPanel{Margin=new Thickness(22)};
    var msg=Label("启动「"+instance.Name+"」前，请阅读并确认 Minecraft EULA。",16);
    rows.Children.Add(msg);
    var open=Btn("打开 Minecraft EULA",()=>System.Diagnostics.Process.Start("https://aka.ms/MinecraftEULA"));
    open.HorizontalAlignment=HorizontalAlignment.Left;
    open.Margin=new Thickness(0,12,0,12);rows.Children.Add(open);
    var btns=new WrapPanel();
    btns.Children.Add(Btn("我已阅读并同意",()=>consent.DialogResult=true,true));
    btns.Children.Add(Btn("取消",()=>consent.DialogResult=false));
    rows.Children.Add(btns);consent.Content=rows;
    if(consent.ShowDialog()!=true)return;
    Instances.Atomic(Path.Combine(instance.Dir,"eula.txt"),"eula=true\n");
   }
   if(launch(instance,wifi))window.Close();
  });
 }
 static string Source(Window parent,bool world) {
  var w=Dialog(parent,world?"导入世界存档":"导入整合包",485,190);
  w.MinHeight=0;w.ResizeMode=ResizeMode.NoResize;
  var panel=new StackPanel{Margin=new Thickness(19)};
  panel.Children.Add(Label(world?"选择 Java 版存档 ZIP，或包含 level.dat 的世界目录。":"选择可信的 Modrinth 整合包、服务端 ZIP 或服务端目录。导入时可能运行加载器安装程序。",15));
  var bar=new WrapPanel{Margin=new Thickness(0,18,0,0)};
  string result=null;
  bar.Children.Add(Btn("选择压缩包",()=>{
   var pick=new OpenFileDialog{Filter=world?"世界存档 (*.zip)|*.zip":"整合包与服务端 (*.mrpack;*.zip)|*.mrpack;*.zip",CheckFileExists=true};
   if(pick.ShowDialog(w)==true){result=pick.FileName;w.DialogResult=true;}
  },true));
  bar.Children.Add(Btn("选择文件夹",()=>{
   using(var pick=new Forms.FolderBrowserDialog{Description=world?"选择世界存档目录":"选择服务端目录",ShowNewFolderButton=false})
    if(pick.ShowDialog(new OwnerHandle(w))==Forms.DialogResult.OK){result=pick.SelectedPath;w.DialogResult=true;}
  }));
  panel.Children.Add(bar);w.Content=panel;
  return w.ShowDialog()==true?result:null;
 }
 sealed class OwnerHandle : Forms.IWin32Window {
  public IntPtr Handle {get;}
  public OwnerHandle(Window w){Handle=new WindowInteropHelper(w).Handle;}
 }
 async void ImportPack(){
  string source=Source(window,false);
  if(source==null)return;
  processing=true;import.IsEnabled=false;list.IsEnabled=false;Draw();
  var progress=new Progress<string>(x=>tip.Text=x);
  try{
   using(var pack=new PackImport()){
    await Task.Run(()=>pack.Load(source,((IProgress<string>)progress).Report));
    var instance=PackForm(pack);
    if(instance==null){tip.Text="已取消导入";return;}
    var result=await Task.Run(()=>pack.Save(instance,((IProgress<string>)progress).Report));
    Populate(result.Id);tip.Text="整合包已导入，可以使用自带世界或导入存档。";
   }
  }catch(Exception ex){tip.Text=ex.Message;}
  finally{processing=false;list.IsEnabled=true;import.IsEnabled=true;Attempt(Draw);}
 }
 Instance PackForm(PackImport pack){
  var w=Dialog(window,"配置服务端",650,Math.Min(642,SystemParameters.WorkArea.Height-22));
  var rows=new StackPanel{Margin=new Thickness(22,17,22,13)};
  w.Content=new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  TextBox name=Field(rows,"实例名称",pack.Name);
  TextBox version=Field(rows,"Minecraft 版本",pack.Version??"");
  TextBox loader=Field(rows,"模组加载器（例如原版、Fabric 或 Forge 47.4.0）",pack.Loader??"");
  version.IsReadOnly=loader.IsReadOnly=pack.Index!=null;
  var entry=new ComboBox{ItemsSource=pack.Entries,SelectedIndex=0,Margin=new Thickness(0,4,0,9),Height=31};
  if(pack.Index==null){rows.Children.Add(Label("服务端启动文件",13,Sub));rows.Children.Add(entry);}
  var java=Field(rows,"Java 路径",string.IsNullOrEmpty(version.Text)?"":Instances.JavaFor(version.Text));
  var buttons=new WrapPanel{Margin=new Thickness(0,-4,0,6)};
  buttons.Children.Add(Btn("自动匹配 Java",()=>java.Text=Instances.JavaFor(version.Text)));
  buttons.Children.Add(Btn("选择 java.exe",()=>{
   var pick=new OpenFileDialog{Filter="Java (java.exe)|java.exe",CheckFileExists=true};if(pick.ShowDialog(w)==true)java.Text=pick.FileName;
  }));
  rows.Children.Add(buttons);
  TextBox memory=Field(rows,"最大堆内存（GB）","4");
  var lan=new CheckBox{Content="复制宝可梦服白名单，允许 PCL 离线登录",Foreground=Text,Margin=new Thickness(0,2,0,8)};
  rows.Children.Add(lan);
  if(pack.Index==null)version.LostFocus+=(s,e)=>{if(String.IsNullOrWhiteSpace(java.Text))java.Text=Instances.JavaFor(version.Text);};
  var error=Label("",12,BrushOf("#FFA39F"));error.MinHeight=32;rows.Children.Add(error);
  Instance result=null;
  rows.Children.Add(Btn("导入实例",()=>{
   int mb;
   if(string.IsNullOrWhiteSpace(name.Text)||string.IsNullOrWhiteSpace(version.Text)||string.IsNullOrWhiteSpace(loader.Text)){
    error.Text="请填写实例名称、Minecraft 版本和加载器。";return;
   }
   if(!File.Exists(java.Text.Trim())||!Path.GetFileName(java.Text.Trim()).Equals("java.exe",StringComparison.OrdinalIgnoreCase)){
    error.Text="请选择该版本需要的 java.exe。";return;
   }
   if(!int.TryParse(memory.Text,out mb)||mb<1||mb>32){error.Text="内存请输入 1 到 32 GB 之间的整数。";return;}
   result=new Instance{Id=Guid.NewGuid().ToString("N"),Name=name.Text.Trim(),Version=version.Text.Trim(),Loader=loader.Text.Trim(),Entry=(string)entry.SelectedItem,Java=java.Text.Trim(),Memory=mb};
   pack.ReuseLanPlayers=lan.IsChecked==true;
   w.DialogResult=true;
  },true));
  return w.ShowDialog()==true?result:null;
 }
 static TextBox Field(System.Windows.Controls.Panel rows,string caption,string value){
  var label=new Label{Content=caption,Foreground=Sub,FontSize=13,Padding=new Thickness(0)};
  var field=new TextBox{Text=value,Height=29,VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(0,4,0,9)};
  label.Target=field;
  rows.Children.Add(label);rows.Children.Add(field);
  System.Windows.Automation.AutomationProperties.SetName(field,caption);
  return field;
 }
 async void ImportWorld(Instance target){
  string source=Source(window,true);
  if(source==null)return;
  var progress=new Progress<string>(s=>tip.Text=s);
  processing=true;import.IsEnabled=false;list.IsEnabled=false;Draw();
  try{
   var world=await Task.Run(()=>PackImport.LoadWorld(source,target,((IProgress<string>)progress).Report,w=>window.Dispatcher.Invoke(()=>ApproveWorld(w,target))));
   if(world!=null){
    Instances.SetLevel(target,world);
    tip.Text="存档已复制。下次将加载 "+world.Name;
   }else tip.Text="已取消导入";
  }catch(Exception ex){tip.Text=ex.Message;}
  finally{processing=false;list.IsEnabled=true;import.IsEnabled=true;Attempt(Draw);}
 }
}
