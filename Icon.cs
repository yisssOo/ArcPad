using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
class IconBuilder {
    static void Main(){
        using(var file=new BinaryWriter(File.Create("ArcPad.ico"))){
            int[] sizes={16,24,32,48,64,128,256};
            int offset=6+16*sizes.Length;
            file.Write((short)0);file.Write((short)1);file.Write((short)sizes.Length);
            var streams=new MemoryStream[sizes.Length];
            for(int i=0;i<sizes.Length;i++){
                int n=sizes[i];
                using(var bitmap=new Bitmap(n,n))using(var g=Graphics.FromImage(bitmap)){
                    g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(n/128f,n/128f);
                    var path=new GraphicsPath();
                    path.AddArc(2,2,64,64,180,90);path.AddArc(62,2,64,64,270,90);
                    path.AddArc(62,62,64,64,0,90);path.AddArc(2,62,64,64,90,90);path.CloseFigure();
                    g.FillPath(new SolidBrush(Color.FromArgb(37,93,245)),path);
                    var pen=new Pen(Color.White,11){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
                    path.Reset();path.AddLine(28,90,55,40);path.AddBezier(55,40,59,32,69,32,73,40);path.AddLine(73,40,100,90);g.DrawPath(pen,path);g.DrawLine(pen,56,78,72,78);
                    var ms=streams[i]=new MemoryStream();bitmap.Save(ms,ImageFormat.Png);
                    file.Write((byte)n);file.Write((byte)n);file.Write((short)0);file.Write((short)1);file.Write((short)32);file.Write((int)ms.Length);file.Write(offset);offset+=(int)ms.Length;
                }
            }
            foreach(var s in streams)file.Write(s.ToArray());
        }
    }
}
