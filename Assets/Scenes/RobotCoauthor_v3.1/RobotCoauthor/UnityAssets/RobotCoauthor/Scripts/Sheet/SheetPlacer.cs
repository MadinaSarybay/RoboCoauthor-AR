using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using Unity.Collections;
using Unity.XR.CoreUtils;

namespace RobotCoauthor
{
    /// <summary>
    /// Совмещает виртуальный лист с настоящим: педагог касается на экране двух нижних углов бумаги
    /// (сначала левого, потом правого, со стороны ребёнка). В редакторе лист ставится сам перед камерой.
    /// Позже это можно заменить на ArUco/Image-маркеры по углам листа.
    /// </summary>
    public class SheetPlacer : MonoBehaviour
    {
        public Camera cam;
        public ARRaycastManager raycastManager;
        public ARPlaneManager planeManager;

        public bool IsPlacing { get; private set; }
        public event Action<string> Hint;

        public static bool DesktopMode => Application.isEditor || !Application.isMobilePlatform || AppSettings.ForceNoAR;

        static readonly List<ARRaycastHit> hits = new List<ARRaycastHit>();
        int tapIndex;
        Vector3 firstCorner;
        bool wasPressed;

        System.Collections.IEnumerator Start()
        {
            if (DesktopMode)
            {
                yield return null; // даём XR Origin один-два кадра выставить камеру
                yield return null;
                // Без AR: отключаем трекинг камеры и смотрим вниз на «стол»
                if (Application.isMobilePlatform)
                {
                    var sess = FindAnyObjectByType<ARSession>();
                    if (sess != null) sess.enabled = false; // камеру планшета не включаем
                    if (planeManager != null) planeManager.enabled = false;
                }
                foreach (var b in cam.GetComponents<Behaviour>())
                {
                    string n = b.GetType().Name;
                    if (n == "TrackedPoseDriver" || n == "ARCameraBackground") b.enabled = false;
                }
                // Светлое рабочее место: смотрим на лист сверху, фон небесный (картинку фона рисует WorkspaceBackground)
                cam.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.62f, 0.85f, 0.98f);
                PlaceInFrontOfCamera();
                SheetSpace.I.ShowPaper();
            }
            else Hint?.Invoke(L10n.T("place_scan"));
        }

        public void BeginPlacement()
        {
            if (DesktopMode) { PlaceInFrontOfCamera(); return; }
            IsPlacing = true;
            tapIndex = 0;
            lastMsg = null;
            ClearMarkers();
            if (planeManager != null) { planeManager.enabled = true; SetPlanesVisible(true); }
            ShowStatus();
            SessionLogger.I?.Event("place_begin", Status());
        }

        void Update()
        {
            if (!IsPlacing) { RefineFromMarker(); return; }
            if (Time.unscaledTime >= nextStatus) { nextStatus = Time.unscaledTime + 0.5f; ShowStatus(); }
            if (TryMarker()) return;
            bool pressed = PointerInput.Pressed(out var pos);
            bool down = pressed && !wasPressed;
            wasPressed = pressed;
            if (!down) return;
            taps++;
            if (PointerInput.OverControl(pos)) { uiTaps++; ShowStatus(); return; }

            if (!TryHit(pos, out var p, out string how))
            {
                lastMsg = L10n.T("place_miss");
                SessionLogger.I?.Event("place_miss", Status());
                ShowStatus();
                return;
            }
            Marker(p);
            lastHow = how;
            if (tapIndex == 0)
            {
                firstCorner = p;
                tapIndex = 1;
                lastMsg = L10n.T("place_tap2");
            }
            else
            {
                Finish(firstCorner, p);
                return;
            }
            SessionLogger.I?.Event("place_tap", "via=" + how);
            ShowStatus();
        }

        // ---------- поиск точки на столе ----------
        float nextStatus;
        string lastMsg;
        readonly List<GameObject> markers = new List<GameObject>();

        /// <summary>Сначала настоящая плоскость, потом оценочная, потом облако точек.
        /// Для второго угла достаточно луча и высоты первого угла: стол плоский.</summary>
        bool TryHit(Vector2 pos, out Vector3 p, out string how)
        {
            if (!TryHitRaw(pos, out p, out how)) return false;
            if (cam != null)
            {
                float d = Vector3.Distance(cam.transform.position, p);
                if (d > 1.5f || p.y > cam.transform.position.y) { lastErr = "far" + d.ToString("F1"); how = ""; return false; } // пол/стена, а не стол
            }
            return true;
        }

