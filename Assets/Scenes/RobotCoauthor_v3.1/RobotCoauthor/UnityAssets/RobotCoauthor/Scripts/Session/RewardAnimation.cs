using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RobotCoauthor
{
    /// <summary>Награда в AR: у солнца появляется лицо, над домиком пролетает птица.</summary>
    public class RewardAnimation : MonoBehaviour
    {
        public SheetDrawings drawings;

        /// <param name="sunFace">true — сценарий «Солнце и дом» (лицо у солнца); false — совместное рисование (только птица).</param>
        public void Play(bool sunFace = true)
        {
            StopAllCoroutines();
            drawings.Clear(DrawLayer.Reward);
            StartCoroutine(Run(sunFace));
        }

        public void Clear()
        {
            StopAllCoroutines();
            drawings.Clear(DrawLayer.Reward);
        }

        IEnumerator Run(bool sunFace)
        {
            if (sunFace) yield return SunFace();
            yield return Bird();
        }

        IEnumerator SunFace()
        {
            var c = ShapeLibrary.SunCenter;
            // глаза и улыбка солнца появляются по очереди
            drawings.DrawPolyline(DrawLayer.Reward, ShapeLibrary.Circle(c + new Vector2(-7f, 5f), 2f, 10), 2.5f);
            yield return new WaitForSeconds(0.3f);
            drawings.DrawPolyline(DrawLayer.Reward, ShapeLibrary.Circle(c + new Vector2(7f, 5f), 2f, 10), 2.5f);
            yield return new WaitForSeconds(0.3f);
            var smile = new List<Vector2>();
            for (int i = 0; i <= 12; i++)
            {
                float a = Mathf.Lerp(200f, 340f, i / 12f) * Mathf.Deg2Rad;
                smile.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 10f);
            }
            drawings.DrawPolyline(DrawLayer.Reward, smile, 2.5f);
        }

        IEnumerator Bird()
        {
            float w = SheetSpace.I != null ? SheetSpace.I.WidthMm : 148f;
            float h = SheetSpace.I != null ? SheetSpace.I.HeightMm : 210f;
            // птица летит слева направо над домиком
            var bird = drawings.NewLine(DrawLayer.Reward, 2.5f);
            bird.positionCount = 5;
            float t = 0f;
            while (t < 4f)
            {
                t += Time.deltaTime;
                float x = Mathf.Lerp(w * 0.1f, w * 0.9f, t / 4f);
                float y = h * 0.8f + Mathf.Sin(t * 2f) * 5f;
                float flap = 4f + Mathf.Sin(t * 12f) * 3f;
                var pts = new[]
                {
                    new Vector2(x - 10f, y + flap), new Vector2(x - 5f, y + 2f), new Vector2(x, y),
                    new Vector2(x + 5f, y + 2f), new Vector2(x + 10f, y + flap)
                };
                for (int i = 0; i < pts.Length; i++) bird.SetPosition(i, SheetSpace.Local(pts[i], 20f));
                yield return null;
            }
        }
    }
}
