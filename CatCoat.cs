using System;

namespace KeyboardCat
{
    internal sealed class CatCoat
    {
        public readonly string Id, Name;
        internal readonly Lazy<CoatDrawing> Drawing;

        private CatCoat(string id, string name)
        {
            Id = id; Name = name;
            if (id != "black") Drawing = new Lazy<CoatDrawing>(() => new CoatDrawing(id));
        }

        public static readonly CatCoat Black = new CatCoat("black","黑猫");
        public static readonly CatCoat Ragdoll = new CatCoat("ragdoll","布偶");
        public static readonly CatCoat White = new CatCoat("white","白猫");
        public static readonly CatCoat Calico = new CatCoat("calico","三花");
        public static readonly CatCoat Siamese = new CatCoat("siamese","暹罗");
        public static readonly CatCoat Sphynx = new CatCoat("sphynx","斯芬克斯");
        public static readonly CatCoat[] All = {Black,Ragdoll,White,Calico,Siamese,Sphynx};
    }
}
