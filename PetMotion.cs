using System;
using System.Collections.Generic;
using System.Drawing;

namespace KeyboardCat
{
    internal sealed class PetMotion
    {
        // All limb coordinates use the portrait's coordinate system, including the keyboard.
        private static readonly PointF LeftRest = new PointF(215,475), RightRest = new PointF(265,477);
        private static readonly PointF LeftTucked = new PointF(200,391), RightTucked = new PointF(306,394);
        private static readonly PointF Mouse = new PointF(63,464);
        private const double MinTap = .09, LabelFade = .22, TypingRestDelay = 2.0, MouseRestDelay = 3.0;
        private const double MouseFlashTime = .055;
        private const double DozeDelay = 60, FallAsleepTime = 1.5, WakeTime = .16;
        private const double FootOutTime = .24, FootReturnTime = .29, SpaceTap = FootOutTime+.045;
        private readonly PetPose pose;
        private readonly Paw left = new Paw(LeftRest), right = new Paw(RightRest);
        private readonly List<Stroke> strokes = new List<Stroke>();
        private bool mouseOwnsLeft;
        private MouseButtonMask heldMouseButtons;
        private double leftMouseFlashUntil, rightMouseFlashUntil;
        private FootSample footFrom;
        private double footStart=-100, footDuration, footGoal, liftGoal, footArc, arcBias, recoilUntil=-100, contactUntil=-100;
        private bool followUpTap;
        private double rateWindow = -1, lastTextPress = -100, irritatedUntil = -100;
        private int olderCount, previousCount, currentCount;
        private double lastKeyboard = -100, lastMouse = -100, lastStep = -1, eyesClosed, gazeX;
        private double lastActivity = -1;
        public bool Moving { get; private set; }

        internal PetMotion(PetPose pose) { this.pose = pose; }

        private sealed class Stroke
        {
            public int Scan;
            public bool Left;
            public float LogicalX;
            public string Label;
            public PointF Target;
            public double Down, Up = double.PositiveInfinity;
            public readonly KeyBubble Bubble = new KeyBubble();
            public bool IsSpace { get { return Scan == 0x39; } }
            public double ReleaseTime { get { return Math.Max(Up, Down+(IsSpace ? SpaceTap : MinTap)); } }
            public bool Active(double now) { return now < ReleaseTime; }
        }

        private enum Place { Rest, Tucked, Key, Mouse }

        // A new key can arrive in midair. Start the next flight at the current
        // finger position and curl, including when two keys share the same paw.
        private sealed class Paw
        {
            public PointF Tip;
            public double Fold, KeyAmount, MouseAmount;
            private Place place;
            private PointF from, target;
            private double start, duration, arc, fromFold, fromKey, fromMouse;
            internal Paw(PointF rest) { from = target = Tip = rest; }

            public void Reach(Place next, PointF point, double now)
            {
                Sample(now);
                if (place == next && point == target) return;
                bool sideways = place == Place.Key && next == Place.Key;
                duration = next == Place.Mouse ? .135 : next == Place.Rest ? .19 :
                    next == Place.Tucked ? .085 : .082;
                if (place == Place.Mouse && next == Place.Key) duration = .105;
                arc = sideways ? 17 : next == Place.Mouse ? 13 : 0;
                from = Tip; fromFold = Fold; fromKey = sideways ? 0 : KeyAmount; fromMouse = MouseAmount;
                start = now; place = next; target = point;
            }

            public void Sample(double now)
            {
                double u = duration == 0 ? 1 : Math.Max(0,Math.Min(1,(now-start)/duration));
                double s = u*u*(3-2*u);
                Tip = new PointF((float)(from.X + (target.X-from.X)*s),
                    (float)(from.Y + (target.Y-from.Y)*s - arc*4*u*(1-u)));
                Fold = fromFold + ((place == Place.Tucked ? 1 : 0) - fromFold)*s;
                KeyAmount = fromKey + ((place == Place.Key ? 1 : 0) - fromKey)*s;
                MouseAmount = fromMouse + ((place == Place.Mouse ? 1 : 0) - fromMouse)*s;
            }

            public bool InFlight(double now) { return now < start+duration; }
        }

