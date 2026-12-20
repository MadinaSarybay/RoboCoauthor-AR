using UnityEngine;

namespace RobotCoauthor
{
    /// <summary>
    /// Материал для 3D-фигур (аватар, маркеры). Материал примитивов по умолчанию на URP в сборке розовый,
    /// поэтому берём URP/Lit из Resources/RC_Lit.mat (его сам создаёт редакторный скрипт RCMaterialBootstrap).
    /// </summary>
    public static class RCMaterials
    {
        static Material lit;

        public static Material Lit
        {
            get
            {
                if (lit != null) return lit;
                lit = Resources.Load<Material>("RC_Lit");
                if (lit == null)
                {
                    var sh = Shader.Find("Universal Render Pipeline/Lit");
                    if (sh == null) sh = Shader.Find("Universal Render Pipeline/Simple Lit");
                    if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
                    if (sh != null) lit = new Material(sh);
                }
                if (lit == null && SheetSpace.I != null && SheetSpace.I.lineMaterial != null) lit = SheetSpace.I.lineMaterial;
                return lit;
            }
        }

        /// <summary>Новый экземпляр с цветом (и _BaseColor для URP).</summary>
        public static Material Colored(Material fallback, Color c)
        {
            var src = Lit != null ? Lit : fallback;
            var m = new Material(src) { color = c };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            return m;
        }
    }
}