        bool TryHitRaw(Vector2 pos, out Vector3 p, out string how)
        {
            p = default; how = "";
            // 1) Прямой запрос к ARCore по нормированной точке экрана: не зависит от матриц камеры Unity
            if (NativeHit(pos, TrackableType.PlaneWithinPolygon, out p)) { how = "native_plane"; return true; }
            if (NativeHit(pos, TrackableType.PlaneWithinInfinity | TrackableType.PlaneEstimated, out p)) { how = "native_plane_ext"; return true; }
            if (NativeHit(pos, TrackableType.FeaturePoint, out p)) { how = "native_feature"; return true; }
            // 2) Обычный путь AR Foundation
            if (raycastManager != null)
            {
                if (raycastManager.Raycast(pos, hits, TrackableType.PlaneWithinPolygon)) { p = hits[0].pose.position; how = "plane"; return true; }
                if (raycastManager.Raycast(pos, hits, TrackableType.PlaneWithinInfinity | TrackableType.PlaneEstimated)) { p = hits[0].pose.position; how = "plane_ext"; return true; }
                if (raycastManager.Raycast(pos, hits, TrackableType.FeaturePoint)) { p = hits[0].pose.position; how = "feature"; return true; }
            }
            // 3) Луч камеры до горизонтальной плоскости стола: высота первого угла или найденной плоскости.
            //    Работает, даже если под пальцем белый лист, на котором ARCore плоскость не строит.
            if (CameraOk())
            {
                float y; bool haveY;
                if (tapIndex == 1) { y = firstCorner.y; haveY = true; how = "table_height"; }
                else { haveY = TableHeight(out y); how = "plane_height"; }
                if (haveY)
                {
                    var ray = cam.ScreenPointToRay(pos);
                    var table = new Plane(Vector3.up, new Vector3(0f, y, 0f));
                    if (table.Raycast(ray, out float t) && t > 0.05f && t < 3f) { p = ray.GetPoint(t); return true; }
                }
            }
            // 4) Плоскостей нет совсем: считаем, что стол на 40 см ниже планшета (как его держат над листом).
            //    Масштаб будет примерный, зато игра запустится.
            if (tapIndex == 0 && CameraOk() && planeManager != null && planeManager.trackables.count == 0 && allowGuess)
            {
                var ray = cam.ScreenPointToRay(pos);
                var table = new Plane(Vector3.up, cam.transform.position + Vector3.down * 0.40f);
                if (table.Raycast(ray, out float t) && t > 0.05f && t < 1.5f) { p = ray.GetPoint(t); how = "guess_40cm"; return true; }
            }
            how = "";
            return false;
        }

        bool allowGuess;

        // ---------- печатный маркер (AR Tracked Image) ----------
        // Маркер 100×100 мм лежит под листом: верхний край маркера = нижний край листа, левые края на одной линии.
        // Верх картинки смотрит к роботу. Тогда левый нижний угол листа = левый верхний угол маркера.
        public const string MarkerName = "RC_Marker";
        ARTrackedImageManager imageManager;
        int markerFrames;
        bool placedByMarker;
        string markerState = "none";

        ARTrackedImage FindMarker()
        {
            if (DesktopMode) return null;
            if (imageManager == null) imageManager = FindAnyObjectByType<ARTrackedImageManager>();
            if (imageManager == null) { markerState = "no_manager"; return null; }
            if (!imageManager.enabled || imageManager.referenceLibrary == null) { markerState = "no_library"; return null; }
            markerState = "searching";
            foreach (var img in imageManager.trackables)
            {
                if (img == null || img.referenceImage.name != MarkerName) continue;
                markerState = img.trackingState.ToString();
                if (img.trackingState == TrackingState.Tracking) return img;
            }
            return null;
        }

        static void MarkerPose(ARTrackedImage img, out Vector3 corner, out Quaternion rot)
        {
            var t = img.transform;
            var up = Vector3.up;
            var fwd = Vector3.ProjectOnPlane(t.forward, up); // верх картинки = к роботу
            if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.ProjectOnPlane(t.up, up);
            fwd.Normalize();
            var right = Vector3.Cross(up, fwd);
            var size = img.size; // метры (задан в библиотеке: 0.1 × 0.1)
            if (size.x <= 0f || size.y <= 0f) size = new Vector2(0.1f, 0.1f);
            corner = t.position - right * (size.x * 0.5f) + fwd * (size.y * 0.5f);
            rot = Quaternion.LookRotation(fwd, up);
        }