        internal void Key(int scan, string label, float physicalX, bool down, double now)
        {
            NoteActivity(now);
            int index = strokes.FindIndex(k => k.Scan == scan);
            if (!down)
            {
                if (index < 0 || !double.IsPositiveInfinity(strokes[index].Up)) return;
                strokes[index].Up = now;
            }
            else
            {
                if (index >= 0)
                {
                    if (double.IsPositiveInfinity(strokes[index].Up)) return;
                    strokes.RemoveAt(index);
                }
                // The miniature keyboard faces the cat. Its O/P side is on screen left.
                bool screenLeft = physicalX >= .5f || label == "Y" || label == "H";
                float logicalX = 80 + (1-physicalX)*240;
                PointF keyCenter = PetArt.KeyTarget(label,logicalX);
                // The edge of the pad lands on the key. Its rounded palm sits
                // behind that contact, as seen from the front of the keyboard.
                PointF point = new PointF(keyCenter.X-(screenLeft ? 13 : 8),
                    keyCenter.Y-(screenLeft ? 14 : 10));
                var k = new Stroke { Scan=scan, Label=label, LogicalX=logicalX,
                    Target=point, Left=screenLeft, Down=now };
                k.Bubble.Label=label; k.Bubble.X=keyCenter.X;
                strokes.Add(k);
                if (IsTextKey(scan,label))
                {
                    UpdateRate(now);
                    if (rateWindow < 0) rateWindow=now;
                    currentCount++;
                    lastTextPress=now;
                }
                if (k.IsSpace)
                {
                    // A rapid second stroke lifts just off the cap before
                    // landing again, even if the preceding return is underway.
                    if (footGoal>0) followUpTap=true;
                    else if (SampleFoot(now).Reach>.79) recoilUntil=now+.06;
                }
                else
                {
                    gazeX = Math.Max(-1, Math.Min(1, (point.X - 254)/126.0));
                    if (screenLeft) mouseOwnsLeft = false;
                }
            }
            if (scan != 0x39) lastKeyboard = now;
            ChooseTargets(now);
        }

        private static bool IsTextKey(int scan,string label)
        {
            return (scan>=0x02 && scan<=0x0D) || (scan>=0x10 && scan<=0x1B) ||
                (scan>=0x1E && scan<=0x29) || (scan>=0x2B && scan<=0x35) ||
                scan==0x39 || scan==0x56 || (label.StartsWith("Num",StringComparison.Ordinal) &&
                label.Length>3 && label!="NumEnter");
        }

        // Only the number of physical presses in each second is needed.
        private void UpdateRate(double now)
        {
            if (rateWindow<0) return;
            if (now-lastTextPress>1.25)
            {
                rateWindow=-1;
                olderCount=previousCount=currentCount=0;
                return;
            }
            while (now-rateWindow>=1-1e-8)
            {
                if (olderCount>=4 && previousCount>=4 && currentCount>=4 &&
                    olderCount+previousCount+currentCount>=18)
                    irritatedUntil=lastTextPress+1.15;
                olderCount=previousCount;
                previousCount=currentCount;
                currentCount=0;
                rateWindow+=1;
            }
        }

        private struct FootSample
        {
            public double Reach, Lift, ReachSpeed, LiftSpeed;
        }

        private void SetFoot(bool extend,double now)
        {
            // At most one next tap is held during flight. A fast stream can
            // never indefinitely postpone a landing or queue a trail of kicks.
            if (followUpTap && footGoal==1 && now>=footStart+footDuration+.02)
            {
                followUpTap=false;
                recoilUntil=now+.06;
            }
            bool recoil=now<recoilUntil;
            bool landingFromRecoil=footGoal==.89 && !recoil;
            double target=recoil ? .89 : extend || followUpTap || landingFromRecoil || now<contactUntil ? 1 : 0;
            double height=recoil ? .26 : 0;
            if (target==footGoal && height==liftGoal) return;
            footFrom=SampleFoot(now);
            double distance=Math.Abs(target-footFrom.Reach);
            double span=Math.Max(distance,.55*Math.Abs(height-footFrom.Lift));
            footDuration=recoil ? .06 : landingFromRecoil ? .073 :
                .085+((target==1 ? FootOutTime : FootReturnTime)-.085)*Math.Sqrt(Math.Min(1,span));
            footStart=now;
            footGoal=target; liftGoal=height;
            // The reach clears the deck higher than the return. On release
            // the toes spring up early, then settle back into the haunch.
            footArc=(recoil || landingFromRecoil ? 0 : target==1 ? 1 : .68)*distance*Math.Max(0,1-footFrom.Lift);
            arcBias=target==1 ? .25 : .56;
            if (landingFromRecoil) contactUntil=now+footDuration+.028;
        }

