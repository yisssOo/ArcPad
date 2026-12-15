using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Xml.Serialization;
using System.Security.Cryptography;
using System.Reflection;
using System.Threading;
using System.Diagnostics;
using Microsoft.Win32.SafeHandles;

namespace Arc {
public class Pad {
    // Face buttons, shoulder buttons, sticks, menu, directions, centre, left stick directions.
    public int bits;
    public byte lt,rt;
    public double x,y,u,v;
    public string name;
    public bool Has(int i) {return (bits & (1<<i))!=0;}
    public Pad Copy(){return (Pad)MemberwiseClone();}
    static double Axis(byte a){return (a-128)/(a<128?128.0:127.0);}
    public static Pad Parse(byte[] b,int n,bool edge) {
        if(n<10 || n>b.Length)return null;
        bool simple=b[0]==1 && (n==10 || n==78);
        bool bt=b[0]==49 && n==78;
        if(!simple && !bt && !(b[0]==1 && n==64))return null;
        int o=bt?2:1, k=o+(simple?4:7);
        Pad p=new Pad();
        p.name=(edge?"DualSense Edge":"DualSense")+((bt||simple)?"  ·  蓝牙":"  ·  USB");
        p.x=Axis(b[o]);p.y=Axis(b[o+1]);p.u=Axis(b[o+2]);p.v=Axis(b[o+3]);
        p.lt=b[o+(simple?7:4)]; p.rt=b[o+(simple?8:5)];
        int a=b[k],c=b[k+1],d=b[k+2],h=a&15;
        if(h>8)return null;
        p.bits=((a>>5)&3)|((a>>2)&4)|((a>>4)&8)|((c&3)<<4)|((c&192)<<2)|((c&48)<<6)|((d&1)<<16)|((d&2)<<16);
        if(!simple)p.bits|=(d&4)<<16;
        if(p.lt>=32 || (c&4)!=0)p.bits|=64;
        if(p.rt>=32 || (c&8)!=0)p.bits|=128;
        if(h==0||h==1||h==7)p.bits|=4096;
        if(h>=3&&h<=5)p.bits|=8192;
        if(h>=5&&h<=7)p.bits|=16384;
        if(h>=1&&h<=3)p.bits|=32768;
        return p;
    }
    public static void Zone(ref double a,ref double b,double z){
        double r=Math.Sqrt(a*a+b*b);
        if(r<=z){a=b=0;return;}
        double s=(Math.Min(1,r)-z)/((1-z)*r);
        a*=s;b*=s;
    }
    public Pad Filter(Profile f) {
        Pad p=Copy();
        if(f.Swap){p.x=u;p.y=v;p.u=x;p.v=y;}
        if(f.Invert)p.v=-p.v;
        Zone(ref p.x,ref p.y,f.Zone/100.0);Zone(ref p.u,ref p.v,f.Zone/100.0);
        if(p.y<-.32)p.bits|=1<<19;
        if(p.y>.32)p.bits|=1<<20;
        if(p.x<-.32)p.bits|=1<<21;
        if(p.x>.32)p.bits|=1<<22;
        return p;
    }
}
[StructLayout(LayoutKind.Sequential,Pack=1)]
public struct Report {
    public ushort buttons;
    public byte lt,rt;
    public short x,y,u,v;
    public static Report From(Pad p,Profile f){
        Report r=new Report();
        for(int i=0;i<19;i++){
            int dst=f.Xbox[i];
            if(dst==0)continue;
            byte t=i==6?p.lt:i==7?p.rt:(byte)(p.Has(i)?255:0);
            if(dst==7)r.lt=Math.Max(r.lt,t);
            else if(dst==8)r.rt=Math.Max(r.rt,t);
            else if(p.Has(i))r.buttons|=Profile.Masks[dst];
        }
        r.x=(short)Math.Round(p.x*32767);r.y=(short)Math.Round(-p.y*32767);
        r.u=(short)Math.Round(p.u*32767);r.v=(short)Math.Round(-p.v*32767);
        return r;
    }
}
public class Profile {
    public static readonly string[] Labels={"×","○","□","△","L1","R1","L2","R2","L3","R3","创建","选项","↑","↓","←","→","PS","触控板","静音","左杆 ↑","左杆 ↓","左杆 ←","左杆 →"};
    public static readonly string[] XB={"无","A","B","X","Y","LB","RB","LT","RT","LS","RS","Back","Start","↑","↓","←","→","Guide"};
    public static readonly ushort[] Masks={0,4096,8192,16384,32768,256,512,0,0,64,128,32,16,1,2,4,8,1024};
    public static readonly string[] KB=MakeKeys();
    static string[] MakeKeys(){
        List<string> s=new List<string>(new[]{"无","鼠标左键","鼠标右键","鼠标中键","空格","Shift","Ctrl","Tab","Esc","Enter","退格","↑","↓","←","→"});
        for(char c='A';c<='Z';c++)s.Add(c.ToString());
        for(char c='0';c<='9';c++)s.Add(c.ToString());
        for(int i=1;i<=12;i++)if(i!=8)s.Add("F"+i);
        return s.ToArray();
    }
    public string Name="默认方案",Game="";
    public int Zone=12,Speed=10;
    public bool Invert,Swap;
    public int[] Xbox=new int[]{1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,0,0};
    public int[] Keys=DefaultKeys(), Extra=new int[23];
    static int[] DefaultKeys(){
        string[] s={"空格","Ctrl","R","E","Q","F","鼠标右键","鼠标左键","Shift","V","Tab","Esc","1","2","3","4","无","M","无","W","S","A","D"};
        return Array.ConvertAll(s,t=>Array.IndexOf(KB,t));
    }
    public Profile Clone(){
        Profile p=(Profile)MemberwiseClone();
        p.Xbox=(int[])Xbox.Clone();p.Keys=(int[])Keys.Clone();p.Extra=(int[])Extra.Clone();return p;
    }
    static bool Valid(int[] a,int n,int lim){return a!=null&&a.Length==n&&Array.TrueForAll(a,x=>x>=0&&x<lim);}
    public bool Good(){return !String.IsNullOrWhiteSpace(Name)&&Zone>=0&&Zone<=40&&Speed>=1&&Speed<=30&&Valid(Xbox,19,XB.Length)&&Valid(Keys,23,KB.Length)&&Valid(Extra,23,KB.Length);}
}
public class Settings {
    public List<Profile> Profiles=new List<Profile>();
    public int Selected,Mode;
    public static string FileName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ArcPad","Profiles.xml");
    public static bool LoadError;
    public static Settings Load(){
        try{
            if(File.Exists(FileName)){
                using(var s=File.OpenRead(FileName)){
                    var q=(Settings)new XmlSerializer(typeof(Settings)).Deserialize(s);
                    if(q.Profiles.Count>0&&q.Profiles.TrueForAll(p=>p!=null&&p.Good())&&q.Selected>=0&&q.Selected<q.Profiles.Count&&q.Mode>=0&&q.Mode<4)return q;
                    throw new InvalidDataException();
                }
            }
        }catch{LoadError=true;}
        Settings d=new Settings();d.Profiles.Add(new Profile());return d;
    }
    public void Save(){
        Directory.CreateDirectory(Path.GetDirectoryName(FileName));
        using(var s=File.Create(FileName+".tmp"))new XmlSerializer(typeof(Settings)).Serialize(s,this);
        if(File.Exists(FileName))File.Replace(FileName+".tmp",FileName,LoadError?FileName+".bak":null);
        else File.Move(FileName+".tmp",FileName);
        LoadError=false;
    }
}
public static class Hid {
    [StructLayout(LayoutKind.Sequential)]struct Iface {public int size;public Guid id;public int flags;public IntPtr reserved;}
    [StructLayout(LayoutKind.Sequential)]struct Attr {public int size;public ushort vid,pid,version;}
    [StructLayout(LayoutKind.Sequential,Size=64)]struct Caps {public ushort usage,page,input;}
    [DllImport("hid.dll")]static extern void HidD_GetHidGuid(out Guid g);
    [DllImport("hid.dll")]static extern bool HidD_GetAttributes(SafeFileHandle h,ref Attr a);
    [DllImport("hid.dll")]static extern bool HidD_GetPreparsedData(SafeFileHandle h,out IntPtr p);
    [DllImport("hid.dll")]static extern bool HidD_FreePreparsedData(IntPtr p);
    [DllImport("hid.dll")]static extern int HidP_GetCaps(IntPtr p,out Caps c);
    [DllImport("setupapi.dll",CharSet=CharSet.Unicode)]static extern IntPtr SetupDiGetClassDevs(ref Guid g,string e,IntPtr p,uint f);
    [DllImport("setupapi.dll")]static extern bool SetupDiEnumDeviceInterfaces(IntPtr d,IntPtr i,ref Guid g,int n,ref Iface f);
    [DllImport("setupapi.dll",CharSet=CharSet.Unicode)]static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr d,ref Iface f,IntPtr b,int len,out int size,IntPtr i);
    [DllImport("setupapi.dll")]static extern bool SetupDiDestroyDeviceInfoList(IntPtr d);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern SafeFileHandle CreateFile(string path,uint access,int share,IntPtr sec,int mode,int flags,IntPtr temp);
    [DllImport("kernel32.dll")]static extern bool CancelIoEx(SafeFileHandle h,IntPtr o);
    public static string[] Paths(){
        var list=new List<string>();
        Guid g;HidD_GetHidGuid(out g);
        IntPtr d=SetupDiGetClassDevs(ref g,null,IntPtr.Zero,18);
        if(d==new IntPtr(-1))throw new IOException("无法枚举 HID 设备");
        try{
            Iface f=new Iface();f.size=Marshal.SizeOf(f);
            for(int i=0;SetupDiEnumDeviceInterfaces(d,IntPtr.Zero,ref g,i,ref f);i++){
                int len;SetupDiGetDeviceInterfaceDetail(d,ref f,IntPtr.Zero,0,out len,IntPtr.Zero);
                if(len<8 || len>65536)continue;
                IntPtr b=Marshal.AllocHGlobal(len);
                try{
                    Marshal.WriteInt32(b,IntPtr.Size==8?8:6);
                    if(SetupDiGetDeviceInterfaceDetail(d,ref f,b,len,out len,IntPtr.Zero)){
                        string path=Marshal.PtrToStringUni(IntPtr.Add(b,4)).ToLowerInvariant();
                        if(path.Contains("054c")&&(path.Contains("0ce6")||path.Contains("0df2"))) list.Add(path);
                    }
                }finally{Marshal.FreeHGlobal(b);}
            }
        }finally{SetupDiDestroyDeviceInfoList(d);}
        return list.ToArray();
    }
    public static volatile Pad Current;
    public static volatile string Info="正在搜索手柄";
    public static volatile bool Exit;
    public static void ReadLoop(){
        while(!Exit){
            try{
                string[] paths=Paths();
                Info=paths.Length==0?"未连接手柄":"等待手柄数据";
                foreach(string path in paths){
                    using(var h=CreateFile(path,0x80000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero)){
                        if(h.IsInvalid){Info="手柄不可读，请检查占用";continue;}
                        Attr a=new Attr();a.size=Marshal.SizeOf(a);
                        if(!HidD_GetAttributes(h,ref a)||a.vid!=0x54c||(a.pid!=0xce6&&a.pid!=0xdf2))continue;
                        IntPtr prep;Caps c;
                        if(!HidD_GetPreparsedData(h,out prep))continue;
                        try{if(HidP_GetCaps(prep,out c)<0 || c.page!=1 || (c.usage!=5&&c.usage!=4)||c.input<10||c.input>512)continue;}
                        finally{HidD_FreePreparsedData(prep);}
                        using(var fs=new FileStream(h,FileAccess.Read,c.input,true)){
                            byte[] b=new byte[c.input];
                            int bad=0;
                            while(!Exit){
                                var read=fs.ReadAsync(b,0,b.Length);
                                if(!read.Wait(800)){Current=null;CancelIoEx(h,IntPtr.Zero);break;}
                                int n=read.Result;if(n==0)break;
                                Pad p=Pad.Parse(b,n,a.pid==0xdf2);
                                if(p!=null){Current=p;bad=0;}
                                else if(++bad>=16){Info="手柄数据格式不支持";break;}
                            }
                            Current=null;
                        }
                    }
                }
            }catch{Current=null;Info="连接中断，正在重试";}
            Thread.Sleep(1000);
        }
    }
}
}
