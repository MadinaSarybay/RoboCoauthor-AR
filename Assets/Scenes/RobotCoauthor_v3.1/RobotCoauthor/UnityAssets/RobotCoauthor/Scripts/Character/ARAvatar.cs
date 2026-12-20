using UnityEngine;

namespace RobotCoauthor
{
    public enum AvatarMood { Idle, ChildTurn, RobotTurn, LookThere, Praise, Sleep }

    /// <summary>
    /// 3D-персонаж (мультяшный робот) рядом с листом. Собирается из примитивов прямо при запуске: ничего не нужно скачивать.
    /// Заменяет физическую голову ESP32: делает то же, что CharacterHead (взгляд, эмоция), плюс жесты.
    /// Состояния (предсказуемые, без случайной речи):
    ///   Idle       — ждёт, дышит, моргает, смотрит на ребёнка;
    ///   ChildTurn  — «твой ход»: смотрит на ребёнка, рукой показывает на лист, кивает;
    ///   RobotTurn  — «мой ход»: смотрит на перо Dobot, антенна мигает;
    ///   LookThere  — «смотри туда» (приглашение к совместному вниманию): поворачивает голову и показывает рукой на цель;
    ///   Praise     — «молодец»: подпрыгивает, руки вверх, глаза-улыбки;
    ///   Sleep      — пауза/СТОП: глаза закрыты, голова опущена.
    /// Смена состояния пишется в лог (avatar_state) — для разметки видео.
    /// На ноутбуке (камера сверху) персонаж «стоит» в плоскости экрана лицом к зрителю, на планшете — стоит на столе.
    /// </summary>
    public class ARAvatar : MonoBehaviour
    {
        public SessionManager session;
        public CharacterHead head;
        public RobotController robot;
        public Camera cam;
        [Tooltip("Любой материал проекта: от него берутся только шейдер и настройки (обычно материал по умолчанию)")]
        public Material baseMaterial;
        [Tooltip("Где стоит персонаж, мм листа: правее листа, примерно посередине")]
        public Vector2 placeMm = new Vector2(-1f, -1f);
        [Tooltip("Рост персонажа, м (на планшете ≈ 9 см)")]
        public float height = 0.09f;
        [Tooltip("Сколько секунд хвалит после хода ребёнка")]
        public float praiseSeconds = 1.8f;

        public AvatarMood Mood { get; private set; } = AvatarMood.Idle;

        Transform root, rig, body, headT, faceT, eyeL, eyeR, mouth, armL, armR, antennaBall;
        Material antennaMat;
        Vector3 eyeLBase, eyeRBase;
        bool built;
        float praiseUntil, blinkT = -1f, nextBlink = 2f;
        Turn lastTurn = Turn.None;
        int lastStep = -1;

        static readonly Color Purple = new Color(0.52f, 0.36f, 0.92f);
        static readonly Color DarkPurple = new Color(0.36f, 0.22f, 0.70f);
        static readonly Color Screen = new Color(0.07f, 0.09f, 0.20f);
        static readonly Color Eye = new Color(0.40f, 0.95f, 0.86f);
        static readonly Color Yellow = new Color(1f, 0.80f, 0.27f);
        static readonly Color Busy = new Color(1f, 0.35f, 0.25f);

        void Update()
        {
            var sheet = SheetSpace.I;
            if (sheet == null || !sheet.IsPlaced) { if (root != null) root.gameObject.SetActive(false); return; }
            if (!built) Build();
            root.gameObject.SetActive(true);
            PlaceRoot(sheet);
            UpdateMood();
            Animate();
        }

