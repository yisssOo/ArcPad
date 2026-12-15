using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Collections.Generic;
namespace Arc {
public class Drawing {
    Canvas canvas;
    Engine engine;
    public bool Demo;
    public Action<int> Clicked;
    int drag=-1;
    Dictionary<int,Shape> keys=new Dictionary<int,Shape>();
    Dictionary<int,Brush> normal=new Dictionary<int,Brush>();
    Ellipse[] sticks=new Ellipse[2];
    Rectangle[] bars=new Rectangle[2];
    public static Brush Paint(string hex){var b=(SolidColorBrush)new BrushConverter().ConvertFromString(hex);b.Freeze();return b;}
    static Brush ink=Paint("#203453"),blue=Paint("#2365FF"),pale=Paint("#DCE6F5"),on=Paint("#7ADFD1");
    void Place(UIElement e,double x,double y){Canvas.SetLeft(e,x);Canvas.SetTop(e,y);canvas.Children.Add(e);}
    void Mark(Shape s,int id){
        if(id<0)return;
        s.Tag=id;s.Cursor=Cursors.Hand;
        if(id<19){keys[id]=s;normal[id]=s.Fill;}
    }
    Rectangle Rect(double x,double y,double w,double h,double r,Brush b,int id=-1){
        var s=new Rectangle{Width=w,Height=h,RadiusX=r,RadiusY=r,Fill=b};Place(s,x,y);Mark(s,id);return s;
    }
    Ellipse Dot(double x,double y,double r,Brush b,int id=-1){
        var s=new Ellipse{Width=2*r,Height=2*r,Fill=b};Place(s,x-r,y-r);Mark(s,id);return s;
    }
    void PathShape(string d,Brush fill,Brush stroke,double n){
        Place(new Path{Data=Geometry.Parse(d),Fill=fill,Stroke=stroke,StrokeThickness=n,IsHitTestVisible=false,StrokeLineJoin=PenLineJoin.Round},0,0);
    }
    void Label(string s,double x,double y,Brush b,double size){
        var t=new TextBlock{Text=s,FontSize=size,FontWeight=FontWeights.DemiBold,TextAlignment=TextAlignment.Center,Width=78,Foreground=b,FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI"),IsHitTestVisible=false};
        Place(t,x-39,y-size*.72);
    }
    public Drawing(Canvas c,Engine eng){
        canvas=c;engine=eng;
        var white=Paint("#F8FBFF");var dark=Paint("#162642");var rim=Paint("#B6C7DF");var mid=Paint("#3D5478");
        for(int i=0;i<2;i++){
            double x=i==0?103:357;
            Rect(x-29,2,58,26,9,ink,6+i);Label(i==0?"L2":"R2",x,13,Brushes.White,12);
            bars[i]=Rect(x-23,22,0,3,1,on);
            Rect(x-40,30,80,26,12,mid,4+i);Label(i==0?"L1":"R1",x,38,Brushes.White,11);
        }
        PathShape("M93 46 Q66 46 47 86 C25 131 17 214 37 231 Q58 249 82 213 L120 174 Q230 198 340 174 L378 213 Q402 249 423 231 C443 214 435 131 413 86 Q394 46 367 46 Q230 37 93 46Z",new LinearGradientBrush(Color.FromRgb(244,249,255),Color.FromRgb(218,229,246),85),rim,1.5);
        PathShape("M154 51 L306 51 L291 107 Q345 134 354 188 L312 173 Q308 197 269 185 L191 185 Q151 197 148 173 L106 188 Q115 134 169 107 Z",dark,null,0);
        Rect(153,47,154,65,15,blue);
        var touch=Rect(158,46,144,62,13,white,17);touch.Stroke=pale;
        for(int j=0;j<3;j++)for(int i=0;i<11;i++)Dot(190+i*8,69+j*7,1,Paint("#B4C9E9")).IsHitTestVisible=false;
        Rect(135,58,12,24,6,mid,10);Rect(313,58,12,24,6,mid,11);
        Label("≡",319,69,white,10);Label("•",141,69,white,12);
        for(int j=0;j<3;j++)for(int i=0;i<5;i++)Dot(216+i*7,119+j*5,1.2,mid);
        Dot(230,151,14,mid,16);Label("PS",230,151,white,11);
        Rect(215,172,30,9,4,mid,18);
        int[] sx={0,25,-25,0},sy={25,0,0,-25};
        string[] face={"×","○","□","△"},dir={"↓","→","←","↑"};
        int[] ids={13,15,14,12};
        for(int i=0;i<4;i++){
            double x=363+sx[i],y=104+sy[i];
            Dot(x,y,16,rim);Dot(x,y,14,white,i);Label(face[i],x,y-1,ink,i==0?22:18);
            x=97+sx[i]*.87;y=104+sy[i]*.87;
            Rect(x-12,y-12,24,24,7,white,ids[i]);Label(dir[i],x,y-1,ink,15);
        }
        for(int i=0;i<2;i++){
            int x=164+i*132;
            Dot(x,157,37,dark,30+i);Dot(x,157,32,mid,30+i);Dot(x,157,30,ink,30+i);
            sticks[i]=Dot(x,157,21,mid,30+i);sticks[i].Stroke=Paint("#6E85A4");sticks[i].StrokeThickness=2;
            Rect(x-17,204,34,22,7,pale,8+i);Label(i==0?"L3":"R3",x,215,ink,12);
        }
        canvas.PreviewMouseLeftButtonDown+=(s,e)=>{
            if(!Demo)return;
            Shape item=e.OriginalSource as Shape;if(item==null||item.Tag==null)return;
            drag=(int)item.Tag;canvas.CaptureMouse();Move(e.GetPosition(canvas));e.Handled=true;
        };
        canvas.MouseMove+=(s,e)=>{if(drag>=30)Move(e.GetPosition(canvas));};
        canvas.MouseLeftButtonUp+=(s,e)=>Release();
        canvas.LostMouseCapture+=(s,e)=>Release();
    }
    public void Release(){drag=-1;engine.Demo=new Pad();if(canvas.IsMouseCaptured)canvas.ReleaseMouseCapture();}
    void Move(Point pt){
        Pad p=new Pad();
        if(drag>=30){
            double x=(pt.X-(drag==30?164:296))/29.0,y=(pt.Y-157)/29.0;
            Pad.Zone(ref x,ref y,0);
            if(drag==30){p.x=x;p.y=y;}else{p.u=x;p.v=y;}
        }else{
            p.bits=1<<drag;
            if(drag==6)p.lt=255;if(drag==7)p.rt=255;
        }
        engine.Demo=p;
        if(Clicked!=null)Clicked(drag);
    }
    public void Show(Pad p){
        foreach(var item in keys)item.Value.Fill=p.Has(item.Key)?on:normal[item.Key];
        bars[0].Width=p.lt*46.0/255;bars[1].Width=p.rt*46.0/255;
        for(int i=0;i<2;i++){
            Canvas.SetLeft(sticks[i],143+i*132+(i==0?p.x:p.u)*13);
            Canvas.SetTop(sticks[i],136+(i==0?p.y:p.v)*13);
            sticks[i].Fill=p.Has(8+i)?blue:normalStick;
        }
    }
    static Brush normalStick=Paint("#3D5478");
}
}
