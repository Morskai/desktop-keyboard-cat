using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace KeyboardCat
{
    internal static partial class PetArt
    {
        internal const int CanvasWidth = 360, CanvasHeight = 380;

        // Work in the coordinates of the reference portrait. One uniform transform
        // places the entire drawing in the 360 x 380 logical window.
        private const float Scale = .78f, OffsetX = -18f, OffsetY = -83.5f;
        private static readonly Color Fur = Color.FromArgb(23, 21, 24);
        private static readonly Color Eye = Color.FromArgb(216, 243, 103);
        private static readonly Color Pupil = Color.FromArgb(24, 29, 18);
        private static readonly Color Whisker = Color.FromArgb(149, 144, 147);
        private static readonly List<KeyCap> Keys = MakeKeyboard();
        private static readonly KeyCap SpaceKey = Keys.Find(k => k.Name == "Space");
        private static readonly Lazy<Bitmap> KeyboardImage = new Lazy<Bitmap>(PaintKeyboard);
        private static readonly RectangleF BoardBounds = new RectangleF(96, 463, 364, 113);

        public static void Draw(Graphics g, PetPose pose)
        {
            GraphicsState outer = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.TranslateTransform(OffsetX, OffsetY);
            g.ScaleTransform(Scale, Scale);

            float left = (float)pose.LeftHit, right = (float)pose.RightHit, mouse = (float)pose.MouseHit;
            KeyCap leftKey = FindKey(pose.LeftKey, (pose.LeftX - OffsetX) / Scale);
            KeyCap rightKey = FindKey(pose.RightKey, (pose.RightX - OffsetX) / Scale);
            PointF leftTarget=pose.LeftTip, rightTarget=pose.RightTip;

            DrawMouse(g,pose.MouseLeftPress,pose.MouseRightPress);
            BreedFigure figure = pose.Coat == CatCoat.Black ? null :
                new BreedFigure(pose, BoardPoint(SpaceKey.X+.075f*SpaceKey.W,SpaceKey.Y+.70f));
            if (figure == null) { DrawTail(g,pose); DrawBody(g,pose); }
            else figure.Back(g);
            using (GraphicsPath hindFoot = figure == null ? SpaceFootPath(pose) : null)
            {
                DrawSpaceFoot(g,pose,hindFoot,figure);
                // Resting feet disappear exactly at the back edge of the keyboard.
                bool leftDown=leftTarget.Y>478 || mouse>.04f || left>.04f;
                bool rightDown=rightTarget.Y>480 || right>.04f;
                if (!leftDown) DrawArm(g, true, leftTarget, pose,figure);
                if (!rightDown) DrawArm(g, false, rightTarget, pose,figure);
                g.DrawImage(KeyboardImage.Value, BoardBounds);
                if (left*(1-mouse) > .03f) Highlight(g, leftKey, left*(1-mouse));
                if (right > .03f) Highlight(g, rightKey, right);
                if (pose.SpacePress > .01) Highlight(g, SpaceKey, (float)pose.SpacePress);
                if (figure==null || pose.SpaceFoot>0)
                {
                    GraphicsState beforeToe=g.Save();
                    using (GraphicsPath deck=new GraphicsPath())
                    {
                        PointF a=new PointF(96,468), b=new PointF(460,491);
                        if (figure!=null)
                        {
                            // The illustrated soles sit behind the keys. As the foot
                            // lifts, allow an overlap across the antialiased back lip.
                            float t=(float)Math.Min(1,pose.SpaceFoot/.22);
                            float lip=12-15*t*t*(3-2*t);
                            a=BoardPoint(-2,0); b=BoardPoint(18,0);
                            a.Y+=lip; b.Y+=lip;
                        }
                        deck.AddPolygon(new[] {a,b,new PointF(b.X,576),new PointF(a.X,576)});
                        g.SetClip(deck,CombineMode.Intersect);
                        DrawSpaceFoot(g,pose,hindFoot,figure);
                    }
                    g.Restore(beforeToe);
                }
                if (leftDown) DrawArm(g, true, leftTarget, pose,figure);
                if (rightDown) DrawArm(g, false, rightTarget, pose,figure);
            }
            if (figure == null) DrawHead(g,pose);
            else figure.Head(g);
            if (pose.Dozing>0) DrawDozeMarks(g,pose);
            foreach (KeyBubble bubble in pose.Bubbles)
                DrawLabel(g,bubble.Label,bubble.X,(float)bubble.Life);
            g.Restore(outer);
        }

        private static void Paint(Graphics g, GraphicsPath path, Color color)
        {
            using (SolidBrush brush = new SolidBrush(color)) g.FillPath(brush, path);
        }

        private static void Curve(Graphics g, Color color, float width, float x0, float y0,
            float x1, float y1, float x2, float y2, float x3, float y3)
        {
            using (Pen pen = new Pen(color, width))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                g.DrawBezier(pen, x0,y0,x1,y1,x2,y2,x3,y3);
            }
        }

        private static readonly PointF[] TailSpine = {
            new PointF(316,411), new PointF(336,415), new PointF(353,413),
            new PointF(366,404), new PointF(380,389), new PointF(394,375),
            new PointF(410,367), new PointF(438,365)
        };

        private static readonly PointF[] TailOutline = {
            new PointF(316,399),new PointF(332,401),new PointF(351,408),new PointF(359,397),
            new PointF(367,385),new PointF(383,358),new PointF(406,355),
            new PointF(417,353),new PointF(429,350),new PointF(433,360),
            new PointF(438,373),new PointF(430,379),new PointF(413,379),
            new PointF(399,379),new PointF(389,395),new PointF(378,412),
            new PointF(367,431),new PointF(344,427),new PointF(319,423)
        };

        private static void DrawTail(Graphics g, PetPose pose)
        {
            double phase=pose.TailPhase, strength=pose.Irritation;
            PointF[] spine=new PointF[TailSpine.Length];
            double[] angles=new double[spine.Length-1];
            spine[0]=TailSpine[0];
            // Each link keeps its length; phase travels down from the hip and
            // reverses the tip after the base has already changed direction.
            for (int i=0; i<angles.Length; i++)
            {
                double u=(i+.5)/angles.Length;
                double turn=strength*(.60*Math.Sin(phase+.35)
                    +(.65+.65*u)*Math.Sin(phase-3.35*u)
                    +.25*u*Math.Sin(2*phase-4.2*u));
                angles[i]=turn;
                float dx=TailSpine[i+1].X-TailSpine[i].X,dy=TailSpine[i+1].Y-TailSpine[i].Y;
                spine[i+1]=new PointF(spine[i].X+(float)(dx*Math.Cos(turn)-dy*Math.Sin(turn)),
                    spine[i].Y+(float)(dx*Math.Sin(turn)+dy*Math.Cos(turn)));
            }

            float idle=(float)((1-strength)*Math.Sin(phase));
            var outline=new PointF[TailOutline.Length];
            for (int j=0; j<outline.Length; j++)
            {
                PointF q=TailOutline[j]; int i=0;
                while (i<angles.Length-1 && q.X>TailSpine[i+1].X) i++;
                float t=(q.X-TailSpine[i].X)/(TailSpine[i+1].X-TailSpine[i].X);
                float rise=q.Y-(TailSpine[i].Y+(TailSpine[i+1].Y-TailSpine[i].Y)*t);
                double a0=i==0 ? angles[i] : .5*(angles[i-1]+angles[i]);
                double a1=i+1==angles.Length ? angles[i] : .5*(angles[i]+angles[i+1]);
                double a=a0+(a1-a0)*t;
                float tip=Math.Max(0,Math.Min(1,(q.X-370)/38));
                outline[j]=new PointF(spine[i].X+(spine[i+1].X-spine[i].X)*t-rise*(float)Math.Sin(a)+2.8f*tip*idle,
                    spine[i].Y+(spine[i+1].Y-spine[i].Y)*t+rise*(float)Math.Cos(a)+3.1f*tip*idle);
            }
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddBeziers(outline);
                p.AddBezier(outline[outline.Length-1],new PointF(302,423),new PointF(302,399),outline[0]);
                p.CloseFigure();
                Paint(g,p,Fur);
            }
        }

        private static PointF FootPoint(PetPose pose,float x,float y,float targetX,float targetY,float liftX,float liftY)
        {
            PointF rest=BodyPoint(new PointF(x,y),pose);
            return new PointF((float)(rest.X+(targetX-rest.X)*pose.SpaceFoot+liftX*pose.SpaceLift),
                (float)(rest.Y+(targetY-rest.Y)*pose.SpaceFoot+liftY*pose.SpaceLift));
        }

        private static GraphicsPath SpaceFootPath(PetPose pose)
        {
            // One opaque leg runs from the right edge of the screen-facing
            // haunch to the original planted sole. Those same control points
            // articulate at the hock, straighten and press the long key.
            PointF contact=BoardPoint(SpaceKey.X+.075f*SpaceKey.W,SpaceKey.Y+.70f);
            float x=contact.X,y=contact.Y;
            PointF[] points={
                BodyPoint(new PointF(289,362),pose),
                BodyPoint(new PointF(299,372),pose),
                FootPoint(pose,285,416,298,426,6,-10),
                FootPoint(pose,284,457,x+1,y-12,1,-24),
                FootPoint(pose,282,469,x-13,y-8,-1,-26),
                FootPoint(pose,284,475,x-14,y+1,-1,-26),
                FootPoint(pose,298,475,x-1,y+1,0,-26),
                FootPoint(pose,311,475,x+10,y+2,1,-26),
                FootPoint(pose,319,465,x+18,y-4,4,-23),
                FootPoint(pose,311,449,x+23,y-11,7,-20),
                FootPoint(pose,328,432,317,452,13,-14),
                BodyPoint(new PointF(335,409),pose),
                BodyPoint(new PointF(335,377),pose)
            };
            var path=new GraphicsPath();
            path.AddBeziers(points);
            path.CloseFigure();
            return path;
        }

        private static void DrawSpaceFoot(Graphics g,PetPose pose,GraphicsPath foot,BreedFigure figure)
        {
            if (figure != null) { figure.Foot(g); return; }
            float reach=(float)pose.SpaceFoot;
            Paint(g,foot,Fur);
            Color rim=Color.FromArgb((int)(95+65*reach+25*pose.Lean),148,151,145);
            StrokeContour(g,foot,6,0,.85f,rim,1.9f);
        }

        private static PointF BodyPoint(PointF p,PetPose pose)
        {
            // The planted hind feet stay put while the rib cage moves over the mouse or keyboard.
            float t=Math.Min(1,Math.Max(0,(463-p.Y)/218));
            float influence=t*(.45f+.55f*t);
            float type=(float)pose.Typing,lean=(float)pose.Lean;
            float dx=HeadShift((float)pose.LookX,lean,type);
            // The shoulders tip out over the mouse while the seated mass settles
            // several pixels into its hind heels.
            float seat=lean*Math.Max(0,Math.Min(1,(p.Y-390)/65));
            return new PointF(p.X+dx*influence,p.Y+(15*lean+35*type)*influence+5.8f*seat);
        }

        private static void PaintBody(Graphics g,GraphicsPath path,PetPose pose,int hindHeel=-1)
        {
            PointF[] points=path.PathPoints;
            for (int i=0;i<points.Length;i++) points[i]=BodyPoint(points[i],pose);
            using (GraphicsPath shaped=new GraphicsPath(points,path.PathTypes,path.FillMode))
            {
                Paint(g,shaped,Fur);
                if (hindHeel>=0)
                {
                    Color rim=Color.FromArgb((int)(95+92*pose.Lean),148,151,145);
                    StrokeContour(g,shaped,hindHeel,.18f,1,rim,1.9f);
                }
            }
        }

        private static void DrawBody(Graphics g,PetPose pose)
        {
            float leftReach=(float)Math.Max(Math.Max(pose.LeftHit,pose.MouseHit),Math.Max(pose.Typing,pose.LeftFold));
            float rightReach=(float)Math.Max(pose.Lean,Math.Max(pose.RightHit,Math.Max(pose.Typing,pose.RightFold)));
            float standing=1-Math.Max(Math.Max(leftReach,rightReach),(float)pose.SpaceFoot);
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddBezier(183,237, 181,247, 183,259, 177,275);
                p.AddBezier(177,275, 168,308, 156,335, 154,357);
                p.AddBezier(154,357, 150,390, 154,421, 172,441);
                int hindHeel=p.PointCount-1;
                p.AddBezier(172,441, 165,452, 166,461, 177,467);
                p.AddBezier(177,467, 183,471, 195,470, 199,464);
                p.AddBezier(199,464, 199,433, 194,407, 193,375);
                // At rest the belly between the forelegs leaves the same fine
                // slivers of desktop as the outer legs. Keep the original floor gap.
                float lx=234-3.1f*standing, lb=233-1.9f*standing;
                float rx=249+2.65f*standing, rb=247+2.45f*standing;
                p.AddBezier(193,375, 192,358, 213,349, lx,362);
                p.AddBezier(lx,362, 246-3.4f*standing,372, 230-3.4f*standing,397, lb,461);
                p.AddBezier(lb,461, lb,465, 237,464, rb,464);
                p.AddBezier(rb,464, 251+3.25f*standing,459, 251+2.9f*standing,416, rx,386);
                p.AddBezier(rx,386, 247+2.5f*standing,358, 268,350, 289,362);
                // The haunch ends above the hock. Its entire lower silhouette
                // is supplied by SpaceFootPath, even when the foot is planted.
                p.AddBezier(289,362, 299,372, 296,411, 293,422);
                p.AddBezier(293,422, 294,427, 304,427, 307,422);
                p.AddBezier(307,422, 321,420, 335,409, 335,377);
                p.AddBezier(335,377, 336,337, 323,309, 313,271);
                p.AddBezier(313,271, 310,259, 312,249, 315,237);
                p.CloseFigure();
                PaintBody(g,p,pose,hindHeel);
            }
            // As a foreleg swings away it reveals the seated belly behind it.
            if (Math.Max(leftReach,rightReach)>=.01f)
            {
                float l=leftReach,r=rightReach;
                using (GraphicsPath belly=new GraphicsPath())
                {
                    belly.AddBezier(236-46*l,330,232-66*l,355,231-70*l,394,232-63*l,423);
                    belly.AddBezier(232-63*l,423,232-57*l,449,235-48*l,461,240-30*l,463);
                    belly.AddBezier(240-30*l,463,239,464,247,466,247+34*r,464);
                    belly.AddBezier(247+34*r,464,249+53*r,461,249+64*r,443,250+71*r,421);
                    belly.AddBezier(250+71*r,421,250+78*r,390,249+73*r,352,249+60*r,330);
                    belly.CloseFigure();
                    PaintBody(g,belly,pose);
                }
            }
        }

        private static PointF BezierSample(PointF[] p,int i,float t,out PointF tangent)
        {
            float u=1-t;
            float a=u*u*u,b=3*u*u*t,c=3*u*t*t,d=t*t*t;
            tangent=new PointF(3*(u*u*(p[i+1].X-p[i].X)+2*u*t*(p[i+2].X-p[i+1].X)+t*t*(p[i+3].X-p[i+2].X)),
                3*(u*u*(p[i+1].Y-p[i].Y)+2*u*t*(p[i+2].Y-p[i+1].Y)+t*t*(p[i+3].Y-p[i+2].Y)));
            return new PointF(a*p[i].X+b*p[i+1].X+c*p[i+2].X+d*p[i+3].X,
                a*p[i].Y+b*p[i+1].Y+c*p[i+2].Y+d*p[i+3].Y);
        }

        private static PointF NormalOffset(PointF point,PointF tangent,float distance)
        {
            double length=Math.Sqrt(tangent.X*tangent.X+tangent.Y*tangent.Y);
            if (length<.0001) return point;
            return new PointF(point.X-(float)(tangent.Y*distance/length),
                point.Y+(float)(tangent.X*distance/length));
        }

        // at is the first control point of a cubic in the closed fill path.
        // Subdivide that cubic from its own endpoints and tangents. The half-pen
        // inset leaves the antialiased outer edge on the filled silhouette.
        private static void StrokeContour(Graphics g,GraphicsPath outline,int at,float t0,float t1,Color ink,float width)
        {
            PointF[] p=outline.PathPoints;
            PointF tangent;
            PointF middle=BezierSample(p,at,(t0+t1)*.5f,out tangent);
            float inset=outline.IsVisible(NormalOffset(middle,tangent,2)) ? width*.5f : -width*.5f;
            using (GraphicsPath line=new GraphicsPath())
            using (Pen pen=new Pen(ink,width))
            {
                float span=(t1-t0)/3;
                PointF from=NormalOffset(BezierSample(p,at,t0,out tangent),tangent,inset);
                for (int i=1;i<=3;i++)
                {
                    PointF c1=new PointF(from.X+tangent.X*span/3,from.Y+tangent.Y*span/3);
                    PointF to=NormalOffset(BezierSample(p,at,t0+i*span,out tangent),tangent,inset);
                    PointF c2=new PointF(to.X-tangent.X*span/3,to.Y-tangent.Y*span/3);
                    line.AddBezier(from,c1,c2,to);
                    from=to;
                }
                pen.StartCap=pen.EndCap=LineCap.Round;
                pen.LineJoin=LineJoin.Round;
                g.DrawPath(pen,line);
            }
        }

        private static PointF BraceShoulder(PointF shoulder,float side,float typing,float support,float mouseBrace)
        {
            shoulder.X+=side*typing*10;
            shoulder.X-=24*support;
            shoulder.Y-=13*support;
            shoulder.X-=4*mouseBrace;
            shoulder.Y-=4*mouseBrace;
            return shoulder;
        }

        private static PointF RestShoulder(bool left)
        {
            return left ? new PointF(212,311) : new PointF(274,314);
        }

        private static Func<float,float,float,PointF> ForelegSweep(PointF shoulder,PointF target,
            float side,float fold,float mouseBrace,float support,float active)
        {
            float dx=target.X-shoulder.X,dy=target.Y-shoulder.Y;
            float length=(float)Math.Sqrt(dx*dx+dy*dy);
            float nx=length>0 ? dy/length : 1, ny=length>0 ? -dx/length : 0;
            // Sweep the original leg contour along the shoulder-to-paw direction.
            // At full reach it stays straight. Folding pulls the elbow out and the hand in.
            return delegate(float t,float offset,float extra)
            {
                float curl=(side*fold*19-7.6f*mouseBrace)*(4*t*(1-t));
                offset*=1-(.29f*active-.14f*support)*t*t;
                // A mouse-bearing wrist carries weight all the way down to the pad.
                offset*=1+.32f*mouseBrace*t*t;
                extra*=1-.45f*active*t;
                return new PointF(shoulder.X+dx*t+curl+nx*offset-ny*extra,
                    shoulder.Y+dy*t+ny*offset+nx*extra);
            };
        }

        private static void DrawArm(Graphics g, bool isLeft, PointF target,PetPose pose,BreedFigure figure)
        {
            if (figure != null) { figure.Arm(g,isLeft,target); return; }
            float footX = isLeft ? 215 : 265, footY = isLeft ? 475 : 477;
            float fold=(float)(isLeft ? pose.LeftFold : pose.RightFold);
            PointF rest=RestShoulder(isLeft);
            float side=isLeft ? -1 : 1;
            float support=isLeft ? 0 : (float)(pose.Lean*(1-Math.Max(pose.RightHit,pose.RightFold)));
            float mouseBrace=isLeft ? (float)pose.MouseHit : 0;
            PointF shoulder=BraceShoulder(BodyPoint(rest,pose),
                side,(float)pose.Typing,support,mouseBrace);
            float active=(float)Math.Max(pose.Typing,Math.Max(pose.Lean,
                isLeft ? Math.Max(pose.MouseHit,pose.LeftHit) : pose.RightHit));
            var sweep=ForelegSweep(shoulder,target,side,fold,mouseBrace,support,active);
            Func<float,float,PointF> point=delegate(float x,float y)
            {
                float t=Math.Max(0,Math.Min(1,(y-rest.Y)/(footY-rest.Y)));
                return sweep(t,x-(rest.X+(footX-rest.X)*t),y-(rest.Y+(footY-rest.Y)*t));
            };
            using (GraphicsPath p = new GraphicsPath())
            {
                int wristEdge=-1;
                if (isLeft)
                {
                    p.AddBezier(point(188,313),point(188,348),point(197,402),point(201,450));
                    p.AddBezier(point(201,450),point(202,460),point(201,466),point(197,472));
                    p.AddBezier(point(197,472),point(194,482),point(230,486),point(234,476));
                    p.AddBezier(point(234,476),point(236,470),point(230,466),point(229,461));
                    wristEdge=p.PointCount-1;
                    p.AddBezier(point(229,461),point(226,436),point(231,396),point(237,372));
                    p.AddBezier(point(237,372),point(241,355),point(241,330),point(237,311));
                }
                else
                {
                    p.AddBezier(point(246,314),point(245,344),point(254,389),point(255,429));
                    p.AddBezier(point(255,429),point(256,449),point(255,458),point(251,466));
                    p.AddBezier(point(251,466),point(247,470),point(245,477),point(249,481));
                    p.AddBezier(point(249,481),point(254,487),point(283,488),point(286,479));
                    p.AddBezier(point(286,479),point(288,474),point(282,468),point(281,463));
                    p.AddBezier(point(281,463),point(282,431),point(291,393),point(294,372));
                    p.AddBezier(point(294,372),point(299,350),point(303,331),point(302,316));
                }
                p.CloseFigure();
                Paint(g,p,Fur);
                float hit=(float)(isLeft ? pose.LeftHit : pose.RightHit);
                int opacity=(int)((95+23*hit+92*mouseBrace)*(1-fold));
                Color rim=Color.FromArgb(Math.Min(187,opacity),148,151,145);
                if (wristEdge>=0 && opacity>1)
                    StrokeContour(g,p,wristEdge,0,.30f+.29f*mouseBrace,rim,1.9f);

                if (active>.01f)
                using (GraphicsPath palm=new GraphicsPath())
                {
                    float width=34*active+9*hit+6*mouseBrace,height=27*active+7*hit+3*mouseBrace;
                    palm.AddEllipse(target.X-width/2,target.Y+13.5f*active-height,width,height);
                    Paint(g,palm,Fur); // covers the wrist rim wherever the two fills overlap
                    if (isLeft && opacity>1 && active>.08f)
                    {
                        GraphicsState overlap=g.Save();
                        g.SetClip(p,CombineMode.Exclude);
                        StrokeContour(g,palm,0,.06f,.94f,rim,Math.Min(1.9f,active*5));
                        g.Restore(overlap);
                    }
                }
            }
            if (support>.02f)
            {
                // Two fine fur breaks show the tucked leg against the belly. Keep
                // them attached to the elbow and fade their ends into the coat.
                PointF innerA=point(254,402), innerB=point(253,416),
                    innerC=point(254,448), innerD=point(251,466);
                PointF outerA=point(293,368), outerB=point(288,395),
                    outerC=point(282,448), outerD=point(282,467);
                Color edge=Color.FromArgb((int)(187*support),148,151,145);
                Curve(g,edge,1.9f,innerA.X,innerA.Y,innerB.X,innerB.Y,innerC.X,innerC.Y,innerD.X,innerD.Y);
                Curve(g,edge,1.7f,outerA.X,outerA.Y,outerB.X,outerB.Y,outerC.X,outerC.Y,outerD.X,outerD.Y);
            }
            if (fold>.015f)
            {
                float x=target.X,y=target.Y;
                using (SolidBrush paw=new SolidBrush(Fur))
                    g.FillEllipse(paw,x-18*fold,y-11*fold,36*fold,25*fold);
                Color rim=Color.FromArgb((int)(195*fold),184,180,181);
                Curve(g,rim,1.9f,x+side*17*fold,y-2*fold,x+side*16*fold,y+16*fold,
                    x-side*9*fold,y+19*fold,x-side*17*fold,y+1*fold);
                Curve(g,Color.FromArgb((int)(100*fold),115,111,113),1.25f,
                    x+side*12*fold,y-31*fold,x+side*12*fold,y-27*fold,
                    x+side*13*fold,y-24*fold,x+side*14*fold,y-21*fold);
            }
        }

        private static float HeadShift(float gaze, float lean, float typing)
        {
            return (-89+18*gaze)*lean+(8+34*gaze)*typing;
        }

        // One set of head keys for every coat. The black silhouette, eyes and whiskers
        // retain the original order of transforms, including the small sleeping nod.
        private struct HeadMotion
        {
            internal readonly float X,Y,Roll,NodX,NodY,NodRoll,Yaw,FaceX,FaceY;
            internal HeadMotion(PetPose pose)
            {
                float x=(float)pose.LookX,lean=(float)pose.Lean,type=(float)pose.Typing;
                float sleep=(float)pose.Dozing;
                float breath=(float)Math.Sin(pose.Time*1.9)*.65f;
                X=247+x*1.1f+HeadShift(x,lean,type);
                Y=207+(float)pose.LookY*.8f+breath+23*lean+35*type;
                Roll=-x*(1.6f+14*type+4.2f*lean);
                float nod=sleep>0 ? (float)((1-Math.Cos(pose.DozeTime*2*Math.PI/4.3))*.5) : 0;
                nod*=nod;
                NodX=1.4f*sleep; NodY=(5+5.5f*nod)*sleep; NodRoll=(2.4f+2*nod)*sleep;
                Yaw=Math.Max(-1,Math.Min(1,x*(1.05f*lean+.58f*type)-.16f*lean));
                FaceX=18*Yaw+x*(4*lean+3*type); FaceY=7*type+2*lean;
            }
        }

        private static float EyeWidth(float turn)
        {
            return 1-.22f*Math.Max(0,turn)-.12f*Math.Min(0,turn);
        }

        private static void DrawHead(Graphics g, PetPose pose)
        {
            GraphicsState outside = g.Save();
            var motion=new HeadMotion(pose);
            float x=(float)pose.LookX, y=(float)pose.LookY, type=(float)pose.Typing;
            float irritation=(float)pose.Irritation, sleep=(float)pose.Dozing, blink=(float)pose.Blink;
            g.TranslateTransform(motion.X,motion.Y);
            g.RotateTransform(motion.Roll);
            if (sleep>0)
            {
                g.TranslateTransform(motion.NodX,motion.NodY);
                g.RotateTransform(motion.NodRoll);
                blink+=(1-blink)*sleep;
            }
            g.TranslateTransform(-247,-207);
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddBezier(181,252, 172,242, 169,232, 170,216);
                p.AddBezier(170,216, 170,205, 174,194, 179,185);
                p.AddBezier(179,185, 179-5*irritation,161, 185-10*irritation,135+8*irritation, 193-11*irritation,128+9*irritation);
                p.AddBezier(193-11*irritation,128+9*irritation, 199-8*irritation,122+9*irritation, 210,134+4*irritation, 225,154);
                p.AddBezier(225,154, 240,150, 256,149, 272,153);
                p.AddBezier(272,153, 284,137+4*irritation, 295+8*irritation,124+9*irritation, 302+11*irritation,128+9*irritation);
                p.AddBezier(302+11*irritation,128+9*irritation, 311+10*irritation,132+8*irritation, 317+5*irritation,158, 317,188);
                p.AddBezier(317,188, 325,200, 327,216, 324,231);
                p.AddBezier(324,231, 322,241, 317,249, 311,254);
                p.AddBezier(311,254, 290,271, 207,275, 181,252);
                p.CloseFigure();
                Paint(g,p,Fur);
            }
            float yaw=motion.Yaw;
            // The face turns over a round cheek. The far eye narrows, while
            // both pupils remain on the same local face plane as the whiskers.
            g.TranslateTransform(motion.FaceX,motion.FaceY);
            float gazeY=y*(1+.85f*type);
            DrawEye(g,217,201,7+4*type, x,gazeY,blink,-1,yaw,irritation,sleep);
            DrawEye(g,277.5f,202,-7-4*type, x,gazeY,blink,1,yaw,irritation,sleep);
            DrawWhiskers(g,-1,yaw);
            DrawWhiskers(g,1,yaw);
            g.Restore(outside);
        }

        private static void DrawWhiskers(Graphics g,int side,float yaw)
        {
            float spread=Math.Max(0,side*yaw);
            // On the trailing cheek the whiskers are seen end on. The outer set
            // crosses the silhouette on a turned face, as in the profile view.
            for (int row=0;row<3;row++)
            {
                float rootX=side<0 ? 208-row*.35f : 284+row*.5f;
                float rootY=(side<0 ? 235 : 237)+row*8.5f;
                float length=12+spread*(25+row*1.1f);
                float rise=row*(2.5f+3*spread);
                PointF start=new PointF(rootX,rootY),end=new PointF(rootX+side*length,rootY+rise);
                int tip=(int)(143-77*spread);
                using (LinearGradientBrush hair=new LinearGradientBrush(start,end,
                    Color.FromArgb(204,160,158,159),Color.FromArgb(214,tip,tip,tip)))
                using (Pen pen=new Pen(hair,1.8f))
                {
                    pen.StartCap=pen.EndCap=LineCap.Round;
                    g.DrawBezier(pen,start.X,start.Y,rootX+side*length*.28f,rootY-.5f,
                        rootX+side*length*.72f,rootY+rise*.42f,end.X,end.Y);
                }
            }
        }

        private static void DrawEye(Graphics g, float cx, float cy, float tilt, float lookX,
            float lookY, float blink, int side,float yaw,float irritation,float sleep)
        {
            GraphicsState outside = g.Save();
            g.TranslateTransform(cx,cy);
            g.RotateTransform(tilt);
            float open = 1 - blink;
            float closedLid=sleep>0 ? Math.Max(0,1-open/.28f) : 0;
            if (open < .065f && sleep<=0)
                Curve(g,Eye,1.5f,-17,1,-9,4,8,4,17,.5f);
            else if (open>.003f)
            {
                GraphicsState eye=g.Save();
                if (closedLid>0) g.TranslateTransform(0,2.2f*closedLid);
                g.ScaleTransform(1,open);
                using (GraphicsPath oval = new GraphicsPath())
                {
                    float turn=side*yaw;
                    float rx=21*EyeWidth(turn);
                    oval.AddEllipse(-rx,-18.7f,rx*2,37.4f);
                    Paint(g,oval,Eye);
                    g.SetClip(oval,CombineMode.Intersect);
                    GraphicsState iris=g.Save();
                    g.RotateTransform(-tilt);
                    float pupilWidth=13.2f*(1-.18f*Math.Max(0,turn)-.30f*irritation);
                    float pupilCenterX=side*1.5f+lookX*(rx*.43f);
                    using (SolidBrush brush = new SolidBrush(Pupil))
                        g.FillEllipse(brush,pupilCenterX-pupilWidth/2,-12.5f+lookY*6.2f,pupilWidth,25);
                    g.Restore(iris);
                    if (irritation>.01f)
                    using (GraphicsPath lid=new GraphicsPath())
                    {
                        float h=-20+16*irritation,slant=side*8*irritation;
                        lid.AddBezier(-rx-1,h+slant,-rx*.48f,h+slant-1,
                            rx*.48f,h-slant-1,rx+1,h-slant);
                        lid.AddLine(rx+1,h-slant,rx+1,-23);
                        lid.AddLine(rx+1,-23,-rx-1,-23);
                        lid.CloseFigure();Paint(g,lid,Fur);
                    }
                }
                g.Restore(eye);
            }
            if (closedLid>0)
                Curve(g,Color.FromArgb((int)(255*closedLid),Eye),2.15f*closedLid,-17,1,-9,4.5f,8,4.5f,17,.5f);
            g.Restore(outside);
        }

        private static GraphicsPath MakeDozeGlyph()
        {
            GraphicsPath glyph=new GraphicsPath();
            glyph.AddString("Z",LabelFace,(int)FontStyle.Regular,30,PointF.Empty,StringFormat.GenericTypographic);
            RectangleF ink=glyph.GetBounds();
            using (Matrix center=new Matrix())
            {
                center.Translate(-ink.Left-ink.Width/2,-ink.Top-ink.Height/2);
                glyph.Transform(center);
            }
            return glyph;
        }

        private static readonly Lazy<GraphicsPath> DozeGlyph=new Lazy<GraphicsPath>(MakeDozeGlyph);

        private static void DrawDozeMarks(Graphics g,PetPose pose)
        {
            for (int i=0;i<3;i++)
            {
                double cycles=(pose.DozeTime-.46*i)/3.8;
                if (cycles<0) continue;
                float phase=(float)(cycles-Math.Floor(cycles));
                float fade=Math.Min(1,Math.Min(phase/.18f,(1-phase)/.22f));
                int alpha=(int)(255*pose.Dozing*fade*fade*(3-2*fade));
                if (alpha<1) continue;
                GraphicsState mark=g.Save();
                g.TranslateTransform(345+35*i+5*phase,215-29*i-(9+2*i)*phase);
                g.RotateTransform(-5-2*i);
                float size=.85f+.26f*i;
                g.ScaleTransform(size,size);
                using (Pen border=new Pen(Color.FromArgb(alpha,45,47,41),3.7f))
                {
                    border.LineJoin=LineJoin.Round;
                    g.DrawPath(border,DozeGlyph.Value);
                }
                Paint(g,DozeGlyph.Value,Color.FromArgb(alpha,245,246,210));
                g.Restore(mark);
            }
        }

        private static void DrawMouse(Graphics g,bool leftPressed,bool rightPressed)
        {
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddBezier(47,489, 48,477, 57,464, 69,462);
                p.AddBezier(69,462, 85,458, 98,468, 97,483);
                p.AddBezier(97,483, 97,498, 83,512, 69,513);
                p.AddBezier(69,513, 54,515, 45,504, 47,489);
                p.CloseFigure();
                Paint(g,p,Color.FromArgb(247,248,238));
                if (leftPressed || rightPressed)
                {
                    GraphicsState shell=g.Save();
                    g.SetClip(p,CombineMode.Intersect);
                    Color lit=Color.FromArgb(221,248,119);
                    using (GraphicsPath button=new GraphicsPath())
                    {
                        // The center gap follows the wheel. Both buttons stop
                        // short of the stationary palm rest at the rear.
                        if (leftPressed)
                        {
                            button.AddLine(40,452,77,452);
                            button.AddBezier(77,452,75,461,72,470,68,477);
                            button.AddBezier(68,477,66.5f,480,65,487,63.7f,491);
                            button.AddBezier(63.7f,491,63,493,65,494,63.8f,496);
                            button.AddBezier(63.8f,496,56,496,49,494,40,490);
                            button.CloseFigure();
                            Paint(g,button,lit);
                            button.Reset();
                        }
                        if (rightPressed)
                        {
                            button.AddLine(80,452,105,452);
                            button.AddLine(105,452,105,498);
                            button.AddBezier(105,498,93,503,78,503,66.5f,497);
                            button.AddBezier(66.5f,497,66.9f,495,69.3f,494,70.2f,492);
                            button.AddBezier(70.2f,492,71.5f,487,74,481,73.6f,478.5f);
                            button.AddBezier(73.6f,478.5f,73,476,72.9f,474.5f,74,471);
                            button.CloseFigure();
                            Paint(g,button,lit);
                        }
                    }
                    g.Restore(shell);
                }
                using (Pen pen = new Pen(Color.FromArgb(54,58,52),1.8f)) g.DrawPath(pen,p);
            }
            Curve(g,Color.FromArgb(236,202,133),4.5f,67,492,68,488,69,484,70.4f,480);
            Curve(g,Color.FromArgb(151,116,72),1.6f,66.9f,492,67.6f,489,69.4f,484,70.4f,481);
        }

        private sealed class KeyCap
        {
            public string Name;
            public float X, Y, W;
            public PointF Center { get { return BoardPoint(X + W/2, Y + .5f); } }
        }

        private static PointF BoardPoint(float x, float y)
        {
            float u=x/16, v=y/5;
            return new PointF(122 - 10.5f*v + u*(306 + 24*v), 470.3f + 64*v + u*(17 + 1.1f*v));
        }

        private static List<KeyCap> MakeKeyboard()
        {
            List<KeyCap> caps = new List<KeyCap>();
            string[] rows = {
                "Esc 1 2 3 4 5 6 7 8 9 0 - = Del Back",
                "Tab Q W E R T Y U I O P [ ] \\ Home",
                "Caps A S D F G H J K L ; ' PgUp Enter",
                "Shift Z X C V B N M , . / RShift Up End",
                "Ctrl Win Alt Space RAlt Fn RCtrl Left Down Right"
            };
            float[][] widths = {
                new float[] {1,1,1,1,1,1,1,1,1,1,1,1,1,1,2},
                new float[] {1.5f,1,1,1,1,1,1,1,1,1,1,1,1,1.5f,1},
                new float[] {1.75f,1,1,1,1,1,1,1,1,1,1,1,1,2.25f},
                new float[] {2.25f,1,1,1,1,1,1,1,1,1,1,1.75f,1,1},
                new float[] {1.25f,1.25f,1.25f,6.25f,1.25f,1,.75f,1,1,1}
            };
            for (int row=0; row<rows.Length; ++row)
            {
                float x=0;
                string[] names=rows[row].Split(' ');
                for (int i=0; i<names.Length; ++i)
                {
                    float width=widths[row][i];
                    // The front row faces the viewer. The long space bar is at the cat's end.
                    caps.Add(new KeyCap {Name=names[i],X=16-x-width,Y=4-row,W=width});
                    x+=width;
                }
            }
            return caps;
        }

        private static KeyCap FindKey(string name, float target)
        {
            switch ((name ?? "").ToUpperInvariant())
            {
                case "BKSP": case "BACKSPACE": name="Back"; break;
                case "CONTROL": name="Ctrl"; break;
                case "CAPSLOCK": name="Caps"; break;
                case "DELETE": name="Del"; break;
                case "RETURN": name="Enter"; break;
                case " ": name="Space"; break;
                case "←": name="Left"; break;
                case "→": name="Right"; break;
                case "↑": name="Up"; break;
                case "↓": name="Down"; break;
            }
            if (target<270)
            {
                if (name=="Shift") name="RShift";
                if (name=="Alt") name="RAlt";
                if (name=="Ctrl") name="RCtrl";
            }
            KeyCap nearest=Keys[0];
            float best=Single.MaxValue;
            foreach (KeyCap key in Keys)
            {
                if (String.Equals(key.Name,name,StringComparison.OrdinalIgnoreCase)) return key;
                float distance=Math.Abs(key.Center.X-target) + Math.Abs(key.Y-2)*2.5f;
                if (distance<best) { nearest=key; best=distance; }
            }
            return nearest;
        }

        internal static PointF KeyTarget(string label,float logicalX)
        {
            return FindKey(label,(logicalX-OffsetX)/Scale).Center;
        }

        private static GraphicsPath KeyPath(KeyCap key)
        {
            float x0=key.X+.04f, x1=key.X+key.W-.04f, y0=key.Y+.025f, y1=key.Y+.87f;
            float h=.15f, v=.22f;
            GraphicsPath p=new GraphicsPath();
            p.AddBezier(BoardPoint(x0,y0+v),BoardPoint(x0,y0),BoardPoint(x0,y0),BoardPoint(x0+h,y0));
            p.AddBezier(BoardPoint(x1-h,y0),BoardPoint(x1,y0),BoardPoint(x1,y0),BoardPoint(x1,y0+v));
            p.AddBezier(BoardPoint(x1,y1-v),BoardPoint(x1,y1),BoardPoint(x1,y1),BoardPoint(x1-h,y1));
            p.AddBezier(BoardPoint(x0+h,y1),BoardPoint(x0,y1),BoardPoint(x0,y1),BoardPoint(x0,y1-v));
            p.CloseFigure();
            return p;
        }

        private static Bitmap PaintKeyboard()
        {
            Bitmap bitmap=new Bitmap((int)BoardBounds.Width*2,(int)BoardBounds.Height*2,PixelFormat.Format32bppPArgb);
            using (Graphics g=Graphics.FromImage(bitmap))
            {
                g.ScaleTransform(2,2);
                g.TranslateTransform(-BoardBounds.Left,-BoardBounds.Top);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using (GraphicsPath shell=new GraphicsPath())
                {
                    shell.AddBezier(121,471, 117,471, 113,475, 112,480);
                    shell.AddLine(112,480,100,534);
                    shell.AddBezier(100,534,98,543,98,551,106,552);
                    shell.AddLine(106,552,451,572);
                    shell.AddBezier(451,572,458,573,457,566,455,550);
                    shell.AddLine(455,550,436,495);
                    shell.AddBezier(436,495,435,491,432,490,425,488);
                    shell.CloseFigure();
                    Paint(g,shell,Color.FromArgb(31,33,28));
                }
                using (GraphicsPath plate=new GraphicsPath())
                {
                    plate.AddPolygon(new PointF[] {BoardPoint(.06f,.17f),BoardPoint(15.94f,.17f),
                        BoardPoint(15.98f,4.78f),BoardPoint(.02f,4.78f)});
                    Paint(g,plate,Color.FromArgb(229,231,220));
                }
                // A shallow front wall catches light along the viewer-facing lip of each cap.
                GraphicsState caseState=g.Save();
                g.TranslateTransform(0,2.1f);
                foreach (KeyCap key in Keys)
                {
                    bool gold=key.Name=="Enter" || key.Name=="Esc";
                    using (GraphicsPath p=KeyPath(key))
                        Paint(g,p,gold ? Color.FromArgb(218,145,37) : Color.FromArgb(212,217,203));
                }
                g.Restore(caseState);
                g.TextRenderingHint=TextRenderingHint.AntiAlias;
                using (Font font=new Font(FontFamily.GenericSansSerif,3.35f,FontStyle.Regular,GraphicsUnit.Pixel))
                using (SolidBrush ink=new SolidBrush(Color.FromArgb(122,127,111)))
                using (StringFormat centered=new StringFormat())
                {
                    centered.Alignment=StringAlignment.Center;
                    centered.LineAlignment=StringAlignment.Center;
                    foreach (KeyCap key in Keys)
                    {
                        bool gold=key.Name=="Enter" || key.Name=="Esc";
                        Color cap=gold ? Color.FromArgb(246,175,47) : key.Name.Length>1 ?
                            Color.FromArgb(246,246,235) : Color.FromArgb(249,250,240);
                        using (GraphicsPath p=KeyPath(key)) Paint(g,p,cap);
                        if (key.Name=="Space") continue;
                        string legend=key.Name;
                        if (legend=="RShift" || legend=="RCtrl" || legend=="RAlt") legend=legend.Substring(1);
                        PointF center=BoardPoint(key.X+key.W*.51f,key.Y+.4f);
                        g.DrawString(legend,font,ink,center,centered);
                    }
                }
            }
            return bitmap;
        }

        private static void Highlight(Graphics g, KeyCap key, float amount)
        {
            using (GraphicsPath cap=KeyPath(key))
                Paint(g,cap,Color.FromArgb((int)(220*amount),206,231,87));
        }

        private static readonly FontFamily LabelFace=new FontFamily("Segoe UI Semibold");

        private static void DrawLabel(Graphics g, string label,float centerX, float life)
        {
            int alpha=(int)(255*Math.Min(1,life*3.2f));
            using (GraphicsPath letters=new GraphicsPath())
            {
                // DrawString hinting at desktop DPI can give stepped edges after
                // a subsequent pet-scale transform. Rasterize the glyph outlines
                // directly through the same antialias pass as the keycap.
                letters.AddString(label,LabelFace,(int)FontStyle.Regular,23f,PointF.Empty,StringFormat.GenericTypographic);
                RectangleF inkBounds=letters.GetBounds();
                float width=Math.Max(41,(float)Math.Ceiling(inkBounds.Width)+16);
                float x=Math.Max(45,Math.Min(460-width,centerX-width/2)), y=411+life*3;
                if (String.Equals(label,"Space",StringComparison.OrdinalIgnoreCase)) y-=33;
                using (GraphicsPath cap=new GraphicsPath())
                {
                    float d=17;
                    cap.AddArc(x,y,d,d,180,90); cap.AddArc(x+width-d,y,d,d,270,90);
                    cap.AddArc(x+width-d,y+32-d,d,d,0,90); cap.AddArc(x,y+32-d,d,d,90,90);
                    cap.CloseFigure();
                    Paint(g,cap,Color.FromArgb(alpha,248,248,244));
                    using (Pen border=new Pen(Color.FromArgb(alpha,49,48,45),1.8f)) g.DrawPath(border,cap);
                }
                using (Matrix place=new Matrix())
                {
                    place.Translate(x+(width-inkBounds.Width)/2-inkBounds.Left,
                        y+(32-inkBounds.Height)/2-inkBounds.Top);
                    letters.Transform(place);
                    Paint(g,letters,Color.FromArgb(alpha,27,26,26));
                }
            }
        }
    }
}