        // ---------------- сборка ----------------
        void Build()
        {
            built = true;
            if (Object.FindAnyObjectByType<Light>() == null)
            {
                var l = new GameObject("Avatar Light").AddComponent<Light>();
                l.type = LightType.Directional;
                l.intensity = 1.1f;
                l.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
            }
            float s = height / 0.09f; // все размеры ниже для роста 9 см
            root = new GameObject("ARAvatar").transform;
            root.SetParent(SheetSpace.I.transform, false);
            rig = new GameObject("Rig").transform; // всё тело внутри: прыжки и дыхание двигают только его
            rig.SetParent(root, false);

            body = Part(PrimitiveType.Capsule, rig, "Body", new Vector3(0, 0.032f, 0), new Vector3(0.042f, 0.024f, 0.036f), Purple, s);
            Part(PrimitiveType.Sphere, rig, "Belly", new Vector3(0, 0.030f, 0.016f), new Vector3(0.014f, 0.014f, 0.008f), Yellow, s);
            Part(PrimitiveType.Sphere, rig, "FootL", new Vector3(-0.011f, 0.005f, 0.004f), new Vector3(0.016f, 0.010f, 0.020f), DarkPurple, s);
            Part(PrimitiveType.Sphere, rig, "FootR", new Vector3(0.011f, 0.005f, 0.004f), new Vector3(0.016f, 0.010f, 0.020f), DarkPurple, s);

            armL = Pivot(rig, "ArmL", new Vector3(-0.024f, 0.045f, 0), s);
            Part(PrimitiveType.Capsule, armL, "Arm", new Vector3(0, -0.012f, 0), new Vector3(0.010f, 0.012f, 0.010f), DarkPurple, s);
            Part(PrimitiveType.Sphere, armL, "Hand", new Vector3(0, -0.025f, 0), new Vector3(0.011f, 0.011f, 0.011f), Yellow, s);
            armR = Pivot(rig, "ArmR", new Vector3(0.024f, 0.045f, 0), s);
            Part(PrimitiveType.Capsule, armR, "Arm", new Vector3(0, -0.012f, 0), new Vector3(0.010f, 0.012f, 0.010f), DarkPurple, s);
            Part(PrimitiveType.Sphere, armR, "Hand", new Vector3(0, -0.025f, 0), new Vector3(0.011f, 0.011f, 0.011f), Yellow, s);

            headT = Pivot(rig, "Head", new Vector3(0, 0.060f, 0), s);
            Part(PrimitiveType.Sphere, headT, "Skull", new Vector3(0, 0.010f, 0), new Vector3(0.056f, 0.044f, 0.046f), Purple, s);
            Part(PrimitiveType.Cylinder, headT, "EarL", new Vector3(-0.029f, 0.010f, 0), new Vector3(0.012f, 0.004f, 0.012f), Yellow, s).localRotation = Quaternion.Euler(0, 0, 90);
            Part(PrimitiveType.Cylinder, headT, "EarR", new Vector3(0.029f, 0.010f, 0), new Vector3(0.012f, 0.004f, 0.012f), Yellow, s).localRotation = Quaternion.Euler(0, 0, 90);
            Part(PrimitiveType.Cylinder, headT, "Stick", new Vector3(0, 0.036f, 0), new Vector3(0.002f, 0.005f, 0.002f), DarkPurple, s);
            antennaBall = Part(PrimitiveType.Sphere, headT, "AntennaBall", new Vector3(0, 0.043f, 0), new Vector3(0.008f, 0.008f, 0.008f), Yellow, s);
            antennaMat = antennaBall.GetComponent<Renderer>().material;
            faceT = Part(PrimitiveType.Sphere, headT, "Face", new Vector3(0, 0.009f, 0.017f), new Vector3(0.042f, 0.030f, 0.014f), Screen, s);
            eyeL = Part(PrimitiveType.Sphere, headT, "EyeL", new Vector3(-0.009f, 0.012f, 0.0235f), new Vector3(0.008f, 0.010f, 0.004f), Eye, s);
            eyeR = Part(PrimitiveType.Sphere, headT, "EyeR", new Vector3(0.009f, 0.012f, 0.0235f), new Vector3(0.008f, 0.010f, 0.004f), Eye, s);
            mouth = Part(PrimitiveType.Capsule, headT, "Mouth", new Vector3(0, 0.002f, 0.0235f), new Vector3(0.004f, 0.006f, 0.003f), Eye, s);
            mouth.localRotation = Quaternion.Euler(0, 0, 90);
            eyeLBase = eyeL.localScale; eyeRBase = eyeR.localScale;
        }

        Transform Pivot(Transform parent, string name, Vector3 pos, float s)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos * s;
            return t;
        }

