using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml;

namespace KeyboardCat
{
    // The five editable SVGs use absolute M/L/C/Z paths and two-stop vertical gradients.
    // Read them once. The animation moves their actual control points before rasterizing.
    internal sealed class CoatDrawing
    {
        internal readonly float Scale, FaceTravel;
        internal readonly float CuffDistance;
        internal readonly PointF Origin, Neck, Ears, Foot;
        internal readonly bool HasCollar;
        internal readonly PointF CollarJoint;
        internal readonly float HockY;
        internal readonly PointF[] Spine;
        internal readonly PointF[] Shoulders = new PointF[2], Pads = new PointF[2], EyeCenters = new PointF[2], EyeRadii = new PointF[2];
        internal readonly Color Lid, PadColor, PadEdge, OutlineColor;
        private readonly Dictionary<string, InkPath[]> layers = new Dictionary<string, InkPath[]>();
        internal InkPath[] this[string layer] { get { return layers[layer]; } }

        internal sealed class InkPath
        {
            private static readonly Regex Tokens = new Regex(@"[A-Za-z]|[-+]?(?:\d*\.\d+|\d+\.?\d*)(?:[eE][-+]?\d+)?|[^\s,]");
            internal readonly PointF[] Points;
            internal readonly byte[] Types;
            internal readonly Color Fill, End, Stroke;
            internal readonly float Width;
            internal readonly bool RestEdge;

            internal InkPath(XmlElement el, Dictionary<string, Color[]> gradients)
            {
                using (GraphicsPath path = ParsePath(el.GetAttribute("d")))
                {
                    Points = path.PathPoints;
                    Types = path.PathTypes;
                }
                string fill = el.GetAttribute("fill");
                if (fill.StartsWith("url(#", StringComparison.Ordinal))
                {
                    Color[] stops = gradients[fill.Substring(5, fill.Length - 6)];
                    Fill = stops[0]; End = stops[1];
                }
                else Fill = End = ColorValue(fill);
                Stroke = ColorValue(el.GetAttribute("stroke"));
                Width = Stroke.IsEmpty ? 0 : Number(el.GetAttribute("stroke-width"));
                RestEdge = el.HasAttribute("data-rest-edge");
            }

            private static GraphicsPath ParsePath(string data)
            {
                MatchCollection tokens = Tokens.Matches(data);
                var path = new GraphicsPath(FillMode.Winding);
                int i = 0;
                string command = null;
                PointF at = PointF.Empty, start = PointF.Empty;
                while (i < tokens.Count)
                {
                    if (char.IsLetter(tokens[i].Value[0])) command = tokens[i++].Value;
                    if (command == "Z") { path.CloseFigure(); at = start; command = null; continue; }
                    PointF point = Next(tokens, ref i);
                    if (command == "M") { path.StartFigure(); start = at = point; command = "L"; }
                    else if (command == "L") { path.AddLine(at, point); at = point; }
                    else if (command == "C")
                    {
                        PointF b = Next(tokens, ref i), end = Next(tokens, ref i);
                        path.AddBezier(at, point, b, end);
                        at = end;
                    }
                    else throw new InvalidDataException("Unsupported coat path command: " + command);
                }
                return path;
            }

            private static PointF Next(MatchCollection tokens, ref int i)
            {
                return new PointF(Number(tokens[i++].Value), Number(tokens[i++].Value));
            }

            internal void Paint(Graphics g, GraphicsPath path, float scale, float reach)
            {
                int alpha=RestEdge ? (int)(255*(1-reach)) : 255;
                if (alpha<=0) return;
                if (!Fill.IsEmpty)
                {
                    if (Fill == End)
                    {
                        using (var b = new SolidBrush(Color.FromArgb(alpha,Fill))) g.FillPath(b, path);
                    }
                    else
                    {
                        RectangleF bounds = path.GetBounds();
                        if (bounds.Width < .01f || bounds.Height < .01f) return;
                        using (var b = new LinearGradientBrush(bounds, Fill, End, LinearGradientMode.Vertical)) g.FillPath(b, path);
                    }
                }
                if (Stroke.IsEmpty) return;
                using (var pen = new Pen(Color.FromArgb(alpha,Stroke), Width * scale))
                {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    g.DrawPath(pen, path);
                }
            }
        }

