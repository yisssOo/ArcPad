using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Microsoft.Win32;
namespace Arc {
public partial class App {
    [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mods,uint vk);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    Window w;
    Engine engine=new Engine();
    Thread worker;
    IntPtr hwnd;
    Drawing draw;
    Settings set;
    DispatcherTimer save=new DispatcherTimer(),frame=new DispatcherTimer();
    Profile F{get{return set.Profiles[set.Selected];}}
    int M{get{return set.Mode;}}
    bool extra,busy,locked,registered,started,dirty;
    bool XboxPage{get{return M==0||M==2&&!extra;}}
    static Brush blue=Drawing.Paint("#255DF5"),red=Drawing.Paint("#CB3D52"),muted=Drawing.Paint("#647895"),mint=Drawing.Paint("#14A583"),dark=Drawing.Paint("#172644");
    T Get<T>(string name) where T:class{return w.FindName(name) as T;}
    Button B(string n){return Get<Button>(n);}
    TextBlock T(string n){return Get<TextBlock>(n);}
    ComboBox Plans{get{return Get<ComboBox>("plans");}}
    Slider Z{get{return Get<Slider>("zone");}}
    Slider S{get{return Get<Slider>("speed");}}
    CheckBox Inv{get{return Get<CheckBox>("invert");}}
    CheckBox Swap{get{return Get<CheckBox>("swap");}}
    Border[] rows=new Border[23];
    DateTime until;
    string echo="";
    public App(bool test) {
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Window.xaml"))w=(Window)XamlReader.Load(stream);
        var area=SystemParameters.WorkArea;
        double ratio=Math.Min(1,Math.Min((area.Width-12)/w.Width,(area.Height-12)/w.Height));
        w.MinHeight=Math.Min(w.MinHeight,area.Height);w.MinWidth=Math.Min(w.MinWidth,area.Width);
        w.Width*=ratio;w.Height*=ratio;
        set=test?new Settings():Settings.Load();
        if(test)set.Profiles.Add(new Profile());
        draw=new Drawing(Get<Canvas>("drawing"),engine);
        draw.Clicked=i=>{Preview(engine.Demo);};
        draw.Demo=true;
        if(!test)try{draw.Demo=Hid.Paths().Length==0;}catch{Hid.Info="暂时无法搜索设备";}
        else Hid.Info="未连接手柄";
        for(int i=0;i<4;i++){int n=i;B("m"+i).Click+=(s,e)=>{set.Mode=n;extra=false;Refresh();Changed();};}
        B("demo").Click+=(s,e)=>{draw.Release();draw.Demo=!draw.Demo;engine.Error="";Refresh();};
        B("go").Click+=(s,e)=>Toggle();
        B("health").Click+=(s,e)=>Diagnostics();
        if(!test)Detect();
        else{health=new Checkup{Native=true,Runtime=true,Current=true,XInput=true,Connected=true,Installed=true,Driver="已连接",Input="系统接口可用",OS="Windows 11  ·  26200  ·  x64",Net="4.8.1 或更高"};UpdateBadge();}
        B("layer").Click+=(s,e)=>{extra=!extra;Refresh();};
        B("guide").Click+=(s,e)=>MessageBox.Show(w,
            "没有手柄时，点击图上的按键或拖动摇杆，蓝色文字会显示输出。选择 Xbox 手柄并启动模拟，可在 Windows 游戏控制器测试页检查虚拟输入。\n\n"+
            "有手柄时，连接 USB 或蓝牙，选择使用真手柄。先启动映射，再打开游戏。游戏里的图标通常为 Xbox 的 ABXY。若出现重复输入，请关闭其他映射软件或在游戏里只选 Xbox 手柄。\n\n"+
            "键鼠模式会向当前前台窗口发送按键，左摇杆默认 WASD，右摇杆控制鼠标。切换窗口后请松开按键并让摇杆回中。混合模式额外输出你指定的键，不接管鼠标。原生测试只显示输入。\n\n"+
            "复制配置后可关联一个游戏 EXE。真手柄输出时按前台进程名切换配置。请在停止后改键。F8 停止输出，关闭窗口退出。","ArcPad  ·  使用说明");
        B("reset").Click+=(s,e)=>{
            if(MessageBox.Show(w,"将当前页的按键恢复为默认值？","重置按键",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
            Profile d=new Profile();if(XboxPage)F.Xbox=d.Xbox;else if(M==2)F.Extra=d.Extra;else F.Keys=d.Keys;
            Refresh();Changed();
        };
        B("copy").Click+=(s,e)=>CopyPlan();
        B("bind").Click+=(s,e)=>Bind();
        B("delete").Click+=(s,e)=>{
            if(set.Selected<=0)return;
            if(MessageBox.Show(w,"确认删除配置“"+F.Name+"”及其关联？","删除配置",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
            set.Profiles.RemoveAt(set.Selected);set.Selected=0;Refresh();Changed();
        };
        Plans.SelectionChanged+=(s,e)=>{if(!busy&&Plans.SelectedIndex>=0){set.Selected=Plans.SelectedIndex;Refresh();Changed();}};
        Z.ValueChanged+=(s,e)=>Tune();S.ValueChanged+=(s,e)=>Tune();Inv.Click+=(s,e)=>Tune();Swap.Click+=(s,e)=>Tune();
        save.Interval=TimeSpan.FromMilliseconds(400);save.Tick+=(s,e)=>Save();
        frame.Interval=TimeSpan.FromMilliseconds(30);frame.Tick+=(s,e)=>Tick();
        w.Deactivated+=(s,e)=>draw.Release();
        w.SourceInitialized+=(s,e)=>{
            hwnd=new WindowInteropHelper(w).Handle;
            HwndSource.FromHwnd(hwnd).AddHook(Hook);
        };
        w.Closing+=(s,e)=>{
            Stop();engine.Exit=Hid.Exit=true;
            frame.Stop();if(dirty)Save();
            if(worker!=null)worker.Join(2500);
        };
        Refresh();Tick();
        if(!test){
            if(Settings.LoadError)T("saved").Text="配置损坏，已载入默认值";
            worker=new Thread(engine.Loop){IsBackground=true};worker.Start();
            new Thread(Hid.ReadLoop){IsBackground=true}.Start();frame.Start();
        }
    }
    void CopyPlan(){
        Window dialog=new Window{Title="复制当前配置",Owner=w,WindowStartupLocation=WindowStartupLocation.CenterOwner,SizeToContent=SizeToContent.WidthAndHeight,ResizeMode=ResizeMode.NoResize,FontFamily=w.FontFamily,Background=Brushes.White};
        StackPanel stack=new StackPanel{Margin=new Thickness(22),Width=290};
        TextBox input=new TextBox{Text="方案 "+(set.Profiles.Count+1),MaxLength=12,Margin=new Thickness(0,10,0,14),Padding=new Thickness(8)};
        Button ok=new Button{Content="保存并切换",IsDefault=true,Padding=new Thickness(5)};
        stack.Children.Add(new TextBlock{Text="配置名称"});stack.Children.Add(input);stack.Children.Add(ok);dialog.Content=stack;
        ok.Click+=(s,e)=>{if(String.IsNullOrWhiteSpace(input.Text)||set.Profiles.Any(q=>q.Name==input.Text.Trim())){MessageBox.Show(dialog,"请输入不重复的名称。");return;}dialog.DialogResult=true;};
        dialog.Loaded+=(s,e)=>{input.Focus();input.SelectAll();};
        if(dialog.ShowDialog()!=true)return;
        Profile p=F.Clone();p.Name=input.Text.Trim();p.Game="";set.Profiles.Add(p);set.Selected=set.Profiles.Count-1;Refresh();Changed();
    }
    void Bind(){
        if(!String.IsNullOrEmpty(F.Game)){
            if(MessageBox.Show(w,"解除与 "+F.Game+" 的关联？","关联游戏",MessageBoxButton.YesNo)==MessageBoxResult.Yes){F.Game="";Refresh();Changed();}
            return;
        }
        var dlg=new OpenFileDialog{Filter="游戏程序 (*.exe)|*.exe",Title="选择游戏实际运行的 EXE 文件"};
        if(dlg.ShowDialog(w)!=true)return;
        string name=Path.GetFileName(dlg.FileName);
        if(set.Profiles.Any(q=>String.Equals(q.Game,name,StringComparison.OrdinalIgnoreCase))){MessageBox.Show(w,"已有配置关联了这个程序，请先解除关联。");return;}
        F.Game=name;Refresh();Changed();
    }
    void Changed(){
        if(busy)return;
        dirty=true;T("saved").Text="保存中…";save.Stop();save.Start();
    }
    void Save(){
        save.Stop();try{set.Save();dirty=false;T("saved").Text="已自动保存";}catch{T("saved").Text="保存失败";T("saved").ToolTip=Settings.FileName;}
    }
    void Tune(){
        if(busy)return;
        F.Zone=(int)Z.Value;F.Speed=(int)S.Value;F.Swap=Swap.IsChecked==true;F.Invert=Inv.IsChecked==true;
        Values();Changed();
    }
    void Values(){T("zoneText").Text=F.Zone+" %";T("speedText").Text=F.Speed.ToString();}
    void Refresh(){
        busy=true;until=DateTime.MinValue;
        for(int i=0;i<4;i++){
            Button b=B("m"+i);b.Background=M==i?blue:Brushes.Transparent;b.Foreground=M==i?Brushes.White:muted;
        }
        Plans.ItemsSource=set.Profiles.Select(f=>f.Name).ToArray();Plans.SelectedIndex=set.Selected;
        B("delete").IsEnabled=set.Selected>0;B("bind").Content=String.IsNullOrEmpty(F.Game)?"关联游戏":"解除关联";B("bind").ToolTip=F.Game;
        T("padTitle").Text=draw.Demo?"模拟手柄":"实时输入";
        B("demo").Content=draw.Demo?"使用真手柄":"使用模拟手柄";
        B("layer").Visibility=M==2?Visibility.Visible:Visibility.Collapsed;
        B("layer").Content=extra?"切换到 Xbox":"设置附加键";
        B("reset").Visibility=M==3?Visibility.Collapsed:Visibility.Visible;
        T("mapTitle").Text=M==3?"输入检测":XboxPage?"Xbox 按键映射":M==2?"附加键映射":"键鼠映射";
        T("description").Text=M==3?"只读取按键和摇杆，不创建虚拟手柄。":XboxPage?"左侧是 PS5 按键，右侧是游戏收到的 Xbox 按键。":M==2?"保留 Xbox 输出，按需为同一按键增加键鼠操作。":"左摇杆默认控制 WASD，右摇杆控制鼠标。";
        Z.Value=F.Zone;S.Value=F.Speed;Swap.IsChecked=F.Swap;Inv.IsChecked=F.Invert;S.IsEnabled=M==1;Values();
        var list=Get<UniformGrid>("fields");list.Children.Clear();Array.Clear(rows,0,rows.Length);
        int[] a=XboxPage?F.Xbox:M==2?F.Extra:F.Keys;
        int count=M==3?19:a.Length;
        list.Rows=count==19?10:12;
        for(int i=0;i<count;i++){
            int id=i;
            Grid g=new Grid();
            g.Children.Add(new TextBlock{Text=Profile.Labels[i],Margin=new Thickness(7,0,0,0),FontWeight=FontWeights.DemiBold,FontSize=(i<4?17:13),VerticalAlignment=VerticalAlignment.Center});
            if(M==3){
                g.Children.Add(new TextBlock{Text="松开",Foreground=muted,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,0,15,0)});
            }else{
                ComboBox cb=new ComboBox{ItemsSource=XboxPage?Profile.XB:Profile.KB,SelectedIndex=a[i],Margin=new Thickness(68,0,0,0)};
                cb.SelectionChanged+=(s,e)=>{if(!busy&&cb.SelectedIndex>=0){a[id]=cb.SelectedIndex;Changed();until=DateTime.MinValue;}};
                g.Children.Add(cb);
            }
            rows[i]=new Border{CornerRadius=new CornerRadius(6),Margin=new Thickness(6,2,6,2),Child=g};
            list.Children.Add(rows[i]);
        }
        busy=false;Tick();
    }
    IntPtr Hook(IntPtr ptr,int msg,IntPtr wp,IntPtr lp,ref bool handled){
        if(msg==0x312&&wp.ToInt32()==44){Stop();handled=true;}
        if(msg==0x218&&wp.ToInt32()==4)Stop();
        return IntPtr.Zero;
    }
    void Stop(){
        engine.Request=null;started=false;
        if(registered){UnregisterHotKey(hwnd,44);registered=false;}
    }
    void Toggle(){
        if(started||engine.Active){Stop();return;}
        if((M==0||M==2)&&!health.CanXbox){Diagnostics();return;}
        if(M==3||(draw.Demo&&M!=0)||(!draw.Demo&&Hid.Current==null))return;
        if(!RegisterHotKey(hwnd,44,0x4000,0x77)){MessageBox.Show(w,"F8 已被其他程序占用。请先释放该快捷键再启动。");return;}
        registered=started=true;engine.Error="";
        engine.Request=new Session{Mode=M,Demo=draw.Demo,Mapping=F,All=set.Profiles.ToArray()};
        Tick();
    }
    string Destination(Profile f,int i){
        if(M==3)return "按下";
        string x=i<19?Profile.XB[f.Xbox[i]]:"无";
        if(M==0)return x;
        if(M==1)return Profile.KB[f.Keys[i]];
        string k=Profile.KB[f.Extra[i]];
        return k=="无"?x:x=="无"?k:x+" + "+k;
    }
    void Preview(Pad raw){
        Profile f=engine.Live??F;
        Pad p=M==3?raw:raw.Filter(f);
        var words=new List<string>();
        for(int i=0;i<23;i++){
            if(rows[i]!=null){
                rows[i].Background=p.Has(i)?highlight:Brushes.Transparent;
                if(M==3)((TextBlock)((Grid)rows[i].Child).Children[1]).Text=p.Has(i)?"按下":"松开";
            }
            if(p.Has(i)&&(i<19||M==1||(M==2&&f.Extra[i]!=0)))words.Add(Profile.Labels[i]+"  →  "+Destination(f,i));
        }
        if((p.x!=0||p.y!=0)&&M!=1)words.Add(String.Format("左杆  {0:+0;-0;0} / {1:+0;-0;0}",p.x*100,p.y*100));
        if(p.u!=0||p.v!=0)words.Add(String.Format((M==1?"鼠标":"右杆")+"  {0:+0;-0;0} / {1:+0;-0;0}",p.u*100,p.v*100));
        if(words.Count>0){echo=String.Join("     ",words);until=DateTime.Now.AddMilliseconds(1200);}
        T("signal").Text=until>DateTime.Now?echo:draw.Demo?"点击按键或拖动摇杆，查看输出":"等待输入  ·  按下按键查看映射结果";
    }
    static Brush highlight=Drawing.Paint("#BCEFE5");
    void Tick(){
        if(started&&engine.Request==null)Stop();
        bool run=engine.Active||started;
        if(run!=locked){
            locked=run;
            foreach(string name in new[]{"modes","profiles","fields","tuning","layer","reset","demo"})Get<UIElement>(name).IsEnabled=!run;
        }
        Pad real=Hid.Current;
        T("device").Text=real==null?Hid.Info:real.name;
        Get<System.Windows.Shapes.Ellipse>("dot").Fill=real!=null?mint:muted;
        Pad p=draw.Demo?engine.Demo:real??new Pad();draw.Show(p);Preview(p);
        bool need=!run&&(M==0||M==2)&&!health.CanXbox;
        B("health").IsEnabled=!run;
        B("go").IsEnabled=run||need||M!=3&&(draw.Demo?M==0:real!=null);
        B("go").Background=run?red:blue;
        B("go").Content=need?"检查环境与驱动":run?"停止输出    F8":M==3?"仅检测输入":draw.Demo?(M==0?"启动 Xbox 模拟":"仅预览映射"):"启动映射";
        string error=engine.Error;
        T("state").Foreground=need?amber:error!=""?red:dark;
        T("state").Text=need?(health.Connected?"请检查 Xbox 运行环境":"ViGEmBus  ·  "+health.Driver):error!=""?error:run?(engine.Status==""?"准备中":engine.Status)+"   ·   "+(engine.Live??F).Name:
            M==3?"原生测试  ·  不发送输入":draw.Demo?"预览中  ·  未向游戏发送输入":real==null?"等待 DualSense 连接":"手柄已就绪";
        string readback=engine.Feedback;
        T("note").Text=need?"点击右侧按钮查看原因或安装内置驱动。预览和键鼠模式仍可用。":run?(readback!=""?readback+(M==2?"    ·    键鼠跟随前台窗口":""):M==0?"按 F8 随时停止输出。":"键鼠操作会发送到前台窗口。"):
        error!=""?"已停止。请检查驱动、设备连接或窗口权限后重试。":
        draw.Demo?(real!=null?"已检测到真手柄。请点击上方「使用真手柄」切换输入来源。":M==0?"启动后，点击图上的按键会向 Windows 发送虚拟 Xbox 输入。":"模拟手柄仅可预览此模式，连接真手柄后可使用。"):
        real==null?"请用 USB 数据线或蓝牙连接，或切换到模拟手柄。":
        !String.IsNullOrEmpty(F.Game)?"已关联 "+F.Game+"，前台运行时自动选用此配置。":
        M==3?"可直接在支持 DualSense 的游戏中使用原生输入。":"建议先启动映射，再打开游戏。";
    }
    public void Render(string file){
        w.Width=1050;w.Height=785;
        var content=(FrameworkElement)w.Content;
        content.Measure(new Size(1030,736));content.Arrange(new Rect(0,0,1030,736));content.UpdateLayout();
        var bmp=new RenderTargetBitmap(1030,736,96,96,PixelFormats.Pbgra32);bmp.Render(content);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));using(var stream=File.Create(file))png.Save(stream);
    }
    public void UiTest(string dir){
        var box=(ComboBox)((Grid)rows[0].Child).Children[1];
        box.SelectedIndex=2;engine.Demo=new Pad{bits=1};Tick();
        if(F.Xbox[0]!=2||!T("signal").Text.Contains("B"))throw new Exception("UI Xbox remap");
        box.SelectedIndex=1;engine.Demo=new Pad();Refresh();save.Stop();T("saved").Text="更改自动保存";Render(Path.Combine(dir,"home.png"));
        for(int i=1;i<4;i++){
            set.Mode=i;Refresh();if(i==2){extra=true;Refresh();}
            engine.Demo=new Pad{bits=1};Tick();Render(Path.Combine(dir,"mode"+i+".png"));
            if(!T("signal").Text.Contains(i==1?"空格":i==2?"A":"按下"))throw new Exception("mode "+i);
        }
        set.Mode=0;health.Connected=health.Installed=false;health.Driver="未找到驱动";UpdateBadge();Refresh();
        if(!B("go").Content.ToString().Contains("检查环境"))throw new Exception("driver missing path");
        Render(Path.Combine(dir,"missing.png"));
        var panel=new Border{Background=Drawing.Paint("#F2F5FA"),Child=Panel(null,()=>{})};panel.Resources.MergedDictionaries.Add(w.Resources);panel.Measure(new Size(564,640));panel.Arrange(new Rect(0,0,564,640));panel.UpdateLayout();
        var bmp=new RenderTargetBitmap(564,472,96,96,PixelFormats.Pbgra32);bmp.Render(panel);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));using(var stream=File.Create(Path.Combine(dir,"diagnose.png")))png.Save(stream);
        set.Mode=1;Refresh();if(B("go").Content.ToString().Contains("检查环境"))throw new Exception("non-Xbox disabled");
        if(Checkup.NetLabel(528040)!="4.8"||Checkup.NetLabel(533320)=="4.8"||Checkup.NetLabel(0)=="4.8")throw new Exception("framework check");
    }
    [STAThread]public static int Main(string[] args){
        bool test=args.Length==2&&args[0]=="--render";
        if(args.Length==1&&args[0]=="--check"){
            try{
                var q=Checkup.Detect();
                using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(Checkup.Installer))
                    if(stream==null||!Checkup.Valid(stream))return 5;
                using(var bad=new MemoryStream(new byte[8]))if(Checkup.Valid(bad))return 6;
                if(!q.Runtime||!q.Current||!q.Native)return 2;
                if(!q.XInput)return 3;
                return q.Connected?0:4;
            }finally{Bus.Finish();}
        }
        try{
            using(var mutex=new Mutex(false,"Local\\ArcPad-PS5-v1")){
                try{if(!test&&!mutex.WaitOne(0)){MessageBox.Show("已有一个 ArcPad 正在运行。");return 0;}}catch(AbandonedMutexException){}
                var app=new Application();var ui=new App(test);
                if(test)ui.UiTest(args[1]);else {app.Run(ui.w);mutex.ReleaseMutex();}
            }return 0;
        }catch(Exception e){
            string msg=e.ToString();if(test)File.WriteAllText(Path.Combine(args[1],"error.txt"),msg);else MessageBox.Show(msg,"ArcPad 启动错误");return 1;
        }
    }
}
}
