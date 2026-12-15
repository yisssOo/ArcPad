using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
namespace Arc {
public sealed class Bus:IDisposable {
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr LoadLibraryEx(string f,IntPtr p,int flags);
    [DllImport("kernel32.dll",CharSet=CharSet.Ansi,ExactSpelling=true)]static extern IntPtr GetProcAddress(IntPtr module,string name);
    [DllImport("kernel32.dll")]static extern bool FreeLibrary(IntPtr module);
    delegate IntPtr Alloc();
    delegate uint Connect(IntPtr c);
    delegate void Release(IntPtr h);
    delegate uint Target(IntPtr c,IntPtr t);
    delegate uint Update(IntPtr c,IntPtr t,Report r);
    delegate uint Index(IntPtr c,IntPtr t,out uint index);
    static Index getIndex;
    [StructLayout(LayoutKind.Sequential)]public struct State{public uint packet;public Report data;}
    [DllImport("xinput1_4.dll")]static extern int XInputGetState(uint index,out State s);
    int slot=-1;
    public int Read(out Report result){
        result=new Report();
        if(slot<0){
            uint i;
            if(getIndex(client,pad,out i)!=0x20000000||i>3)return -1;
            slot=(int)i;
        }
        State s;
        if(XInputGetState((uint)slot,out s)!=0){slot=-1;return -1;}
        result=s.data;return slot;
    }
    static Alloc alloc,xalloc;
    static Release free,disconnect,xfree;
    static Connect connect;
    static Target add,remove;
    static Update update;
    static IntPtr lib;
    static string temp;
    IntPtr client,pad;
    bool linked,added;
    static T Fn<T>(string name) where T:class{
        return (T)(object)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib,"vigem_"+name),typeof(T));
    }
    static void Init(){
        if(lib!=IntPtr.Zero)return;
        temp=Path.Combine(Path.GetTempPath(),"ArcPad-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        string file=Path.Combine(temp,"ViGEmClient.dll");
        using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream("ViGEmClient.dll"))
        using(var dest=new FileStream(file,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.Read)){
            src.CopyTo(dest);dest.Position=0;
            using(var sha=SHA256.Create())
                if(BitConverter.ToString(sha.ComputeHash(dest)).Replace("-","")!="00303F99E1968D523FBD08A7C691D60D145B7335059EC593947841D124C10875")throw new IOException("客户端校验失败");
        }
        lib=LoadLibraryEx(file,IntPtr.Zero,0x800);
        if(lib==IntPtr.Zero)throw new IOException("无法加载虚拟手柄组件");
        getIndex=Fn<Index>("target_x360_get_user_index");alloc=Fn<Alloc>("alloc");free=Fn<Release>("free");connect=Fn<Connect>("connect");disconnect=Fn<Release>("disconnect");
        xalloc=Fn<Alloc>("target_x360_alloc");xfree=Fn<Release>("target_free");
        add=Fn<Target>("target_add");remove=Fn<Target>("target_remove");update=Fn<Update>("target_x360_update");
    }
    static readonly object probeGuard=new object();
    public static string Probe(){
        lock(probeGuard){
            IntPtr h=IntPtr.Zero;
            try{
                Init();h=alloc();
                if(h==IntPtr.Zero)return "无法分配客户端";
                uint result=connect(h);
                if(result!=0x20000000)return "连接失败  "+result.ToString("X8");
                disconnect(h);return "";
            }catch(Exception e){return e.Message;}
            finally{if(h!=IntPtr.Zero)free(h);}
        }
    }
    public static void Finish(){lock(probeGuard)CloseLibrary();}
    static void CloseLibrary(){
        if(lib!=IntPtr.Zero){FreeLibrary(lib);lib=IntPtr.Zero;}
        if(temp!=null)try{File.Delete(Path.Combine(temp,"ViGEmClient.dll"));Directory.Delete(temp);}catch{}
    }
    static void Check(uint status,string msg){if(status!=0x20000000)throw new IOException(msg+" ("+status.ToString("X8")+")");}
    public Bus(){
        Init();
        try{
            client=alloc();
            if(client==IntPtr.Zero)throw new IOException("无法分配虚拟手柄客户端");
            Check(connect(client),"无法连接 ViGEmBus");linked=true;
            pad=xalloc();
            if(pad==IntPtr.Zero)throw new IOException("无法分配 Xbox 手柄");
            Check(add(client,pad),"创建 Xbox 手柄失败");added=true;
            // Force the first centred report past the driver's identical-packet filter.
            Send(new Report{x=1});Thread.Sleep(8);Send(new Report());
        }catch{Dispose();throw;}
    }
    public void Send(Report r){Check(update(client,pad,r),"Xbox 输出失败");}
    public void Dispose(){
        if(added){update(client,pad,new Report());remove(client,pad);added=false;}
        if(pad!=IntPtr.Zero){xfree(pad);pad=IntPtr.Zero;}
        if(linked){disconnect(client);linked=false;}
        if(client!=IntPtr.Zero){free(client);client=IntPtr.Zero;}
    }
}
public class Keyboard {
    [StructLayout(LayoutKind.Sequential)]public struct Input {
        public uint type,padding;
        public int x,y,data,flags,time;
        public UIntPtr extra;
    }
    [DllImport("user32.dll")]static extern uint SendInput(uint count,Input[] items,int size);
    [DllImport("user32.dll")]static extern uint MapVirtualKey(uint vk,uint type);
    public static Input Key(int k,bool down){
        Input e=new Input();
        if(k<=3){
            e.flags=(down?2:4)<<((k-1)*2);return e;
        }
        string s=Profile.KB[k];
        int[] special={0,0,0,0,32,160,162,9,27,13,8,38,40,37,39};
        uint vk=(uint)(k<special.Length?special[k]:s.Length==1?s[0]:111+Int32.Parse(s.Substring(1)));
        int scan=(int)MapVirtualKey(vk,4);
        e.type=1;e.x=(scan&255)<<16;e.y=8|(down?0:2)|((scan&0xff00)==0xe000?1:0);return e;
    }
    // INPUT on Win64: mouse and keyboard share offset 8; scan code occupies bytes 10 and 11.
    public Func<Input[],bool> Emit=items=>SendInput((uint)items.Length,items,Marshal.SizeOf(typeof(Input)))==items.Length;
    HashSet<int> held=new HashSet<int>();
    double dx,dy;
    public void Send(Pad p,Profile f,bool mixed,double dt){
        HashSet<int> next=new HashSet<int>();
        List<Input> events=new List<Input>();
        int[] map=mixed?f.Extra:f.Keys;
        for(int i=0;i<map.Length;i++)if(map[i]!=0&&p.Has(i))next.Add(map[i]);
        foreach(int k in held)if(!next.Contains(k))events.Add(Key(k,false));
        foreach(int k in next)if(!held.Contains(k))events.Add(Key(k,true));
        if(!mixed){
            double scale=dt*f.Speed*110*Math.Sqrt(p.u*p.u+p.v*p.v);
            dx+=p.u*scale;dy+=p.v*scale;
            int x=(int)dx,y=(int)dy;
            dx-=x;dy-=y;
            if(x!=0||y!=0)events.Add(new Input{x=x,y=y,flags=1});
        }
        if(events.Count!=0 && !Emit(events.ToArray())){
            held.UnionWith(next);Clear();throw new IOException("键鼠输出受限，请检查窗口权限");
        }
        held=next;
    }
    public void Clear(){
        dx=dy=0;
        if(held.Count==0)return;
        List<Input> events=new List<Input>();foreach(int k in held)events.Add(Key(k,false));
        if(Emit(events.ToArray()))held.Clear();
    }
}
public class Session {
    public int Mode;
    public bool Demo;
    public Profile Mapping;
    public Profile[] All;
}
public class Engine {
    [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("winmm.dll")]static extern uint timeBeginPeriod(uint ms);
    [DllImport("winmm.dll")]static extern uint timeEndPeriod(uint ms);
    public volatile Session Request;
    public volatile Pad Demo=new Pad();
    public volatile bool Exit,Active;
    public volatile string Status="",Error="";
    public volatile Profile Live;
    public volatile string Feedback="";
    static string Monitor(Bus b){
        Report r;
        int slot=b.Read(out r);
        if(slot<0)return "等待 XInput 识别";
        string prefix="Windows 实测   ·   XInput "+(slot+1)+"   ·   ";
        List<string> a=new List<string>();
        for(int i=1;i<=16;i++)if((r.buttons&Profile.Masks[i])!=0)a.Add(Profile.XB[i]);
        if(r.lt!=0)a.Add("LT "+r.lt);if(r.rt!=0)a.Add("RT "+r.rt);
        if(r.x!=0||r.y!=0)a.Add("L ("+r.x+", "+r.y+")");
        if(r.u!=0||r.v!=0)a.Add("R ("+r.u+", "+r.v+")");
        return prefix+(a.Count==0?"已连接":String.Join("   ",a));
    }
    readonly int own=Process.GetCurrentProcess().Id;
    public void Loop(){
        Keyboard kb=new Keyboard();
        while(!Exit){
            Session s=Request;
            if(s==null){Thread.Sleep(25);continue;}
            Bus bus=null;
            bool timer=false;
            Active=true;Status="正在连接";
            try{
                if(s.Mode==0||s.Mode==2)bus=new Bus();
                timer=timeBeginPeriod(1)==0;
                Stopwatch clock=Stopwatch.StartNew();
                double last=0,nextRead=.15;
                int pid=-1;
                bool neutral=false;
                Profile f=s.Mapping;
                while(!Exit && Request==s){
                    Pad raw=s.Demo?Demo:Hid.Current;
                    if(raw==null)throw new IOException("手柄已断开，输出已停止");
                    int now;GetWindowThreadProcessId(GetForegroundWindow(),out now);
                    if(now!=pid){
                        kb.Clear();neutral=false;pid=now;
                        if(now!=own){
                            f=s.Mapping;
                            if(!s.Demo && now>0)try{
                                using(Process proc=Process.GetProcessById(now)){
                                    string game=proc.ProcessName+".exe";
                                    foreach(var item in s.All)if(String.Equals(item.Game,game,StringComparison.OrdinalIgnoreCase)){f=item;break;}
                                }
                            }catch{}
                        }
                        Live=f;
                    }
                    Pad p=raw.Filter(f);
                    if(bus!=null)bus.Send(Report.From(p,f));
                    double t=clock.Elapsed.TotalSeconds;
                    if(bus!=null&&t>=nextRead){
                        // A quick reconnect can deliver the startup packet after a centred state.
                        if(t<3 && p.bits==0 && p.x==0 && p.y==0 && p.u==0 && p.v==0 && p.lt==0 && p.rt==0){
                            Report got;
                            if(bus.Read(out got)>=0 && (got.x!=0||got.y!=0||got.u!=0||got.v!=0)){
                                bus.Send(new Report{x=1});Thread.Sleep(4);bus.Send(new Report());
                            }
                        }
                        Feedback=Monitor(bus);nextRead=t+.03;
                    }
                    if(s.Mode!=0){
                        if(pid==own||pid<=0)Status="切到游戏窗口后启用键鼠";
                        else{
                            if(!neutral && p.bits==0&&p.u==0&&p.v==0&&p.x==0&&p.y==0)neutral=true;
                            if(neutral){
                                kb.Send(p,f,s.Mode==2,Math.Min(.025,t-last));Status="输出中";
                            }else Status="请松开按键并让摇杆回中";
                        }
                    }else Status=s.Demo?"模拟手柄正在输出":"Xbox 输出中";
                    last=t;
                    Thread.Sleep(4);
                }
            }catch(Exception e){Error=e.Message;Request=null;}
            finally{
                kb.Clear();if(bus!=null)bus.Dispose();
                if(timer)timeEndPeriod(1);
                Live=null;Feedback="";Status="";Active=false;
            }
        }
        kb.Clear();Bus.Finish();
    }
}
}