        bool TryMarker()
        {
            var img = FindMarker();
            if (img == null) { markerFrames = 0; return false; }
            if (++markerFrames < 8) return false; // ~0.15 с стабильного трекинга
            MarkerPose(img, out var corner, out var rot);
            SheetSpace.I.Place(corner, rot);
            IsPlacing = false;
            placedByMarker = true;
            ClearMarkers();
            SetPlanesVisible(false);
            Hint?.Invoke(L10n.T("place_marker_done"));
            SessionLogger.I?.Event("sheet_placed", "mode=marker size=" + img.size.x.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
            return true;
        }

        /// <summary>Пока маркер виден, лист мягко подстраивается под него (убирает дрейф AR). Большие скачки игнорируются.</summary>
        void RefineFromMarker()
        {
            if (!placedByMarker || SheetSpace.I == null || !SheetSpace.I.IsPlaced) return;
            var img = FindMarker();
            if (img == null) return;
            MarkerPose(img, out var corner, out var rot);
            var st = SheetSpace.I.transform;
            float d = Vector3.Distance(st.position, corner);
            if (d < 0.0015f || d > 0.05f) return;
            st.SetPositionAndRotation(Vector3.Lerp(st.position, corner, 0.1f), Quaternion.Slerp(st.rotation, rot, 0.1f));
        }
        XROrigin origin;

        /// <summary>Высота стола: самая большая горизонтальная плоскость ниже камеры.</summary>
        bool TableHeight(out float y)
        {
            y = 0f;
            if (planeManager == null || cam == null) return false;
            float best = -1f; bool found = false;
            float camY = cam.transform.position.y;
            foreach (var pl in planeManager.trackables)
            {
                if (pl == null) continue;
                if (Vector3.Dot(pl.transform.up, Vector3.up) < 0.9f) continue; // только горизонтальные «вверх»
                float py = pl.transform.position.y;
                if (py > camY - 0.05f) continue; // плоскость должна быть ниже планшета
                float area = pl.size.x * pl.size.y;
                if (area > best) { best = area; y = py; found = true; }
            }
            return found;
        }

        bool NativeHit(Vector2 pos, TrackableType types, out Vector3 p)
        {
            p = default;
            var sub = raycastManager != null ? raycastManager.subsystem : null;
            if (sub == null || !sub.running || Screen.width <= 0 || Screen.height <= 0) return false;
            if (origin == null) origin = FindAnyObjectByType<XROrigin>();
            var norm = new Vector2(pos.x / Screen.width, pos.y / Screen.height);
            NativeArray<XRRaycastHit> res = default;
            try
            {
                res = sub.Raycast(norm, types, Allocator.Temp);
                if (!res.IsCreated || res.Length == 0) return false;
                var local = res[0].pose.position; // пространство сессии
                p = origin != null && origin.TrackablesParent != null ? origin.TrackablesParent.TransformPoint(local) : local;
                return !(float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z));
            }
            catch (Exception e) { lastErr = e.GetType().Name; return false; }
            finally { if (res.IsCreated) res.Dispose(); }
        }

        string lastErr = "";
        int taps, uiTaps;
        string lastHow = "";

        /// <summary>Запасной способ без касаний углов: лист ставится центром в точку стола под центром экрана,
        /// нижний край листа — к педагогу (к тому, кто держит планшет). Точность хуже, зато всегда работает.</summary>
        public void PlaceAtScreenCenter()
        {
            if (DesktopMode) { PlaceInFrontOfCamera(); return; }
            var c = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            int saved = tapIndex; tapIndex = 0;
            allowGuess = true; // кнопка «по центру» работает и без найденных плоскостей
            bool ok = TryHit(c, out var center, out string how);
            allowGuess = false;
            tapIndex = saved;
            if (!ok)
            {
                lastMsg = L10n.T("place_miss");
                ShowStatus();
                return;
            }
            var f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (f.sqrMagnitude < 1e-4f) f = Vector3.ProjectOnPlane(cam.transform.up, Vector3.up);
            f.Normalize();
            var right = Vector3.Cross(Vector3.up, f);
            var s = SheetSpace.I;
            var origin = center - right * (s.WidthMm / 2000f) - f * (s.HeightMm / 2000f);
            s.Place(origin, Quaternion.LookRotation(f, Vector3.up));
            IsPlacing = false;
            ClearMarkers();
            SetPlanesVisible(false);
            Hint?.Invoke(L10n.T("place_center_done") + (how == "guess_40cm" ? " (~)" : ""));
            SessionLogger.I?.Event("sheet_placed", "mode=center via=" + how);
        }

        bool CameraOk()
        {
            if (cam == null) return false;
            float det = cam.projectionMatrix.determinant;
            return !float.IsNaN(det) && !float.IsInfinity(det) && Mathf.Abs(det) > 1e-12f
                && cam.transform.lossyScale.sqrMagnitude > 1e-6f;
        }