        internal CoatDrawing(string id)
        {
            var xml = new XmlDocument { XmlResolver = null };
            using (Stream source = Assembly.GetExecutingAssembly().GetManifestResourceStream("Coats." + id + ".svg"))
            {
                if (source == null) throw new InvalidDataException("Missing coat artwork: " + id);
                xml.Load(source);
            }
            var root = xml.DocumentElement;
            Origin = Pair(Values(root,"origin"),0);
            Scale = Number(root.GetAttribute("data-scale"));
            FaceTravel = root.HasAttribute("data-face-travel") ? Number(root.GetAttribute("data-face-travel")) : 1;
            if (root.HasAttribute("data-cuff-distance"))
                CuffDistance=Number(root.GetAttribute("data-cuff-distance"));
            Neck = Pair(Values(root,"neck"),0);
            HasCollar=root.HasAttribute("data-collar-joint");
            if (HasCollar) CollarJoint=Pair(Values(root,"collar-joint"),0);
            Ears = Pair(Values(root,"ears"),0);
            float[] foot = Values(root,"space-foot");
            Foot = Pair(foot,0); HockY = foot[2];
            Lid = ColorValue(root.GetAttribute("data-lid"));
            PadColor = ColorValue(root.GetAttribute("data-pad-color"));
            PadEdge = ColorValue(root.GetAttribute("data-pad-edge"));
            OutlineColor = root.HasAttribute("data-outline") ? ColorValue(root.GetAttribute("data-outline")) : PadEdge;
            for (int i=0; i<2; i++)
            {
                string side = i==0 ? "left" : "right";
                float[] arm = Values(root,side+"-arm"), eye = Values(root,side+"-eye");
                Shoulders[i] = Pair(arm,0); Pads[i] = Pair(arm,2);
                EyeCenters[i] = Pair(eye,0); EyeRadii[i] = Pair(eye,2);
            }
            float[] spine = Values(root,"tail-spine");
            Spine = new PointF[spine.Length/2];
            for (int i=0; i<Spine.Length; i++) Spine[i] = Pair(spine,i*2);

            var gradients = new Dictionary<string, Color[]>();
            foreach (XmlElement grad in root.GetElementsByTagName("linearGradient"))
            {
                var stops = grad.GetElementsByTagName("stop");
                gradients.Add(grad.GetAttribute("id"), new[] { ColorValue(((XmlElement)stops[0]).GetAttribute("stop-color")),
                    ColorValue(((XmlElement)stops[1]).GetAttribute("stop-color")) });
            }
            foreach (XmlElement group in root.GetElementsByTagName("g"))
            {
                var paths = new List<InkPath>();
                foreach (XmlNode child in group.ChildNodes)
                    if (child.Name=="path") paths.Add(new InkPath((XmlElement)child, gradients));
                layers.Add(group.GetAttribute("id"), paths.ToArray());
            }
        }

        internal PointF World(PointF p)
        {
            return new PointF(246 + (p.X-Origin.X)*Scale, 477 + (p.Y-Origin.Y)*Scale);
        }

        private static float Number(string s) { return float.Parse(s,CultureInfo.InvariantCulture); }
        private static PointF Pair(float[] a,int i) { return new PointF(a[i],a[i+1]); }
        private static float[] Values(XmlElement el,string key)
        {
            return Array.ConvertAll(el.GetAttribute("data-"+key).Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries),Number);
        }

        private static Color ColorValue(string s)
        {
            if (s=="" || s=="none") return Color.Empty;
            return Color.FromArgb(unchecked((int)0xff000000) | int.Parse(s.Substring(1),NumberStyles.HexNumber,CultureInfo.InvariantCulture));
        }
    }
}
