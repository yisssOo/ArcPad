using System;
using System.Threading;
using System.IO;
using System.Runtime.InteropServices;
using System.Collections.Generic;
namespace Arc {
class Tests {
    [StructLayout(LayoutKind.Sequential)]struct XState {public uint id;public Report report;}
    [DllImport("xinput1_4.dll")]static extern int XInputGetState(uint index,out XState s);
    static int Slots(){
        int mask=0;for(int i=0;i<4;i++){XState s;if(XInputGetState((uint)i,out s)==0)mask|=1<<i;}return mask;
    }
    static void Test(bool value,string msg){if(!value)throw new Exception(msg);Console.WriteLine("OK  "+msg);}
    public static void Main(string[] args){try{Run(args);}catch(Exception ex){Console.WriteLine(ex.Message);Environment.ExitCode=1;}} static void Run(string[] args){
        Test(Marshal.SizeOf(typeof(Report))==12&&Marshal.SizeOf(typeof(Keyboard.Input))==40,"native struct layout");
        Profile f=new Profile();
        foreach(int len in new[]{10,64,78,79}){
            bool bt=len==79, simple=len==10||len==78;
            byte[] b=new byte[Math.Min(len,78)];b[0]=(byte)(bt?49:1);
            int o=bt?2:1,k=o+(simple?4:7);
            b[o]=255;b[o+1]=0;b[o+2]=b[o+3]=128;
            b[k]=33;b[k+1]=16;b[k+2]=2;
            b[o+(simple?7:4)]=123;
            Pad p=Pad.Parse(b,b.Length,false);
            Report r=Report.From(p.Filter(f),f);
            Test(p.Has(0)&&p.Has(10)&&p.Has(12)&&p.Has(15)&&p.Has(17)&&r.buttons==0x1029&&r.lt==123&&r.x>23000&&r.y>23000,"packet "+len+" "+p.name);
        }
        byte[] a=new byte[64];a[0]=1;a[8]=8;for(int i=1;i<5;i++)a[i]=128;
        Test(Pad.Parse(a,64,false).bits==0&&Pad.Parse(a,5,false)==null,"neutral and malformed packets");
        for(int i=0;i<19;i++){
            int[] pos={8,8,8,8,9,9,9,9,9,9,9,9,8,8,8,8,10,10,10};
            int[] val={32,64,16,128,1,2,4,8,64,128,16,32,0,4,6,2,1,2,4};
            byte[] b=(byte[])a.Clone();b[pos[i]]=(byte)(val[i]+(i<4?8:0));
            if(Pad.Parse(b,64,false).bits!=(1<<i))throw new Exception("bit "+i);
        }
        Test(true,"all 19 buttons");
        f.Xbox[0]=2;f.Xbox[1]=2;
        Test(Report.From(new Pad{bits=3},f).buttons==8192,"Xbox remap and shared destination");
        f.Xbox[0]=7;Test(Report.From(new Pad{bits=1,lt=80},f).lt==255,"analog / digital trigger merge");
        Test(new Pad{x=.08}.Filter(f).x==0,"deadzone");
        f.Invert=f.Swap=true;Test(new Pad{x=0,y=1}.Filter(f).v==-1,"swap and invert");
        Keyboard kb=new Keyboard();
        var entries=new List<Keyboard.Input>();
        kb.Emit=ev=>{entries.AddRange(ev);return true;};
        f.Keys[1]=f.Keys[0];kb.Send(new Pad{bits=3},f,false,0);kb.Send(new Pad{bits=2},f,false,0);kb.Clear();
        Test(entries.Count==2&&entries[0].x==0x390000&&entries[1].y==10,"shared key release, scancodes");
        entries.Clear();kb.Send(new Pad{bits=128,u=-1},f,false,.01);kb.Clear();
        Test(entries.Count==3&&entries[0].flags==2&&entries[1].x==-11&&entries[2].flags==4,"mouse move and release (mock)");
        Settings.FileName=Path.GetFullPath("test.xml");var config=new Settings();config.Profiles.Add(f);config.Save();
        Test(Settings.Load().Profiles[0].Xbox[0]==7,"settings round trip");
        Console.WriteLine("DualSense interfaces: "+Hid.Paths().Length);
        if(args.Length==0)return;
        int before=Slots();Console.WriteLine("Before "+before);
        try{
            using(var bus=new Bus()){
                bus.Send(new Report());Thread.Sleep(650);
                int after=Slots();Console.WriteLine("Attached "+after);
                Test((after&~before)!=0,"new XInput slot with neutral state");
                Report r;
                int slot=bus.Read(out r);
                Test(slot>=0&&((1<<slot)&before)==0&&r.buttons==0&&r.x==0&&r.y==0&&r.u==0&&r.v==0,"XInput slot readback at exact center");
                var state=new Pad{x=.13,y=-.14,lt=7};
                var mapped=Report.From(state.Filter(new Profile()),new Profile());
                bus.Send(mapped);
                Thread.Sleep(80);
                bus.Read(out r);
                Console.WriteLine("Expected "+mapped.x+","+mapped.y+" received "+r.x+","+r.y+" LT="+r.lt);
                Test(r.x==mapped.x&&r.y==mapped.y&&r.lt==7&&r.buttons==0,"analog readback");
                bus.Send(new Report());
            }
            Thread.Sleep(550);Test(Slots()==before,"XInput removal");
            Engine e=new Engine();
            e.Request=new Session{Mode=0,Demo=true,Mapping=new Profile(),All=new Profile[0]};
            var t=new Thread(e.Loop){IsBackground=true};
            try{
                t.Start();Thread.Sleep(900);
                Console.WriteLine(e.Feedback+" "+e.Error);
                if(!e.Feedback.Contains("已连接")){Thread.Sleep(1100);Console.WriteLine(e.Feedback+" "+e.Error);}
                Test(e.Feedback.Contains("XInput")&&e.Feedback.Contains("已连接"),"live feedback");
                e.Request=null;Thread.Sleep(600);
                Test(Slots()==before&&!e.Active,"stop and release");
            }finally{e.Exit=true;t.Join(2500);}
        }finally{Bus.Finish();}
    }
}
}