        Transform Part(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 size, Color color, float s)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col); // персонаж не мешает рисовать пальцем
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = pos * s;
            t.localScale = size * s;
            var r = go.GetComponent<Renderer>();
            var m = new Material(baseMaterial != null ? baseMaterial : (RCMaterials.Lit != null ? RCMaterials.Lit : r.sharedMaterial));
            m.color = color;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.35f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.35f);
            r.material = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return t;
        }

        // ---------------- где стоит ----------------
        void PlaceRoot(SheetSpace sheet)
        {
            var mm = placeMm.x < 0f ? new Vector2(sheet.WidthMm + 45f, sheet.HeightMm * 0.30f) : placeMm;
            if (SheetPlacer.DesktopMode && cam != null)
            {
                // камера сверху: персонаж «встаёт» в плоскости экрана, лицом к зрителю
                root.position = sheet.ToWorld(mm, 0f) - cam.transform.forward * 0.03f;
                root.rotation = Quaternion.LookRotation(-cam.transform.forward, cam.transform.up);
            }
            else
            {
                // AR: стоит на столе справа от листа, лицом к ребёнку (к краю листа y = 0), чуть повёрнут к листу
                root.localPosition = SheetSpace.Local(mm, 0f);
                root.localRotation = Quaternion.Euler(0f, 180f + 25f, 0f);
            }
        }

        // ---------------- что сейчас ----------------
        void UpdateMood()
        {
            var step = session != null ? session.Current : null;
            var turn = session != null ? session.Turn : Turn.None;

            // похвала сразу после хода ребёнка
            if (lastTurn == Turn.Child && turn != Turn.Child) praiseUntil = Time.time + praiseSeconds;
            lastTurn = turn;

            AvatarMood m;
            if (session == null || session.Stopped) m = AvatarMood.Sleep;
            else if (session.Finished || (step != null && step.kind == StepKind.Reward) || Time.time < praiseUntil) m = AvatarMood.Praise;
            else if (turn == Turn.Child || session.WaitingForChild) m = AvatarMood.ChildTurn;
            else if (turn == Turn.Robot || (robot != null && robot.IsBusy)) m = AvatarMood.RobotTurn;
            else if (step != null && step.isBid && head != null && head.CurrentLook != "child") m = AvatarMood.LookThere;
            else m = AvatarMood.Idle;

            int idx = session != null ? session.CurrentIndex : -1;
            if (m != Mood || idx != lastStep)
            {
                if (m != Mood) SessionLogger.I?.Event("avatar_state", m.ToString());
                Mood = m;
                lastStep = idx;
            }
        }

        // ---------------- движение ----------------
        void Animate()
        {
            float t = Time.time, dt = Time.deltaTime, k = 1f - Mathf.Exp(-dt * 8f);
            var up = root.up;

            // тело: дыхание, прыжки при похвале, лёгкий наклон к листу в свой ход
            float hop = Mood == AvatarMood.Praise ? Mathf.Abs(Mathf.Sin(t * 7f)) * height * 0.12f : Mathf.Sin(t * 2f) * height * 0.012f;
            rig.localPosition = Vector3.up * hop;

            // голова: куда смотрит
            Vector3 target = LookTarget();
            var dir = target - headT.position;
            var want = dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir, up) : root.rotation;
            want = Quaternion.RotateTowards(root.rotation, want, 70f); // шея не крутится больше 70°
            if (Mood == AvatarMood.Sleep) want = root.rotation * Quaternion.Euler(25f, 0f, 0f);
            if (Mood == AvatarMood.ChildTurn) want *= Quaternion.Euler(Mathf.Sin(t * 4f) * 6f, 0f, 0f); // кивает: «давай!»
            if (Mood == AvatarMood.Praise) want *= Quaternion.Euler(0f, 0f, Mathf.Sin(t * 6f) * 10f);
            headT.rotation = Quaternion.Slerp(headT.rotation, want, k);

            // руки
            Vector3 point = PointTarget();
            switch (Mood)
            {
                case AvatarMood.ChildTurn:
                case AvatarMood.LookThere:
                {
                    bool left = Vector3.Dot(point - root.position, root.right) < 0f;
                    Aim(left ? armL : armR, (point - (left ? armL : armR).position).normalized, k);
                    Aim(left ? armR : armL, -up, k);
                    break;
                }
                case AvatarMood.Praise:
                    Aim(armL, (up - root.right * 0.5f + root.right * Mathf.Sin(t * 9f) * 0.2f).normalized, k);
                    Aim(armR, (up + root.right * 0.5f + root.right * Mathf.Sin(t * 9f + 1f) * 0.2f).normalized, k);
                    break;
                case AvatarMood.RobotTurn:
                    Aim(armL, (-up + root.forward * 0.6f).normalized, k);
                    Aim(armR, (-up + root.forward * 0.6f).normalized, k);
                    break;
                default:
                    Aim(armL, (-up - root.right * 0.15f).normalized, k);
                    Aim(armR, (-up + root.right * 0.15f).normalized, k);
                    break;
            }

            // глаза: моргание, улыбка, сон
            float eyeY = 1f, eyeLift = 0f;
            if (Mood == AvatarMood.Sleep) eyeY = 0.15f;
            else
            {
                if (blinkT < 0f && t > nextBlink) blinkT = 0f;
                if (blinkT >= 0f)
                {
                    blinkT += dt;
                    eyeY = Mathf.Lerp(1f, 0.12f, 1f - Mathf.Abs(blinkT / 0.08f - 1f));
                    if (blinkT > 0.16f) { blinkT = -1f; nextBlink = t + Random.Range(2.2f, 4.5f); eyeY = 1f; }
                }
                if (Mood == AvatarMood.Praise || Mood == AvatarMood.ChildTurn) { eyeY = Mathf.Min(eyeY, 0.45f); eyeLift = 0.002f; }
                if (Mood == AvatarMood.LookThere) eyeY *= 1.15f; // удивлённо-внимательный взгляд
            }
            eyeL.localScale = Vector3.Scale(eyeLBase, new Vector3(1f, eyeY, 1f));
            eyeR.localScale = Vector3.Scale(eyeRBase, new Vector3(1f, eyeY, 1f));
            float s = height / 0.09f;
            eyeL.localPosition = new Vector3(-0.009f, 0.012f + eyeLift, 0.0235f) * s;
            eyeR.localPosition = new Vector3(0.009f, 0.012f + eyeLift, 0.0235f) * s;

            // рот: улыбка шире при похвале, «говорит», пока видна реплика
            bool talking = session != null && !string.IsNullOrEmpty(session.CurrentSayKey) && Mood != AvatarMood.ChildTurn;
            float mw = Mood == AvatarMood.Praise ? 1.6f : Mood == AvatarMood.Sleep ? 0.6f : 1f;
            float mh = talking ? 1f + Mathf.Abs(Mathf.Sin(t * 11f)) * 1.2f : 1f;
            mouth.localScale = new Vector3(0.004f * mh, 0.006f * mw, 0.003f) * s;

            // антенна: мигает, пока Dobot рисует
            if (antennaMat != null)
            {
                Color c = Mood == AvatarMood.RobotTurn ? Color.Lerp(Yellow, Busy, 0.5f + 0.5f * Mathf.Sin(t * 10f))
                        : Mood == AvatarMood.Sleep ? new Color(0.6f, 0.6f, 0.65f) : Yellow;
                antennaMat.color = c;
                if (antennaMat.HasProperty("_BaseColor")) antennaMat.SetColor("_BaseColor", c);
            }
        }

        void Aim(Transform arm, Vector3 dirWorld, float k)
        {
            // в покое рука висит вниз (локальная −Y); поворачиваем так, чтобы −Y смотрела на dirWorld
            var want = Quaternion.FromToRotation(-root.up, dirWorld) * root.rotation;
            arm.rotation = Quaternion.Slerp(arm.rotation, want, k);
        }

        Vector3 LookTarget()
        {
            var sheet = SheetSpace.I;
            string look = head != null ? head.CurrentLook : "child";
            switch (Mood)
            {
                case AvatarMood.RobotTurn:
                    return robot != null && robot.penMarker != null ? robot.penMarker.position : sheet.ToWorld(Center(sheet));
                case AvatarMood.LookThere:
                    return PointTarget();
                case AvatarMood.ChildTurn:
                    // поочерёдно: на ребёнка → на лист (приглашение) → на ребёнка
                    return Mathf.Repeat(Time.time, 4f) < 1.4f ? PointTarget() : ChildPos();
                default:
                    return look == "sheet" || look == "pen" ? PointTarget() : ChildPos();
            }
        }

        /// <summary>Куда показывать: пунктир-подсказка текущего шага, иначе цель взгляда головы, иначе центр листа.</summary>
        Vector3 PointTarget()
        {
            var sheet = SheetSpace.I;
            var step = session != null ? session.Current : null;
            string shapeName = step == null ? null : !string.IsNullOrEmpty(step.ghost) ? step.ghost : step.drawShape;
            if (!string.IsNullOrEmpty(shapeName))
            {
                var shape = ShapeLibrary.Get(shapeName); // пунктир ребёнка или часть, которую сейчас нарисует робот
                if (shape.Count > 0) return sheet.ToWorld(Centroid(shape), 5f);
            }
            string look = head != null ? head.CurrentLook : "";
            if (look == "sun") return sheet.ToWorld(ShapeLibrary.SunCenter, 5f);
            if (look == "house") return sheet.ToWorld(new Vector2(105f, 70f), 5f);
            if (look == "pen" && robot != null && robot.penMarker != null) return robot.penMarker.position;
            return sheet.ToWorld(Center(sheet), 5f);
        }

        Vector3 ChildPos()
        {
            if (cam != null) return cam.transform.position; // на планшете камера = глаза ребёнка
            var sheet = SheetSpace.I;
            return sheet.ToWorld(new Vector2(sheet.WidthMm / 2f, -200f), 250f);
        }

        static Vector2 Center(SheetSpace s) => new Vector2(s.WidthMm / 2f, s.HeightMm / 2f);

        static Vector2 Centroid(System.Collections.Generic.List<System.Collections.Generic.List<Vector2>> strokes)
        {
            Vector2 sum = Vector2.zero; int n = 0;
            foreach (var st in strokes) foreach (var p in st) { sum += p; n++; }
            return n > 0 ? sum / n : Vector2.zero;
        }
    }
}
