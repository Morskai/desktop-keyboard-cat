using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace KeyboardCat
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool first;
            using (var instance = new Mutex(true, @"Local\KeyboardCat.67C72365", out first))
            {
                if (!first) return;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                try
                {
                    using (var pet = new PetWindow()) Application.Run(pet);
                }
                catch (Win32Exception error)
                {
                    MessageBox.Show("启动桌面键盘猫时遇到问题。\n" + error.Message, "桌面键盘猫");
                }
            }
        }
    }

    internal sealed class PetPose
    {
        public CatCoat Coat = CatCoat.Black;
        public double Time, LookX, LookY, Blink, LeftHit, RightHit, MouseHit;
        public double Typing, Lean, LeftFold, RightFold;
        public bool MouseLeftPress, MouseRightPress;
        public double SpaceFoot, SpaceLift, SpacePress, Irritation, TailPhase;
        public double Dozing, DozeTime;
        public PointF LeftTip = new PointF(215,475), RightTip = new PointF(265,477);
        public float LeftX = 138, RightX = 245;
        public string LeftKey = "", RightKey = "";
        public readonly List<KeyBubble> Bubbles = new List<KeyBubble>();
    }

    internal sealed class KeyBubble
    {
        public string Label;
        public float X;
        public double Life;
    }
}