        private FootSample SampleFoot(double now)
        {
            if (footDuration<=0 || now>=footStart+footDuration)
                return new FootSample { Reach=footGoal,Lift=liftGoal };
            double u=Math.Max(0,(now-footStart)/footDuration), v=1-u;
            double ease=u*u*(3-2*u), easeRate=6*u*v/footDuration;
            // Hermite interpolation retains the current position and velocity
            // when another press reverses the foot in flight.
            double carry=footDuration*u*v*v, carryRate=v*(1-3*u);
            double hump=16*u*u*v*v, skew=1+arcBias*(1-2*u);
            double humpRate=(32*u*v*(1-2*u)*skew-2*arcBias*hump)/footDuration;
            return new FootSample {
                Reach=footFrom.Reach+(footGoal-footFrom.Reach)*ease+footFrom.ReachSpeed*carry,
                ReachSpeed=(footGoal-footFrom.Reach)*easeRate+footFrom.ReachSpeed*carryRate,
                Lift=footFrom.Lift+(liftGoal-footFrom.Lift)*ease+footFrom.LiftSpeed*carry+footArc*hump*skew,
                LiftSpeed=(liftGoal-footFrom.Lift)*easeRate+footFrom.LiftSpeed*carryRate+footArc*humpRate
            };
        }

        internal void MouseMove(double now)
        {
            ReachForMouse(now, now);
        }

        internal void ReachForMouse(double movedAt, double now)
        {
            // The paw can start a little later when the pointer enters the pet.
            // Count the three-second return from the actual pointer movement.
            lastActivity = Math.Max(lastActivity, movedAt);
            lastMouse = movedAt;
            if (!strokes.Exists(k => !k.IsSpace && k.Left && k.Active(now))) mouseOwnsLeft = true;
            ChooseTargets(now);
        }

        internal void MouseButton(MouseButtonMask held, MouseButtonMask pressed, double now)
        {
            NoteActivity(now);
            lastMouse = now;
            heldMouseButtons = held;
            if ((pressed & (MouseButtonMask.Left | MouseButtonMask.Right)) != 0)
            {
                // A quick switch should show the new button, even while the old tap would still be flashing.
                leftMouseFlashUntil = (pressed & MouseButtonMask.Left) != 0 ? now + MouseFlashTime : 0;
                rightMouseFlashUntil = (pressed & MouseButtonMask.Right) != 0 ? now + MouseFlashTime : 0;
            }
            mouseOwnsLeft = held != MouseButtonMask.None || !strokes.Exists(k => !k.IsSpace && k.Left && k.Active(now));
            ChooseTargets(now);
        }

        private bool TypingAt(double now)
        {
            return now-lastKeyboard < TypingRestDelay || strokes.Exists(k => !k.IsSpace && k.Active(now));
        }

        private void ChooseTargets(double now)
        {
            if (heldMouseButtons == MouseButtonMask.None && now-lastMouse >= MouseRestDelay) mouseOwnsLeft = false;
            bool typing = TypingAt(now);
            bool space = false;
            Stroke lk = null, rk = null;
            foreach (Stroke k in strokes)
            {
                if (!k.Active(now)) continue;
                if (k.IsSpace) space=true;
                else if (k.Left) lk=k;
                else rk=k;
            }
            SetFoot(space,now);
            if (mouseOwnsLeft) left.Reach(Place.Mouse,Mouse,now);
            else AimPaw(left,lk,typing,LeftTucked,LeftRest,now);
            AimPaw(right,rk,typing,RightTucked,RightRest,now);
            if (lk != null && !mouseOwnsLeft) { pose.LeftKey=lk.Label; pose.LeftX=lk.LogicalX; }
            if (rk != null) { pose.RightKey=rk.Label; pose.RightX=rk.LogicalX; }
        }

        private static void AimPaw(Paw paw, Stroke key, bool typing, PointF tucked, PointF rest, double now)
        {
            if (key != null) paw.Reach(Place.Key,key.Target,now);
            else if (typing) paw.Reach(Place.Tucked,tucked,now);
            else paw.Reach(Place.Rest,rest,now);
        }

        internal void NoteActivity(double now)
        {
            lastActivity = now;
        }

        private void UpdateDozing(double now, double dt, bool engaged)
        {
            if (lastActivity < 0 || engaged) NoteActivity(now);
            double elapsed = now - lastActivity - DozeDelay;
            if (elapsed > 0)
            {
                double t = Math.Min(1, elapsed / FallAsleepTime);
                pose.Dozing = t*t*(3-2*t);
                pose.DozeTime = elapsed;
            }
            else if (pose.Dozing > 0)
            {
                pose.Dozing = Math.Max(0, pose.Dozing - dt/WakeTime);
                // Keep the letters on their current path during the short wake-up.
                pose.DozeTime = pose.Dozing > 0 ? pose.DozeTime + dt : 0;
            }
        }

