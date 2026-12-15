using System;
using System.IO;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
namespace Arc {
public class Checkup {
    public const string Installer="ViGEmBus_1.22.0_x64_x86_arm64.exe";
    public const string Digest="89220A7865076B342892F98865F3499FB7C4CFD673159E89D352C360FD014C6A";
    public const string Release="https://github.com/nefarius/ViGEmBus/releases/tag/v1.22.0";
    public const string Framework="https://dotnet.microsoft.com/zh-cn/download/dotnet-framework/net48";
    public const string Repair="https://support.microsoft.com/zh-cn/windows/experience/backup-recovery/use-the-system-file-checker-tool-to-repair-missing-or-corrupted-system-files";
    public const string Retirement="https://docs.nefarius.at/projects/ViGEm/End-of-Life/";
    [DllImport("kernel32.dll")]static extern void GetNativeSystemInfo(IntPtr data);
    [DllImport("xinput1_4.dll")]static extern int XInputGetState(uint i,out Bus.State s);
    public string OS="未确认系统版本",Net="未确认运行库版本",Driver="未找到驱动",Input="无法加载",Issue="";
    public bool Native,Current,Connected,Runtime,XInput,Installed;
    public bool CanXbox{get{return Native&&Connected&&XInput;}}
    public static string NetLabel(int n){return n>=533320?"4.8.1 或更高":n>=528040?"4.8":"未检测到 4.8 或更高版本";}
    public static Checkup Detect(){
        var q=new Checkup();
        IntPtr p=Marshal.AllocHGlobal(128);
        try{
            GetNativeSystemInfo(p);q.Native=Marshal.ReadInt16(p)==9;
        }finally{Marshal.FreeHGlobal(p);}
        try{
            int build=Convert.ToInt32(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion","CurrentBuildNumber",0));
            q.Current=build>=22000;
            q.OS=(q.Current?"Windows 11":build>=10240?"Windows 10":"Windows")+"  ·  "+build+(q.Native?"  ·  x64":"  ·  非 x64");
        }catch{}
        try{
            int n=Convert.ToInt32(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full","Release",0));
            q.Net=NetLabel(n);q.Runtime=n>=528040;
        }catch{}
        try{
            Bus.State s;int rc=XInputGetState(0,out s);
            if(rc==0||rc==1167){q.XInput=true;q.Input="系统接口可用";}
        }catch{}
        try{
            using(var key=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\ViGEmBus")){
                q.Installed=key!=null;
                if(key!=null)q.Driver=Convert.ToInt32(key.GetValue("Start",0))==4?"驱动服务已禁用":"已注册，连接不可用";
            }
        }catch{q.Driver="无法读取驱动信息";}
        if(q.Native){
            q.Issue=Bus.Probe();
            q.Connected=q.Issue=="";
            if(q.Connected)q.Driver="已连接";
            if(q.Connected||q.Installed)try{
                string file=Path.Combine(Environment.SystemDirectory,"drivers","ViGEmBus.sys");
                if(File.Exists(file))q.Driver+="  ·  "+FileVersionInfo.GetVersionInfo(file).FileVersion;
            }catch{}
        }
        return q;
    }
    public static bool Valid(Stream stream){
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")==Digest;
    }
    public static void Extract(string path){
        using(Stream src=Assembly.GetExecutingAssembly().GetManifestResourceStream(Installer)){
            if(src==null||!Valid(src))throw new IOException("内置安装包校验失败，请从官方发布页获取。");
            src.Position=0;
            using(var s=new FileStream(path,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
                src.CopyTo(s);s.Flush();s.Position=0;
                if(!Valid(s))throw new IOException("安装包写入不完整，请重新获取。");
            }
        }
    }
    public static void Browse(Window parent,string url){
        try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
        catch{MessageBox.Show(parent,"请在浏览器打开\n"+url,"无法打开浏览器");}
    }
    public static bool Install(Window parent){
        var confirm=MessageBox.Show(parent,"将打开随附的 ViGEmBus 1.22.0 官方安装向导。此驱动已停止维护，仅 Xbox 和混合模式需要。安装会更改系统，可能需要管理员确认或重启。\n\n请先退出使用此驱动的游戏和其他手柄软件。在 Windows 提示中核对发布者 Nefarius Software Solutions，并按向导操作。\n\n现在打开安装向导吗？","安装虚拟手柄驱动",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No);
        if(confirm!=MessageBoxResult.Yes)return false;
        try{
            string dir=Path.Combine(Path.GetTempPath(),"ArcPadSetup-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string path=Path.Combine(dir,Installer);
            Extract(path);
            using(var guard=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                if(!Valid(guard))throw new IOException("文件校验失败。");
                using(var proc=Process.Start(new ProcessStartInfo(path){WorkingDirectory=dir,UseShellExecute=true})){
                    if(proc==null)throw new IOException("未收到安装向导的启动信息。");
                    proc.EnableRaisingEvents=false;
                    int id=proc.Id;
                    System.Threading.ThreadPool.QueueUserWorkItem(delegate{
                        try{using(var job=Process.GetProcessById(id))job.WaitForExit();}catch{}
                        try{File.Delete(path);Directory.Delete(dir);}catch{}
                    });
                }
            }
            return true;
        }catch(System.ComponentModel.Win32Exception e){
            if(e.NativeErrorCode!=1223)MessageBox.Show(parent,e.Message+"\n可在官方发布页手动获取。","无法打开安装向导");
        }catch(Exception e){MessageBox.Show(parent,e.Message,"未启动安装");}
        return false;
    }
}
public partial class App {
    Checkup health;
    static Brush amber=Drawing.Paint("#A4530A");
    void Detect(){
        health=Checkup.Detect();UpdateBadge();
        if(engine.Error.Contains("ViGEm")&&health.CanXbox)engine.Error="";
    }
    void UpdateBadge(){
        bool warn=!health.CanXbox||!health.Runtime||!health.Current;
        B("health").Content=warn?"环境检测  ·  请查看":"环境检测  ✓";
        B("health").Foreground=warn?amber:blue;
        B("health").ToolTip=health.Driver;
    }
    static TextBlock Text(string text,double size,Brush color){
        return new TextBlock{Text=text,FontSize=size,Foreground=color,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
    }
    void Diagnostics(){
        if(started||engine.Active){MessageBox.Show(w,"请按 F8 停止输出后再检测。");return;}
        Detect();
        var d=new Window{Owner=w,Title="ArcPad  ·  环境检测",SizeToContent=SizeToContent.WidthAndHeight,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,FontFamily=w.FontFamily,FontSize=13,Background=Drawing.Paint("#F2F5FA"),MaxHeight=SystemParameters.WorkArea.Height-12};
        d.Resources.MergedDictionaries.Add(w.Resources);
        var view=new ScrollViewer{HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Width=584};
        d.Content=view;
        Action rebuild=null;
        rebuild=()=>{view.Content=Panel(d,()=>{Detect();Tick();rebuild();});};
        rebuild();d.ShowDialog();Tick();
    }
    FrameworkElement Panel(Window d,Action recheck){
        var q=health;
        var root=new StackPanel{Margin=new Thickness(21,17,21,19),Width=522};
        var heading=Text(q.CanXbox?"Xbox 模拟环境已就绪":"Xbox 模拟需要检查",21,dark);
        heading.FontWeight=FontWeights.Bold;root.Children.Add(heading);
        var sub=Text(q.CanXbox?"已连接驱动，检测过程未创建虚拟手柄。":"预览、键鼠映射和原生测试仍可使用，无需安装虚拟手柄驱动。",13,muted);
        sub.Margin=new Thickness(0,6,0,14);root.Children.Add(sub);
        var area=new StackPanel();
        root.Children.Add(new Border{Child=area,Background=Brushes.White,CornerRadius=new CornerRadius(12),Padding=new Thickness(15,8,15,8)});
        Action<string,string,Brush> row=(name,value,col)=>{
            var g=new Grid{MinHeight=36};g.Children.Add(Text(name,13,dark));
            var val=Text(value,13,col);val.Margin=new Thickness(158,0,0,0);val.HorizontalAlignment=HorizontalAlignment.Right;g.Children.Add(val);area.Children.Add(g);
        };
        row("操作系统",q.OS,q.Native&&q.Current?blue:amber);
        row(".NET Framework",q.Net,q.Runtime?blue:amber);
        row("XInput 1.4",q.Input,q.XInput?blue:amber);
        row("ViGEmBus",q.Driver,q.Connected?blue:amber);
        var current=Hid.Current;row("PS5 手柄",current==null?"未连接，可使用模拟预览":current.name,current==null?muted:blue);
        string hint=!q.Native?"当前版本面向 x64 电脑，请勿在其他架构上安装此驱动。":!q.Connected?(q.Installed?"驱动已注册但暂时无法连接。先重启电脑并重新检测，仍有问题再检查驱动。":"点击「安装内置驱动」，完成安装后按提示重启或点击「重新检测」。"):"驱动连接正常，无需重复安装。";
        if(!q.Connected&&q.Issue!="")hint+="  "+q.Issue;
        if(!q.XInput)hint+="\nXInput 属于系统组件，请使用微软修复指南。";
        if(!q.Runtime)hint+="\n请检查 .NET Framework 4.8 运行时。";
        if(!q.Current)hint+="\n建议在 Windows 11 x64 上使用。";
        var help=Text(hint,13,q.CanXbox&&q.Runtime?dark:amber);help.Margin=new Thickness(0,12,0,6);root.Children.Add(help);
        root.Children.Add(Text("内置 ViGEmBus 1.22.0 官方安装包。此项目已停止维护，安装前请阅读说明。打开官网需联网。",12,muted));
        WrapPanel links=new WrapPanel{Margin=new Thickness(0,10,0,6)};
        root.Children.Add(links);
        
        Action<Panel,string,Action,bool> add=(panel,label,action,primary)=>{
            var b=new Button{Content=label,Margin=new Thickness(0,3,7,3),Padding=new Thickness(11,7,11,7),Background=primary?blue:Drawing.Paint("#E1E9F6"),Foreground=primary?Brushes.White:dark};
            b.Click+=(s,e)=>action();panel.Children.Add(b);
        };
        add(links,"驱动发布页",()=>Checkup.Browse(d,Checkup.Release),false);
        add(links,"停止维护说明",()=>Checkup.Browse(d,Checkup.Retirement),false);
        add(links,".NET 下载",()=>Checkup.Browse(d,Checkup.Framework),false);
        add(links,"系统修复",()=>Checkup.Browse(d,Checkup.Repair),false);
        add(links,"许可",()=>{
            using(var r=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("ViGEmBus-LICENSE.txt")))MessageBox.Show(d,r.ReadToEnd(),"ViGEmBus  ·  BSD 3-Clause");
        },false);
        var buttons=new WrapPanel{Margin=new Thickness(0,4,0,0)};root.Children.Add(buttons);
        if(q.Native&&!q.Connected)add(buttons,q.Installed?"打开内置安装向导":"安装内置驱动",()=>{
            if(Checkup.Install(d)){help.Text="请完成安装向导，再点击「重新检测」。如果系统要求重启，请先重启。";buttons.Children[0].IsEnabled=false;}
        },true);
        add(buttons,"重新检测",recheck,q.CanXbox);
        add(buttons,"关闭",()=>d.Close(),false);
        return root;
    }
}
}
