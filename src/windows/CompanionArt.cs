using System;
using System.Drawing;
using System.Drawing.Drawing2D;

// Independently drawn cloud-like mascot. Not an extracted ChatGPT asset.
public static class DotWakeArt {
    public static void Draw(Graphics g, RectangleF box, float blink, float tilt, float lift) {
        var saved=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;
        float scale=Math.Min(box.Width/174f,box.Height/160f);
        g.TranslateTransform(box.X+box.Width/2,box.Y+box.Height/2+lift);
        g.RotateTransform(tilt);g.ScaleTransform(scale,scale);g.TranslateTransform(-87,-80);
        using(var shadow=new SolidBrush(Color.FromArgb(35,0,0,0)))g.FillEllipse(shadow,31,145,117,11);
        using(var shape=new GraphicsPath()) {
            shape.StartFigure();
            shape.AddBezier(8,69,0,44,17,22,43,27);
            shape.AddBezier(43,27,45,6,68,-2,86,12);
            shape.AddBezier(86,12,105,-2,131,12,132,37);
            shape.AddBezier(132,37,156,36,173,58,162,82);
            shape.AddBezier(162,82,174,104,155,130,132,126);
            shape.AddBezier(132,126,120,150,91,155,74,138);
            shape.AddBezier(74,138,54,150,26,136,27,111);
            shape.AddBezier(27,111,5,108,-4,87,8,69);
            shape.CloseFigure();
            using(var b=new PathGradientBrush(shape)){
                b.CenterPoint=new PointF(71,52);b.CenterColor=Color.FromArgb(255,254,251);
                b.SurroundColors=new[]{Color.FromArgb(218,218,215)};
                g.FillPath(b,shape);
            }
        }
        float eye=19-Math.Max(0,Math.Min(1,blink))*17;
        using(var b=new SolidBrush(Color.FromArgb(34,34,34))){g.FillEllipse(b,63,72-eye/2,11,eye);g.FillEllipse(b,99,72-eye/2,11,eye);}
        using(var b=new SolidBrush(Color.FromArgb(166,166,164)))g.FillEllipse(b,84,96,7,2.5f);
        g.Restore(saved);
    }
}