        internal void Step(double now, double pointerX, double pointerY, bool petting, bool showLabels)
        {
            double dt = lastStep < 0 ? 1.0/60 : Math.Max(0,now-lastStep);
            lastStep = now;
            // Fully released keys have only a short optical afterimage.
            pose.Bubbles.Clear();
            bool engaged = petting || heldMouseButtons != MouseButtonMask.None;
            for (int i=0; i<strokes.Count; i++)
            {
                Stroke k = strokes[i];
                if (double.IsPositiveInfinity(k.Up)) engaged = true;
                double life = 1-Math.Max(0,now-k.ReleaseTime)/LabelFade;
                if (life <= 0) { strokes.RemoveAt(i--); continue; }
                if (showLabels) { k.Bubble.Life=life; pose.Bubbles.Add(k.Bubble); }
            }
            UpdateDozing(now,dt,engaged);
            ChooseTargets(now);
            left.Sample(now); right.Sample(now);
            FootSample foot=SampleFoot(now);
            pose.SpaceFoot=Math.Max(0,Math.Min(1,foot.Reach));
            pose.SpaceLift=Math.Max(0,Math.Min(1.1,foot.Lift));
            double press=Math.Max(0,Math.Min(1,(pose.SpaceFoot-.80)/.2-pose.SpaceLift*5));
            pose.SpacePress=press*press*(3-2*press);
            UpdateRate(now);
            double previousMood=pose.Irritation;
            bool irritated=now<irritatedUntil;
            double moodBlend=1-Math.Exp(-(irritated ? 6 : 2.2)*dt);
            pose.Irritation+=((irritated ? 1 : 0)-pose.Irritation)*moodBlend;
            if (!irritated && pose.Irritation<.002) pose.Irritation=0;
            double angularSpeed=1.8+(2*Math.PI*4.4-1.8)*(previousMood+pose.Irritation)*.5;
            pose.TailPhase=(pose.TailPhase+angularSpeed*dt)%(2*Math.PI);
            pose.Time=now; pose.LeftTip=left.Tip; pose.RightTip=right.Tip;
            pose.LeftFold=left.Fold; pose.RightFold=right.Fold;
            pose.LeftHit=left.KeyAmount; pose.RightHit=right.KeyAmount; pose.MouseHit=left.MouseAmount;
            if (pose.LeftHit < .001) pose.LeftKey="";
            if (pose.RightHit < .001) pose.RightKey="";
            bool keyboardEngaged = TypingAt(now);
            bool watchingKeys = keyboardEngaged && (!mouseOwnsLeft || lastKeyboard >= lastMouse);
            double typing = keyboardEngaged ? (watchingKeys ? 1 : .35) : 0;
            double lean = mouseOwnsLeft ? (keyboardEngaged ? (watchingKeys ? .27 : .61) : 1) : 0;
            double slow = 1-Math.Exp(-8.5*dt), fast = 1-Math.Exp(-20*dt);
            pose.Typing += (typing-pose.Typing)*slow;
            pose.Lean += (lean-pose.Lean)*slow;
            pose.MouseLeftPress = (heldMouseButtons & MouseButtonMask.Left) != 0 || now < leftMouseFlashUntil;
            pose.MouseRightPress = (heldMouseButtons & MouseButtonMask.Right) != 0 || now < rightMouseFlashUntil;
            pose.LookX += ((watchingKeys ? gazeX : pointerX)-pose.LookX)*fast;
            pose.LookY += ((watchingKeys ? .95 : pointerY)-pose.LookY)*fast;
            eyesClosed += ((petting ? 1 : 0)-eyesClosed)*(1-Math.Exp(-48*dt));
            pose.Blink=eyesClosed;
            Moving = left.InFlight(now) || right.InFlight(now) || now-lastKeyboard < .4 ||
                now-lastMouse < .4 || Math.Abs(typing-pose.Typing)>.008 || Math.Abs(lean-pose.Lean)>.008 ||
                (eyesClosed > .005 && eyesClosed < .995) || (pose.Dozing > 0 && pose.Dozing < 1) || pose.Irritation>.005 ||
                now<footStart+footDuration+.04 || now<contactUntil || followUpTap;
        }

        internal void Reset()
        {
            strokes.Clear(); pose.Bubbles.Clear();
            mouseOwnsLeft = false;
            heldMouseButtons = MouseButtonMask.None;
            leftMouseFlashUntil = rightMouseFlashUntil = 0;
            pose.MouseLeftPress = pose.MouseRightPress = false;
            lastKeyboard = lastMouse = -100;
            lastActivity = -1;
            pose.Dozing = pose.DozeTime = 0;
            footFrom=new FootSample(); footDuration=footGoal=liftGoal=0; footStart=recoilUntil=contactUntil=-100;
            followUpTap=false;
            pose.SpaceFoot=pose.SpaceLift=pose.SpacePress=pose.Irritation=0;
            rateWindow=-1; lastTextPress=irritatedUntil=-100;
            olderCount=previousCount=currentCount=0;
            pose.LeftKey = pose.RightKey = "";
        }
    }
}
