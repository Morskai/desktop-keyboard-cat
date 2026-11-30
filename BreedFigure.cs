using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace KeyboardCat
{
    internal static partial class PetArt
    {
        internal static bool HitsIllustratedHead(PetPose pose,PointF world)
        {
            return new BreedFigure(pose,PointF.Empty).HitsHead(world);
        }

        // The illustration is kept in its own portrait coordinates. Bones move the
        // silhouette, markings and ink together, including in-between frames.
        private sealed class BreedFigure
        {
            private static readonly PointF BoardLeft=BoardPoint(0,0), BoardRight=BoardPoint(16,0);
            private static readonly PointF Seat=BoardPoint(6.5f,0);
            private static readonly double BoardAngle=Math.Atan2(BoardRight.Y-BoardLeft.Y,BoardRight.X-BoardLeft.X);
            private static readonly float BoardCos=(float)Math.Cos(BoardAngle), BoardSin=(float)Math.Sin(BoardAngle);
            private readonly PetPose pose;
            private readonly CoatDrawing art;
            private readonly float lean, typing, mood, sleep, open, cos, sin;
            private readonly HeadMotion head;
            private readonly PointF headPivot,headCenter,faceOffset;
            private readonly float throatY,shoulderY;
            private readonly PointF ruffBind,ruffTop,ruffDown,collarBind,collarTop,collarAcross;
            private readonly PointF spaceContact;
            private readonly PointF[] tailRest, tailMoved;
            private readonly float[] tailAngle;

            internal BreedFigure(PetPose pose, PointF contact)
            {
                this.pose=pose; art=pose.Coat.Drawing.Value; spaceContact=ToPortrait(contact);
                lean=(float)pose.Lean; typing=(float)pose.Typing; mood=(float)pose.Irritation;
                sleep=(float)pose.Dozing; open=(1-(float)pose.Blink)*(1-sleep);
                head=new HeadMotion(pose);
                var eyes=Mix(art.EyeCenters[0],art.EyeCenters[1],.5f);
                headPivot=art.World(eyes);
                headPivot.Y+=5.5f;
                double baseAngle=head.Roll*Math.PI/180,angle=(head.Roll+head.NodRoll)*Math.PI/180;
                cos=(float)Math.Cos(angle); sin=(float)Math.Sin(angle);
                float dx=head.X-247+(float)Math.Cos(baseAngle)*head.NodX-(float)Math.Sin(baseAngle)*head.NodY;
                float dy=head.Y-207+(float)Math.Sin(baseAngle)*head.NodX+(float)Math.Cos(baseAngle)*head.NodY;
                headCenter=new PointF(headPivot.X+BoardCos*dx+BoardSin*dy,headPivot.Y-BoardSin*dx+BoardCos*dy);
                float faceX=head.FaceX*art.FaceTravel;
                faceOffset=new PointF(BoardCos*faceX+BoardSin*head.FaceY,-BoardSin*faceX+BoardCos*head.FaceY);
                throatY=art["body"][0].Points[0].Y;
                shoulderY=(art.Shoulders[0].Y+art.Shoulders[1].Y)*.5f;
                if (pose.Coat==CatCoat.Ragdoll)
                {
                    ruffBind=art.World(new PointF(art.Origin.X,art.Neck.X));
                    ruffTop=Skull(ruffBind);
                    PointF low=Body(art.World(new PointF(art.Origin.X,art.Neck.Y)));
                    PointF axis=Direction(ruffTop,low);
                    // A long ruff hangs below the jaw even as the spine leans forward.
                    ruffDown=Direction(PointF.Empty,Mix(new PointF(-sin,cos),axis,.69f));
                }
                if (art.HasCollar)
                {
                    collarBind=art.World(art.CollarJoint);
                    collarTop=Skull(collarBind);
                    PointF sternum=Body(art.World(new PointF(art.CollarJoint.X,art.Shoulders[1].Y+35)));
                    PointF down=Direction(collarTop,sternum);
                    // A fitted necklace turns only slightly relative to the jaw. All
                    // inlays share this one rotation and cannot shear across the gold rim.
                    float acrossX=.78f*cos+.22f*down.Y, acrossY=.78f*sin-.22f*down.X;
                    collarAcross=Direction(PointF.Empty,new PointF(acrossX,acrossY));
                }
                tailRest=Array.ConvertAll(art.Spine,art.World);
                tailMoved=new PointF[tailRest.Length]; tailAngle=new float[tailRest.Length];
                BendTail();
            }

            private static float Unit(float x) { return Math.Max(0,Math.Min(1,x)); }
            private static float Smooth(float x) { x=Unit(x); return x*x*(3-2*x); }
            private static PointF Mix(PointF a,PointF b,float f)
            {
                return new PointF(a.X+(b.X-a.X)*f,a.Y+(b.Y-a.Y)*f);
            }

            // Only cat art enters this coordinate system. Contact targets arrive from
            // the stationary keyboard and mouse and must be converted the other way.
            private static GraphicsState EnterPortrait(Graphics g)
            {
                GraphicsState state=g.Save();
                g.TranslateTransform(Seat.X,Seat.Y);
                g.RotateTransform((float)(BoardAngle*180/Math.PI));
                g.TranslateTransform(-Seat.X,-Seat.Y);
                return state;
            }

            internal static PointF ToPortrait(PointF target)
            {
                float x=target.X-Seat.X,y=target.Y-Seat.Y;
                return new PointF(Seat.X+BoardCos*x+BoardSin*y,Seat.Y-BoardSin*x+BoardCos*y);
            }

            private static PointF Direction(PointF from,PointF to)
            {
                float dx=to.X-from.X,dy=to.Y-from.Y;
                float length=(float)Math.Sqrt(dx*dx+dy*dy);
                if (length<.001f) return new PointF(0,1);
                return new PointF(dx/length,dy/length);
            }

            private static GraphicsPath Outline(CoatDrawing.InkPath ink, Func<PointF,PointF> map,bool openEnd=false)
            {
                byte[] types=ink.Types;
                if (openEnd)
                {
                    types=(byte[])types.Clone();
                    types[types.Length-1]&=0x7f;
                }
                return new GraphicsPath(Array.ConvertAll(ink.Points,map.Invoke),types,FillMode.Winding);
            }

            private void Layer(Graphics g,string name,Func<PointF,PointF> map,float reach)
            {
                foreach (var ink in art[name])
                {
                    if (ink.RestEdge && reach>=.999f) continue;
                    using (GraphicsPath shape=Outline(ink,map)) ink.Paint(g,shape,art.Scale,reach);
                }
            }

            private PointF Body(PointF rest)
            {
                PointF moved=BodyPoint(rest,pose);
                float dx=moved.X-rest.X,dy=moved.Y-rest.Y;
                return new PointF(rest.X+BoardCos*dx+BoardSin*dy,rest.Y-BoardSin*dx+BoardCos*dy);
            }

            private PointF Skull(PointF w)
            {
                float dx=w.X-headPivot.X,dy=w.Y-headPivot.Y;
                return new PointF(headCenter.X+cos*dx-sin*dy,headCenter.Y+sin*dx+cos*dy);
            }

            private PointF Torso(PointF p)
            {
                PointF w=art.World(p),body=Body(w);
                if (art.HasCollar && p.Y<shoulderY+42)
                {
                    float blend=Smooth((p.Y-art.CollarJoint.Y+4)/(shoulderY+46-art.CollarJoint.Y));
                    return Mix(Collar(p),body,blend);
                }
                if (p.Y>=shoulderY) return body;
                // Only the short skin bridge under the jaw attaches to the head.
                // At the shoulder the painted fur follows the original black cat's spine.
                return Mix(Skull(w),body,Smooth((p.Y-throatY)/(shoulderY-throatY)));
            }

            private PointF HeadOutline(PointF p)
            {
                float ear=Unit((art.Ears.Y-p.Y)/(art.Ears.Y-art.Ears.X));
                p.X+=(p.X<art.Origin.X ? -1 : 1)*10*mood*ear*ear;
                p.Y+=9*mood*ear*ear;
                return Skull(art.World(p));
            }

            private PointF Face(PointF p)
            {
                PointF w=art.World(p);
                return Skull(new PointF(w.X+faceOffset.X,w.Y+faceOffset.Y));
            }

            private PointF Mask(PointF p)
            {
                // The Siamese's dark mask wraps onto the cheeks; the outer ear and
                // cheek contours remain fixed to the head drawing.
                PointF w=art.World(p);
                return Skull(new PointF(w.X+.52f*faceOffset.X,w.Y+.52f*faceOffset.Y));
            }

            private PointF Blaze(PointF p)
            {
                PointF w=art.World(p);
                float center=1-Smooth(Math.Abs(p.X-art.Origin.X)/82);
                float weight=center*Smooth((p.Y-30)/52)*(1-Smooth((p.Y-112)/56));
                return Skull(new PointF(w.X+weight*faceOffset.X,w.Y+weight*faceOffset.Y));
            }

            private PointF Ruff(PointF p)
            {
                // An overlapping tuft under the cheek lets the long fur hang from
                // the jaw. Every point on the ruff shares one length-preserving turn.
                PointF w=art.World(p);
                float x=w.X-ruffBind.X,y=w.Y-ruffBind.Y;
                return new PointF(ruffTop.X+ruffDown.Y*x+ruffDown.X*y,
                    ruffTop.Y-ruffDown.X*x+ruffDown.Y*y);
            }

            private PointF Collar(PointF p)
            {
                PointF w=art.World(p);
                float x=w.X-collarBind.X,y=w.Y-collarBind.Y;
                return new PointF(collarTop.X+collarAcross.X*x-collarAcross.Y*y,
                    collarTop.Y+collarAcross.Y*x+collarAcross.X*y);
            }

            private void BendTail()
            {
                tailMoved[0]=Torso(art.Spine[0]);
                int last=tailRest.Length-1;
                double phase=pose.TailPhase;
                float[] links=new float[last];
                for (int i=0; i<last; i++)
                {
                    float u=(i+.5f)/last;
                    double wave=.60*Math.Sin(phase+.35)+(.65+.65*u)*Math.Sin(phase-3.35*u)+.25*u*Math.Sin(2*phase-4.2*u);
                    float flex=pose.Coat==CatCoat.Ragdoll ? .77f : .94f;
                    float angle=(float)(mood*flex*wave+(1-mood)*.046*u*Math.Sin(phase-.8*u));
                    links[i]=angle;
                    float dx=tailRest[i+1].X-tailRest[i].X,dy=tailRest[i+1].Y-tailRest[i].Y;
                    tailMoved[i+1]=RotateAt(tailMoved[i],dx,dy,angle);
                }
                tailAngle[0]=links[0]; tailAngle[last]=links[last-1];
                for (int i=1;i<last;i++) tailAngle[i]=(links[i-1]+links[i])*.5f;
            }

            private static PointF RotateAt(PointF pivot,float dx,float dy,float angle)
            {
                float c=(float)Math.Cos(angle),s=(float)Math.Sin(angle);
                return new PointF(pivot.X+dx*c-dy*s,pivot.Y+dx*s+dy*c);
            }

            private PointF Tail(PointF p)
            {
                PointF w=art.World(p);
                int closest=0; float fraction=0, best=float.MaxValue;
                for (int i=0;i<tailRest.Length-1;i++)
                {
                    PointF a=tailRest[i],b=tailRest[i+1];
                    float dx=b.X-a.X,dy=b.Y-a.Y;
                    float t=Unit(((w.X-a.X)*dx+(w.Y-a.Y)*dy)/(dx*dx+dy*dy));
                    float x=w.X-a.X-t*dx,y=w.Y-a.Y-t*dy,dist=x*x+y*y;
                    if (dist<best) { closest=i; fraction=t; best=dist; }
                }
                PointF bind=Mix(tailRest[closest],tailRest[closest+1],fraction);
                PointF at=Mix(tailMoved[closest],tailMoved[closest+1],fraction);
                float angle=tailAngle[closest]+(tailAngle[closest+1]-tailAngle[closest])*fraction;
                PointF moved=RotateAt(at,w.X-bind.X,w.Y-bind.Y,angle);
                // The broad plume foreshortens as it curls past the hip.
                if (pose.Coat==CatCoat.Ragdoll) moved.X-=(moved.X-tailMoved[0].X)*.035f*mood;
                return moved;
            }

            internal void Back(Graphics g)
            {
                GraphicsState state=EnterPortrait(g);
                Layer(g,"tail",Tail,0);
                // The planted hock and belly form one silhouette. Draw the hock
                // rim behind the body so its inner edge cannot cut across the belly.
                FootEdge(g,PlantedFootInk*(1-FootTravel));
                float moving=Math.Max((float)pose.SpaceFoot,Math.Max(lean,typing));
                if (moving>.005f)
                    using (GraphicsPath body=Outline(art["body"][0],Torso,true))
                        MovingEdge(g,body,Torso(new PointF(art.Origin.X,art.Ears.X-20)),Torso(art.Foot),
                            (pose.Coat==CatCoat.White ? 1 : .69f)*moving);
                Layer(g,"body",Torso,moving);
                g.Restore(state);
            }

            private PointF FootPoint(PointF p)
            {
                PointF rest=Torso(p),sole=Torso(art.Foot);
                float t=Unit((p.Y-art.HockY)/(art.Foot.Y-art.HockY));
                float reach=(float)pose.SpaceFoot,lift=(float)pose.SpaceLift;
                float weight=Smooth(t),knee=4*t*(1-t);
                return new PointF(rest.X+weight*(spaceContact.X-sole.X)*reach+knee*(9*reach+8*lift),
                    rest.Y+weight*((spaceContact.Y-sole.Y)*reach-26*lift)-knee*6*lift);
            }

            private float FootTravel { get { return Unit((float)Math.Max(pose.SpaceFoot,pose.SpaceLift)); } }
            private float PlantedFootInk { get { return .62f*Math.Max(lean,typing); } }

            private void FootEdge(Graphics g,float weight)
            {
                if (weight<=.005f) return;
                using (GraphicsPath foot=Outline(art["foot"][0],FootPoint,true))
                    MovingEdge(g,foot,FootPoint(new PointF(art.Foot.X,art.HockY)),FootPoint(art.Foot),weight);
            }

            internal void Foot(Graphics g)
            {
                GraphicsState state=EnterPortrait(g);
                FootEdge(g,FootTravel);
                Layer(g,"foot",FootPoint,Math.Max(FootTravel,PlantedFootInk));
                g.Restore(state);
            }

            internal void Arm(Graphics g,bool left,PointF target)
            {
                GraphicsState state=EnterPortrait(g);
                int i=left ? 0 : 1;
                float side=left ? -1 : 1,fold=(float)(left ? pose.LeftFold : pose.RightFold);
                float hit=(float)(left ? pose.LeftHit : pose.RightHit),mouse=left ? (float)pose.MouseHit : 0;
                float active=Math.Max(Math.Max(typing,lean),Math.Max(fold,Math.Max(hit,mouse)));
                float brace=left ? 0 : lean*(1-Math.Max(hit,fold));
                bool exposedShoulder=pose.Coat==CatCoat.White || pose.Coat==CatCoat.Calico || pose.Coat==CatCoat.Siamese;
                PointF restFrom=art.World(art.Shoulders[i]),restTo=art.World(art.Pads[i]);
                PointF from=Torso(art.Shoulders[i]);
                PointF shift=BraceShoulder(PointF.Empty,side,typing,brace,mouse);
                from.X+=BoardCos*shift.X+BoardSin*shift.Y;
                from.Y+=-BoardSin*shift.X+BoardCos*shift.Y;
                float travel=Math.Max(fold,Math.Max(hit,mouse));
                PointF home=ToPortrait(left ? new PointF(215,475) : new PointF(265,477));
                PointF contact=ToPortrait(target);
                PointF illustratedTip=new PointF(contact.X+(1-travel)*(restTo.X-home.X),
                    contact.Y+(1-travel)*(restTo.Y-home.Y));
                float dx=illustratedTip.X-from.X,dy=illustratedTip.Y-from.Y;
                double turn=Math.Atan2(dy,dx)-Math.Atan2(restTo.Y-restFrom.Y,restTo.X-restFrom.X);
                float nx=(float)Math.Cos(turn),ny=(float)Math.Sin(turn);
                float follow=exposedShoulder ? Smooth(active) : 0;
                Func<float,float,float,PointF> sweep=null;
                PointF joint=from;
                if (follow>0)
                {
                    PointF shoulder=BraceShoulder(BodyPoint(RestShoulder(left),pose),side,typing,brace,mouse);
                    sweep=ForelegSweep(shoulder,target,side,fold,mouse,brace,Math.Max(typing,Math.Max(lean,Math.Max(hit,mouse))));
                    joint=Mix(from,ToPortrait(shoulder),follow);
                }
                target=Mix(illustratedTip,contact,follow);
                Func<PointF,PointF> map=delegate(PointF p)
                {
                    PointF w=art.World(p);
                    float t=Unit((w.Y-restFrom.Y)/(restTo.Y-restFrom.Y));
                    float offset=w.X-(restFrom.X+(restTo.X-restFrom.X)*t);
                    float extra=w.Y-(restFrom.Y+(restTo.Y-restFrom.Y)*t);
                    // Keep the coat's painted rest pose; at reach, carry its markings
                    // along exactly the same shoulder-to-paw path as the black cat.
                    PointF reference=PointF.Empty;
                    if (follow>0)
                    {
                        // On a light coat the cut end of a wide shoulder would
                        // show outside the neck. Taper only the buried end.
                        float shoulderWidth=.56f+.44f*Smooth(t/.31f);
                        reference=ToPortrait(sweep(t,offset*shoulderWidth,extra));
                        if (follow>=1) return reference;
                    }
                    offset*=1+(.16f*mouse-.18f*active+.1f*brace)*t*t;
                    float curl=(side*fold*19-7.6f*mouse)*4*t*(1-t);
                    PointF drawn=new PointF(from.X+dx*t+curl+nx*offset-ny*extra,from.Y+dy*t+ny*offset+nx*extra);
                    return follow>0 ? Mix(drawn,reference,follow) : drawn;
                };
                string layer=left ? "leftArm" : "rightArm";
                using (GraphicsPath pad=PadPath(target,travel,hit,mouse,fold))
                {
                    // Ink both silhouettes first. Their fills cover the overlap, leaving
                    // a single continuous wrist and toe outline at every contact angle.
                    if (active>.005f)
                    {
                        var baseInk=art[layer][0];
                        PointF a=map(baseInk.Points[0]),b=map(baseInk.Points[baseInk.Points.Length-1]);
                        PointF up=Direction(target,joint);
                        float round=(exposedShoulder ? 4 : 14)*active;
                        using (var cap=new GraphicsPath())
                        {
                            cap.AddBezier(a,new PointF(a.X+round*up.X,a.Y+round*up.Y),
                                new PointF(b.X+round*up.X,b.Y+round*up.Y),b);
                            cap.CloseFigure();
                            Paint(g,cap,baseInk.Fill);
                        }
                        using (GraphicsPath arm=Outline(baseInk,map,true))
                            MovingEdge(g,arm,joint,target,active,exposedShoulder);
                        if (pose.Coat==CatCoat.Calico && left)
                            DrawCalicoUnderarm(g,map,active*Smooth((joint.X-target.X)/90));
                    }
                    if (pad!=null)
                        using (var pen=new Pen(Color.FromArgb((int)(232*travel),art.PadEdge),3.15f*art.Scale))
                        {
                            pen.LineJoin=LineJoin.Round;
                            g.DrawPath(pen,pad);
                        }
                    Layer(g,layer,map,active);
                    if (art.CuffDistance>0) DrawWristCuff(g,i,map);
                    if (pad!=null) Paint(g,pad,art.PadColor);
                }
                g.Restore(state);
            }

            private void DrawCalicoUnderarm(Graphics g,Func<PointF,PointF> arm,float stretch)
            {
                if (stretch<=.001f) return;
                // The first cubic runs from the moving foreleg to the dark flank.
                var skin=art["underarm"][0];
                PointF[] p=skin.Points;
                using (var join=new GraphicsPath())
                {
                    PointF lower=arm(p[0]);
                    PointF tangent=arm(p[1]);
                    PointF upper=arm(p[5]);
                    PointF flank=Torso(p[3]);
                    join.AddBezier(lower,tangent,Torso(p[2]),flank);
                    join.AddLines(new[]{flank,Torso(p[4]),upper});
                    join.CloseFigure();
                    // Once exposed, this is solid fur. Only ease it in while the
                    // two anchors are still overlapping inside the chest.
                    Paint(g,join,Color.FromArgb((int)(255*Smooth(stretch/.12f)),skin.Fill));
                }
            }

            private void DrawWristCuff(Graphics g,int arm,Func<PointF,PointF> map)
            {
                // Measure back from the paw along the bent forearm. A metal band
                // keeps its own thickness when the mesh shortens on a tucked paw.
                PointF shoulder=art.Shoulders[arm],pad=art.Pads[arm];
                float t=1,remaining=art.CuffDistance*art.Scale;
                PointF previous=map(pad);
                for (int step=1;step<=8;step++)
                {
                    float next=1-step*.1f;
                    PointF sample=map(Mix(shoulder,pad,next));
                    float dx=sample.X-previous.X,dy=sample.Y-previous.Y;
                    float length=(float)Math.Sqrt(dx*dx+dy*dy);
                    if (length>=remaining)
                    {
                        t+=(next-t)*remaining/length;
                        break;
                    }
                    remaining-=length; t=next; previous=sample;
                }
                PointF bind=Mix(shoulder,pad,t),center=map(bind);
                PointF down=Direction(map(Mix(shoulder,pad,t-.025f)),map(Mix(shoulder,pad,t+.025f)));
                PointF cross=new PointF(down.Y,-down.X);
                PointF edge=map(new PointF(bind.X+1,bind.Y));
                float width=(edge.X-center.X)*cross.X+(edge.Y-center.Y)*cross.Y;
                width=Math.Max(.90f*art.Scale,Math.Min(1.05f*art.Scale,width));
                Layer(g,"wristCuff",p=>new PointF(center.X+cross.X*p.X*width+down.X*p.Y*art.Scale,
                    center.Y+cross.Y*p.X*width+down.Y*p.Y*art.Scale),0);
            }

            private void MovingEdge(Graphics g,GraphicsPath shape,PointF joint,PointF end,float weight,bool forearmOnly=false)
            {
                float dx=end.X-joint.X,dy=end.Y-joint.Y;
                if (Math.Abs(dx)+Math.Abs(dy)<1) return;
                Color ink=Color.FromArgb((int)(235*weight),art.OutlineColor);
                // Keep the shoulder-side cap clear, including control points behind
                // the joint. A gradient ending at the joint would wrap over the haunch.
                PointF from=new PointF(joint.X-2*dx,joint.Y-2*dy), to=new PointF(end.X+2*dx,end.Y+2*dy);
                using (var fade=new LinearGradientBrush(from,to,Color.FromArgb(0,ink),ink))
                {
                    float start=forearmOnly ? .08f : 0f, faint=forearmOnly ? .22f : .09f, full=forearmOnly ? .50f : .34f;
                    fade.Blend=new Blend { Positions=new[]{0f,(2+start)/5,(2+faint)/5,(2+full)/5,1f},Factors=new[]{0f,0f,.12f,1f,1f} };
                    using (var pen=new Pen(fade,3.2f*art.Scale))
                    {
                        pen.StartCap=pen.EndCap=LineCap.Round;
                        pen.LineJoin=LineJoin.Round;
                        g.DrawPath(pen,shape);
                    }
                }
            }

            // The joint target sits behind the key. Roll the toes forward on contact,
            // and keep their volume when the shortening foreleg folds into the chest.
            private static GraphicsPath PadPath(PointF target,float amount,float hit,float mouse,float fold)
            {
                if (amount<.02f) return null;
                float w=(17.5f+2.5f*hit+2*mouse)*amount, h=(12.5f+2*hit+1.4f*mouse)*amount;
                float x=target.X, y=target.Y+(1.4f-fold)*amount;
                var pad=new GraphicsPath();
                pad.AddBezier(x-w,y-h*.10f,x-w,y-h*.77f,x-.54f*w,y-h,x,y-h);
                pad.AddBezier(x,y-h,x+.62f*w,y-h,x+w,y-h*.59f,x+w,y+h*.04f);
                pad.AddBezier(x+w,y+h*.04f,x+w,y+h*.75f,x+w*.53f,y+h,x,y+h);
                pad.AddBezier(x,y+h,x-w*.68f,y+h,x-w,y+h*.64f,x-w,y-h*.10f);
                pad.CloseFigure();
                return pad;
            }

            private PointF EyePoint(PointF p,int i,bool pupil)
            {
                PointF c=art.EyeCenters[i],r=art.EyeRadii[i];
                float side=i==0 ? -1 : 1, dx=p.X-c.X, dy=p.Y-c.Y;
                if (pupil)
                {
                    dx=dx*(1-.28f*mood)+(float)pose.LookX*r.X*.4f;
                    dy+=(float)pose.LookY*(1+.65f*typing)*r.Y*.30f;
                }
                else
                {
                    float nose=Unit(.5f-side*dx/(2*r.X));
                    dy+=mood*Unit(.43f-dy/r.Y)*r.Y*(.42f+.68f*nose);
                }
                dx*=EyeWidth(side*head.Yaw);
                return Face(new PointF(c.X+dx,c.Y+dy*open+2*(1-open)));
            }

            private void DrawIris(Graphics g,int i)
            {
                string side=i==0 ? "left" : "right";
                if (open>.025f)
                {
                    var eye=art[side+"Eye"][0];
                    using (GraphicsPath shape=Outline(eye,p=>EyePoint(p,i,false)))
                    {
                        eye.Paint(g,shape,art.Scale,0);
                        GraphicsState saved=g.Save();
                        g.SetClip(shape,CombineMode.Intersect);
                        Layer(g,side+"Pupil",p=>EyePoint(p,i,true),0);
                        g.Restore(saved);
                    }
                }
                if (open<.24f)
                {
                    PointF c=art.EyeCenters[i];
                    float w=art.EyeRadii[i].X*.89f;
                    PointF l=Face(new PointF(c.X-w,c.Y+1)), r=Face(new PointF(c.X+w,c.Y+1));
                    PointF a=Face(new PointF(c.X-w*.52f,c.Y+6)), b=Face(new PointF(c.X+w*.52f,c.Y+6));
                    Color line=Color.FromArgb((int)(255*Unit(1-open/.24f)),art.Lid);
                    Curve(g,line,2.25f*art.Scale,l.X,l.Y,a.X,a.Y,b.X,b.Y,r.X,r.Y);
                }
            }

            internal void Head(Graphics g)
            {
                GraphicsState state=EnterPortrait(g);
                if (pose.Coat==CatCoat.Ragdoll) Layer(g,"ruff",Ruff,0);
                Layer(g,"head",HeadOutline,0);
                if (pose.Coat==CatCoat.Ragdoll) Layer(g,"blaze",Blaze,0);
                if (pose.Coat==CatCoat.Siamese) Layer(g,"mask",Mask,0);
                if (art.HasCollar) Layer(g,"collar",Collar,0);
                DrawIris(g,0); DrawIris(g,1);
                if (pose.Coat==CatCoat.Sphynx)
                {
                    Layer(g,"cheeks",Cheek,0);
                    Layer(g,"nose",Face,0);
                }
                else DrawWhiskers(g);
                g.Restore(state);
            }

            private PointF Cheek(PointF p)
            {
                int eye=p.X<art.Origin.X ? 0 : 1;
                float cx=art.EyeCenters[eye].X,side=eye==0 ? -1 : 1;
                p.X=cx+(p.X-cx)*EyeWidth(side*head.Yaw);
                // A crease lies on the cheekbone, behind the tip of the nose.
                PointF w=art.World(p);
                return Skull(new PointF(w.X+.64f*faceOffset.X,w.Y+.55f*faceOffset.Y));
            }

            internal bool HitsHead(PointF world)
            {
                PointF cursor=ToPortrait(world);
                var shapes=art["head"];
                // The ragdoll's first silhouette includes both cheeks and ears;
                // its long bib reaches down the body. The other faces use layered patches.
                int count=pose.Coat==CatCoat.Ragdoll ? 1 : shapes.Length;
                for (int i=0;i<count;i++)
                    if (!shapes[i].Fill.IsEmpty)
                        using (GraphicsPath face=Outline(shapes[i],HeadOutline))
                            if (face.IsVisible(cursor)) return true;
                return false;
            }

            // The original cubic is the front view of a curved hair. The first half
            // sits against the cheek; its outer half also bends forward in depth.
            // Rotating that fixed curve reveals the tip on one side. On the other,
            // the cheek hides the portion beyond its outermost tangent.
            private struct Whisker
            {
                private readonly PointF[] pts;
                private readonly float side,depth,turnSin,turnCos;
                internal Whisker(CoatDrawing.InkPath hair,float side,float yaw,float depthAllowance)
                {
                    pts=hair.Points; this.side=side;
                    depth=Math.Abs(pts[3].X-pts[0].X)*2.2f+depthAllowance;
                    double angle=yaw*32*Math.PI/180;
                    turnSin=(float)Math.Sin(angle); turnCos=(float)Math.Cos(angle);
                }
                internal PointF Sample(float t,bool tangent)
                {
                    float u=1-t,k=Math.Max(0,2*t-1);
                    float a,b,c,d,z;
                    if (tangent)
                    {
                        a=-3*u*u; b=3*u*u-6*u*t; c=6*u*t-3*t*t; d=3*t*t;
                        z=4*depth*k;
                    }
                    else
                    {
                        a=u*u*u; b=3*u*u*t; c=3*u*t*t; d=t*t*t;
                        z=depth*k*k;
                    }
                    float x=(b*(pts[1].X-pts[0].X)+
                        c*(pts[2].X-pts[0].X)+d*(pts[3].X-pts[0].X))*turnCos+z*turnSin;
                    float y=a*pts[0].Y+b*pts[1].Y+c*pts[2].Y+d*pts[3].Y;
                    return new PointF(tangent ? x : pts[0].X+x,y);
                }
                internal float VisibleEnd()
                {
                    if (Sample(1,true).X*side>=0) return 1;
                    float lo=.5f,hi=1;
                    for (int i=0;i<10;i++)
                    {
                        float t=(lo+hi)*.5f;
                        if (Sample(t,true).X*side>0) lo=t; else hi=t;
                    }
                    return (lo+hi)*.5f;
                }
            }

            private void AddWhiskerPiece(GraphicsPath path,Whisker hair,float t0,float t1)
            {
                float span=(t1-t0)/3;
                PointF a=hair.Sample(t0,false),b=hair.Sample(t1,false);
                PointF da=hair.Sample(t0,true),db=hair.Sample(t1,true);
                path.AddBezier(Face(a),Face(new PointF(a.X+span*da.X,a.Y+span*da.Y)),
                    Face(new PointF(b.X-span*db.X,b.Y-span*db.Y)),Face(b));
            }

            private void DrawWhiskers(Graphics g)
            {
                foreach (var ink in art["whiskers"])
                {
                    PointF root=ink.Points[0];
                    var hair=new Whisker(ink,root.X<art.Origin.X ? -1 : 1,head.Yaw,pose.Coat==CatCoat.Ragdoll ? 21 : 0);
                    float end=hair.VisibleEnd();
                    using (var path=new GraphicsPath())
                    using (var pen=new Pen(Color.FromArgb(226,ink.Stroke),ink.Width*art.Scale*.70f))
                    {
                        pen.StartCap=pen.EndCap=LineCap.Round;
                        AddWhiskerPiece(path,hair,0,.5f);
                        AddWhiskerPiece(path,hair,.5f,end);
                        g.DrawPath(pen,path);
                    }
                }
            }
        }
    }
}