        string Status()
        {
            int planes = planeManager != null ? planeManager.trackables.count : -1;
            string camInfo = cam == null ? "cam=null" :
                "camOK=" + (CameraOk() ? 1 : 0) + " fov=" + cam.fieldOfView.ToString("F0") + " asp=" + cam.aspect.ToString("F2")
                + " scale=" + cam.transform.lossyScale.x.ToString("F2") + " cams=" + Camera.allCamerasCount
                + " main=" + (Camera.main == cam ? "ar" : (Camera.main == null ? "none" : Camera.main.name));
            string sub = raycastManager == null ? "rm=null" : (raycastManager.subsystem == null ? "rs=null" : "rs=" + (raycastManager.subsystem.running ? 1 : 0));
            return "AR=" + ARSession.state + " planes=" + planes + " tracking=" + ARSession.notTrackingReason + "\n" + camInfo + " " + sub + (lastErr != "" ? " err=" + lastErr : "")
                + "\nmarker=" + markerState + " taps=" + taps + " ui=" + uiTaps + " hit=" + PointerInput.LastUIHit + (lastHow != "" ? " via=" + lastHow : "");
        }

        void ShowStatus()
        {
            string main = lastMsg ?? L10n.T(tapIndex == 0 ? "place_tap1" : "place_tap2");
            int planes = planeManager != null ? planeManager.trackables.count : 0;
            string extra = imageManager != null ? "\n" + L10n.T("place_marker_hint") : (planes == 0 ? "\n" + L10n.T("place_scan") : "");
            Hint?.Invoke(main + extra + "\n<size=22>" + Status() + "</size>");
        }

        void Marker(Vector3 p)
        {
            var m = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(m.GetComponent<Collider>());
            m.name = "CornerMarker";
            m.transform.position = p;
            m.transform.localScale = Vector3.one * 0.012f;
            var r = m.GetComponent<Renderer>();
            r.material = RCMaterials.Colored(r.sharedMaterial, new Color(0.2f, 0.85f, 0.4f));
            markers.Add(m);
        }

        void ClearMarkers()
        {
            foreach (var m in markers) if (m != null) Destroy(m);
            markers.Clear();
        }

        void Finish(Vector3 leftCorner, Vector3 rightCorner)
        {
            var up = Vector3.up;
            var xAxis = Vector3.ProjectOnPlane(rightCorner - leftCorner, up);
            float measuredMm = xAxis.magnitude * 1000f;
            if (measuredMm < 60f || measuredMm > 500f)
            {
                tapIndex = 0;
                ClearMarkers();
                lastMsg = L10n.T("place_too_close") + "\n" + L10n.T("place_tap1");
                ShowStatus();
                return;
            }
            var forward = Vector3.Cross(xAxis.normalized, up); // от ребёнка к роботу
            SheetSpace.I.Place(leftCorner, Quaternion.LookRotation(forward, up));
            IsPlacing = false;
            SetPlanesVisible(false);
            Invoke(nameof(ClearMarkers), 2f);
            Hint?.Invoke(L10n.F("place_done", measuredMm));
            SessionLogger.I?.Event("sheet_placed", "measured_width_mm=" + measuredMm.ToString("F1", System.Globalization.CultureInfo.InvariantCulture));
        }

        /// <summary>Режим без AR (редактор/ПК): лист лежит на «столе» под камерой.</summary>
        public void PlaceInFrontOfCamera()
        {
            var s0 = SheetSpace.I;
            if (Vector3.Dot(cam.transform.forward, Vector3.down) > 0.97f)
            {
                // Камера смотрит сверху: лист по центру экрана, высота листа = 60 % высоты экрана, чуть выше середины
                float hM = s0.HeightMm / 1000f, wM = s0.WidthMm / 1000f;
                float tan = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                float d = hM / (0.60f * 2f * tan);
                float viewH = 2f * d * tan;
                var up = Vector3.ProjectOnPlane(cam.transform.up, Vector3.up).normalized; // верх экрана = от ребёнка к роботу
                if (up.sqrMagnitude < 1e-4f) up = Vector3.forward;
                var rightV = Vector3.Cross(Vector3.up, up);
                var c = cam.transform.position + Vector3.down * d + up * (viewH * 0.04f);
                s0.Place(c - rightV * (wM / 2f) - up * (hM / 2f), Quaternion.LookRotation(up, Vector3.up));
                IsPlacing = false;
                Hint?.Invoke("");
                return;
            }
            var f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            if (f.sqrMagnitude < 1e-4f) f = Vector3.forward;
            var right = Vector3.Cross(Vector3.up, f);
            var s = SheetSpace.I;
            var center = cam.transform.position + f * 0.30f + Vector3.down * 0.35f;
            var origin = center - right * (s.WidthMm / 2000f) - f * (s.HeightMm / 2000f);
            s.Place(origin, Quaternion.LookRotation(f, Vector3.up));
            IsPlacing = false;
            Hint?.Invoke("");
        }

        void SetPlanesVisible(bool visible)
        {
            if (planeManager == null) return;
            foreach (var plane in planeManager.trackables) plane.gameObject.SetActive(visible);
        }
    }
}
