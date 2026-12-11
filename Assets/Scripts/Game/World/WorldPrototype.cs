using System;
using System.Collections.Generic;
using CRS.Game.UI;
using CRS.Core.Cars;
using CRS.Core.Economy;
using CRS.Core.Saves;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CRS.Game.World
{
    /// <summary>Driving district; trading actions are delegated to the shared market screen.</summary>
    public sealed class WorldPrototype : MonoBehaviour
    {
        private readonly List<Camera> previousCameras = new List<Camera>();
        private readonly List<Material> materials = new List<Material>();
        private readonly List<Transform> destinations = new List<Transform>();
        private readonly string[] names = { "Свой гараж", "Авторынок", "СТО", "Автомойка", "Передача авто" };
        private Rigidbody car;
        private GameObject fallbackVisual;
        private readonly Dictionary<string, GameObject> vehicleVisuals = new Dictionary<string, GameObject>();
        private VehicleMotion vehicleMotion;
        private Camera worldCamera;
        private Text status;
        private CanvasScaler uiScaler;
        private int viewportWidth, viewportHeight;
        private Action onClose;
        private Action checkpoint;
        private float nextCheckpoint;
        private Action<WorldPrototype> onMarket;
        private Action<WorldPrototype, int> onService;
        private Vector3 parkedPosition;
        private Quaternion parkedRotation;
        private Button marketButton;
        private GameObject cancelHandoverButton;
        public bool HeadingToHandover { get; private set; }
        public static readonly Vector3 HandoverPoint = new Vector3(50, .65f, 0);
        private Text marketLabel;
        private Text vehicleLabel;
        public OwnedCar CurrentVehicle { get; private set; }
        private float speed;
        private bool left, right, forward, reverse, brake;
        private const float TopSpeed = 16f;
        private static readonly Vector3 Spawn = new Vector3(-40, 0.65f, -35);

        public static WorldPrototype Open(Action onClose, Action<WorldPrototype> onMarket = null, Action<WorldPrototype, int> onService = null)
        {
            var go = new GameObject("WorldPrototype");
            var world = go.AddComponent<WorldPrototype>();
            world.onClose = onClose;
            world.onMarket = onMarket;
            world.onService = onService;
            try { world.Build(); }
            catch
            {
                go.SetActive(false);
                world.RestoreCameras();
                Destroy(go);
                throw;
            }
            return world;
        }

        private Material Paint(Color color)
        {
            // A Resources material keeps its shader and used variant in player builds.
            // Shader.Find alone works in the Editor but its shader can be stripped in WebGL.
            var template = Resources.Load<Material>("World/District");
            if (template == null || template.shader == null)
                throw new InvalidOperationException("District material is missing from the build.");
            var material = new Material(template);
            material.color = color;
            materials.Add(material);
            return material;
        }

        private GameObject Box(string name, Vector3 position, Vector3 size, Material material, bool solid = true, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent != null ? parent : transform, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!solid) go.GetComponent<Collider>().enabled = false;
            return go;
        }

        private void Build()
        {
            foreach (var camera in Camera.allCameras)
                if (camera.enabled) { previousCameras.Add(camera); camera.enabled = false; }
            var ground = Paint(new Color(.28f, .35f, .30f));
            var road = Paint(new Color(.15f, .18f, .21f));
            var line = Paint(new Color(.83f, .77f, .56f));
            var wall = Paint(new Color(.39f, .43f, .46f));
            var roof = Paint(new Color(.23f, .28f, .33f));
            var glass = Paint(new Color(.17f, .30f, .37f));
            var blue = Paint(new Color(.26f, .61f, .78f));
            var orange = Paint(new Color(.91f, .55f, .26f));
            var serviceColors = new[] { blue, orange, Paint(new Color(.68f, .48f, .36f)), Paint(new Color(.35f, .70f, .59f)) };
            Box("Ground", new Vector3(0, -.5f, 0), new Vector3(140, 1, 120), ground);
            foreach (float x in new[] { -40f, 40f })
                Box("NorthSouth road", new Vector3(x, .01f, 0), new Vector3(12, .02f, 82), road, false);
            foreach (float z in new[] { -35f, 35f })
                Box("EastWest road", new Vector3(0, .01f, z), new Vector3(92, .02f, 12), road, false);
            for (int x = -30; x <= 30; x += 10)
                foreach (float z in new[] { -35f, 35f })
                    Box("Lane marking", new Vector3(x, .04f, z), new Vector3(4, .02f, .18f), line, false);
            for (int z = -20; z <= 20; z += 10)
                foreach (float x in new[] { -40f, 40f })
                    Box("Lane marking", new Vector3(x, .04f, z), new Vector3(.18f, .02f, 4), line, false);
            Box("North fence", new Vector3(0, 1, 59), new Vector3(140, 2, 1), wall);
            Box("South fence", new Vector3(0, 1, -59), new Vector3(140, 2, 1), wall);
            Box("West fence", new Vector3(-69, 1, 0), new Vector3(1, 2, 120), wall);
            Box("East fence", new Vector3(69, 1, 0), new Vector3(1, 2, 120), wall);
            var positions = new[] { new Vector3(-22, 0, -17), new Vector3(22, 0, -17), new Vector3(22, 0, 17), new Vector3(-22, 0, 17) };
            for (int i = 0; i < positions.Length; i++)
            {
                var p = positions[i];
                Box(names[i], p + Vector3.up * 2, new Vector3(16, 4, 12), serviceColors[i]);
                Box("Roof", p + Vector3.up * 4.2f, new Vector3(17, .4f, 13), roof, false);
                float approach = p.z < 0 ? -1 : 1;
                var marker = Box("Destination", p + new Vector3(0, .06f, approach * 10), new Vector3(8, .04f, 5), serviceColors[i], false);
                destinations.Add(marker.transform);
                // Short paved entrances make the coloured parking bays reachable from the ring road.
                Box("Driveway", p + new Vector3(0, .025f, approach * 14), new Vector3(8, .02f, 8), road, false);
                Box("Garage door", p + new Vector3(0, 1.4f, approach * 6.02f), new Vector3(6, 2.8f, .08f), glass, false);
                var sign = new GameObject("Sign");
                sign.transform.SetParent(transform, false);
                sign.transform.position = p + new Vector3(0, 5, 0);
                sign.transform.rotation = Quaternion.Euler(55, 0, 0);
                var text = sign.AddComponent<TextMesh>();
                text.text = names[i]; text.font = Ui.Font; text.fontSize = 64; text.characterSize = .32f;
                text.anchor = TextAnchor.MiddleCenter; text.color = Color.white;
                sign.GetComponent<MeshRenderer>().sharedMaterial = Ui.Font.material;
            }
            Box("Handover driveway", new Vector3(46, .025f, 0), new Vector3(18, .02f, 10), road, false);
            var handover = Box("Handover parking", new Vector3(50, .06f, 0), new Vector3(8, .04f, 7), blue, false);
            destinations.Add(handover.transform);
            var handoverSign = new GameObject("Handover sign");
            handoverSign.transform.SetParent(transform, false);
            handoverSign.transform.position = new Vector3(52, 4, 4);
            handoverSign.transform.rotation = Quaternion.Euler(55, 0, 0);
            var signText = handoverSign.AddComponent<TextMesh>();
            signText.text = "Передача авто"; signText.font = Ui.Font; signText.fontSize = 64;
            signText.characterSize = .26f; signText.anchor = TextAnchor.MiddleCenter; signText.color = Color.white;
            handoverSign.GetComponent<MeshRenderer>().sharedMaterial = Ui.Font.material;
            var vehicle = new GameObject("Test car");
            vehicle.transform.SetParent(transform, false);
            vehicle.transform.position = Spawn;
            var collider = vehicle.AddComponent<BoxCollider>();
            collider.size = new Vector3(1.9f, 1.2f, 3.8f);
            car = vehicle.AddComponent<Rigidbody>();
            car.mass = 1000; car.useGravity = false;
            car.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            car.interpolation = RigidbodyInterpolation.Interpolate;
            car.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            fallbackVisual = new GameObject("Fallback visual");
            fallbackVisual.transform.SetParent(vehicle.transform, false);
            Box("Body", Vector3.zero, new Vector3(1.8f, .7f, 3.6f), blue, false, fallbackVisual.transform);
            Box("Cabin", new Vector3(0, .6f, -.2f), new Vector3(1.5f, .65f, 1.8f), glass, false, fallbackVisual.transform);
            Box("Hood", new Vector3(0, .4f, 1.2f), new Vector3(1.7f, .15f, .9f), blue, false, fallbackVisual.transform);
            Box("Headlights", new Vector3(0, .1f, 1.82f), new Vector3(1.5f, .2f, .05f), line, false, fallbackVisual.transform);
            foreach (float x in new[] { -1f, 1f })
                foreach (float z in new[] { -1.1f, 1.1f })
                    Box("Wheel", new Vector3(x, -.25f, z), new Vector3(.3f, .6f, .7f), roof, false, fallbackVisual.transform);
            var cameraObject = new GameObject("District camera");
            cameraObject.transform.SetParent(transform, false);
            worldCamera = cameraObject.AddComponent<Camera>();
            worldCamera.orthographic = true; worldCamera.orthographicSize = 24;
            worldCamera.nearClipPlane = .1f; worldCamera.farClipPlane = 150;
            worldCamera.clearFlags = CameraClearFlags.SolidColor; worldCamera.backgroundColor = ground.color;
            worldCamera.transform.rotation = Quaternion.Euler(55, 0, 0);
            MakeUI();
            Follow(true);
        }

        private void MakeUI()
        {
            var root = new GameObject("District UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            uiScaler = root.GetComponent<CanvasScaler>();
            uiScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            UpdateViewport();
            var top = Ui.CreateImage("Top", root.transform, new Color(.07f, .10f, .13f, .94f));
            top.rectTransform.anchorMin = new Vector2(0, 1); top.rectTransform.anchorMax = Vector2.one;
            top.rectTransform.pivot = new Vector2(.5f, 1); top.rectTransform.sizeDelta = new Vector2(0, 170);
            Ui.Vertical(top.gameObject, 4, Ui.Pad(12));
            var buttons = Ui.CreateRect("Actions", top.transform); Ui.Horizontal(buttons.gameObject, 8);
            Ui.CreateButton("Return", buttons, 20, Theme.Tab, VisitTrading, out var back); back.text = "К торговле";
            Ui.CreateButton("Reset", buttons, 20, Theme.Tab, ResetCar, out var reset); reset.text = "К гаражу";
            cancelHandoverButton = Ui.CreateButton("Cancel handover route", buttons, 18, Theme.Tab, CancelHandover, out var cancelLabel).gameObject;
            cancelLabel.text = "Отменить поездку"; cancelHandoverButton.SetActive(false);
            vehicleLabel = Ui.CreateText("Vehicle", top.transform, 19, Color.white);
            SetVehicle(null, Language.Ru);
            status = Ui.CreateText("Status", top.transform, 19, Color.white);
            marketButton = Ui.CreateButton("Visit market", root.transform, 22, Theme.Buy, VisitNearby, out marketLabel);
            var marketRect = (RectTransform)marketButton.transform;
            marketRect.anchorMin = new Vector2(.5f, 0); marketRect.anchorMax = new Vector2(.5f, 0);
            marketRect.pivot = new Vector2(.5f, 0); marketRect.anchoredPosition = new Vector2(0, 100);
            marketRect.sizeDelta = new Vector2(310, 60);
            marketButton.gameObject.SetActive(false);
            var controls = Ui.CreateRect("Driving controls", root.transform);
            controls.anchorMin = Vector2.zero; controls.anchorMax = new Vector2(1, 0);
            controls.pivot = new Vector2(.5f, 0); controls.sizeDelta = new Vector2(0, 90);
            Ui.Horizontal(controls.gameObject, 8, Ui.Pad(12));
            Hold(controls, "<", value => left = value);
            Hold(controls, ">", value => right = value);
            Ui.Layout(Ui.CreateRect("Space", controls), flexibleWidth: 1);
            Hold(controls, "Стоп", value => brake = value);
            Hold(controls, "Назад", value => reverse = value);
            Hold(controls, "Газ", value => forward = value);
        }

        private void Hold(Transform parent, string label, Action<bool> changed)
        {
            var button = Ui.CreateButton(label, parent, 23, Theme.Tab, () => {}, out var text);
            text.text = label;
            button.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(10, 10, 12, 12);
            Ui.Layout(button, minWidth: 76, minHeight: 64);
            button.gameObject.AddComponent<DriveHoldButton>().Changed = changed;
        }

        private void FixedUpdate()
        {
            if (car == null) return;
            float throttle = (forward ? 1 : 0) - (reverse ? 1 : 0);
            float steering = (right ? 1 : 0) - (left ? 1 : 0);
            bool braking = brake;
#if ENABLE_INPUT_SYSTEM
            var keys = Keyboard.current;
            if (keys != null)
            {
                braking |= keys.spaceKey.isPressed;
                throttle += (keys.wKey.isPressed || keys.upArrowKey.isPressed ? 1 : 0) - (keys.sKey.isPressed || keys.downArrowKey.isPressed ? 1 : 0);
                steering += (keys.dKey.isPressed || keys.rightArrowKey.isPressed ? 1 : 0) - (keys.aKey.isPressed || keys.leftArrowKey.isPressed ? 1 : 0);
            }
#endif
            throttle = Mathf.Clamp(throttle, -1, 1); steering = Mathf.Clamp(steering, -1, 1);
            if (vehicleMotion != null) vehicleMotion.SetSteering(steering);
            float actualSpeed = Vector3.Dot(car.linearVelocity, car.transform.forward);
            speed = Mathf.MoveTowards(actualSpeed, braking ? 0 : throttle * (throttle < 0 ? 7 : TopSpeed), (braking ? 30 : throttle == 0 ? 9 : 12) * Time.fixedDeltaTime);
            car.linearVelocity = car.transform.forward * speed;
            car.angularVelocity = Vector3.zero;
            float turn = steering * Mathf.Clamp(speed / 7, -1, 1) * 90 * Time.fixedDeltaTime;
            car.MoveRotation(car.rotation * Quaternion.Euler(0, turn, 0));
        }

        private void LateUpdate()
        {
            if (car == null) return;
            UpdateViewport();
            if (Time.unscaledTime >= nextCheckpoint) { nextCheckpoint = Time.unscaledTime + 5f; checkpoint?.Invoke(); }
            Follow(false);
            int nearest = 0; float distance = float.MaxValue;
            for (int i = 0; i < destinations.Count; i++)
            {
                float d = Vector3.Distance(car.position, destinations[i].position);
                if (d < distance) { distance = d; nearest = i; }
            }
            if (HeadingToHandover) { nearest = 4; distance = Vector3.Distance(car.position, HandoverPoint); }
            cancelHandoverButton.SetActive(HeadingToHandover);
            int location = ParkedLocation;
            bool supported = location == 1 ? onMarket != null : onService != null;
            bool needsCar = location >= 2 && CurrentVehicle == null;
            marketButton.gameObject.SetActive(location >= 0 && supported);
            marketButton.interactable = car.linearVelocity.magnitude < 1f && !needsCar;
            string[] actions = { "Открыть гараж", "Посмотреть машины", "Ремонт и диагностика", "Мойка и полировка", "Встретить покупателя" };
            marketLabel.text = needsCar ? "Нужна своя машина" : car.linearVelocity.magnitude >= 1f
                ? "Остановитесь на парковке" : location >= 0 ? actions[location] : "";
            status.text = location >= 0
                ? names[location] + " · парковка\n" + (needsCar ? "Купите машину на авторынке и выберите её в гараже." : "Остановитесь и нажмите кнопку услуги.")
                : (CurrentVehicle == null ? "Первая сделка: купите машину на авторынке.\n" : "WASD / стрелки · пробел: тормоз\n") + names[nearest] + ": " + Mathf.RoundToInt(distance) + " м";
        }

        // Destination order: garage, market, workshop, car wash, handover.
        private int ParkedLocation
        {
            get
            {
                for (int i = 0; i < destinations.Count; i++)
                    if (Vector2.Distance(new Vector2(car.position.x, car.position.z),
                        new Vector2(destinations[i].position.x, destinations[i].position.z)) < 7f) return i;
                return -1;
            }
        }

        private void VisitMarket() => VisitLocation(1);
        private void VisitNearby() => VisitLocation(ParkedLocation);

        private void VisitLocation(int location)
        {
            if (!gameObject.activeSelf || location < 0 || ParkedLocation != location || car.linearVelocity.magnitude >= 1f) return;
            if (location == 1 ? onMarket == null : onService == null) return;
            if (location >= 2 && CurrentVehicle == null) return;
            PauseFor(() => { if (location == 1) onMarket(this); else onService(this, location); });
        }

        private void VisitTrading()
        {
            if (gameObject.activeSelf && onMarket != null) PauseFor(() => onMarket(this));
        }

        private void PauseFor(Action action)
        {
            ClearInput(); speed = 0; car.linearVelocity = Vector3.zero; car.angularVelocity = Vector3.zero;
            if (vehicleMotion != null) vehicleMotion.ResetMotion();
            parkedPosition = car.position; parkedRotation = car.rotation;
            car.transform.SetPositionAndRotation(parkedPosition, parkedRotation);
            gameObject.SetActive(false);
            checkpoint?.Invoke();
            try { action(); }
            catch (Exception exception) { Resume(); Debug.LogException(exception); }
        }

        public void PlanHandover()
        {
            HeadingToHandover = CurrentVehicle != null;
            checkpoint?.Invoke();
        }
        public void CancelHandover() { HeadingToHandover = false; checkpoint?.Invoke(); }
        public bool CanHandover(OwnedCar owned)
        {
            if (owned == null || !ReferenceEquals(CurrentVehicle, owned) || car.linearVelocity.magnitude >= 1f) return false;
            var position = gameObject.activeSelf ? car.position : parkedPosition;
            return Vector2.Distance(new Vector2(position.x, position.z), new Vector2(HandoverPoint.x, HandoverPoint.z)) < 7f;
        }

        public void SetCheckpoint(Action save) { checkpoint = save; nextCheckpoint = Time.unscaledTime + 5f; }

        public DistrictData CaptureState()
        {
            var position = gameObject.activeSelf ? car.position : parkedPosition;
            var rotation = gameObject.activeSelf ? car.rotation : parkedRotation;
            return new DistrictData { selectedListingId = CurrentVehicle?.ListingId ?? 0,
                handoverTarget = HeadingToHandover, hasPosition = true, x = position.x, z = position.z, yaw = rotation.eulerAngles.y };
        }

        public void RestoreState(DistrictData state)
        {
            HeadingToHandover = state != null && state.handoverTarget && CurrentVehicle != null
                && state.selectedListingId == CurrentVehicle.ListingId;
            var position = Spawn;
            var rotation = Quaternion.identity;
            if (state != null && state.hasPosition && Finite(state.x) && Finite(state.z) && Finite(state.yaw)
                && Mathf.Abs(state.x) <= 64 && Mathf.Abs(state.z) <= 54)
            {
                var candidate = new Vector3(state.x, Spawn.y, state.z);
                var facing = Quaternion.Euler(0, state.yaw, 0);
                Physics.SyncTransforms();
                bool blocked = false;
                foreach (var hit in Physics.OverlapBox(candidate, new Vector3(1.05f, .6f, 2f), facing, ~0, QueryTriggerInteraction.Ignore))
                    if (hit.attachedRigidbody != car) { blocked = true; break; }
                if (!blocked) { position = candidate; rotation = facing; }
            }
            ClearInput(); speed = 0;
            car.transform.SetPositionAndRotation(position, rotation);
            car.position = position; car.rotation = rotation;
            car.linearVelocity = Vector3.zero; car.angularVelocity = Vector3.zero;
            if (vehicleMotion != null) vehicleMotion.ResetMotion();
            parkedPosition = position; parkedRotation = rotation;
            Follow(true);
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        public void Resume()
        {
            ClearInput(); speed = 0;
            car.transform.SetPositionAndRotation(parkedPosition, parkedRotation);
            gameObject.SetActive(true);
            car.position = parkedPosition; car.rotation = parkedRotation;
            car.linearVelocity = Vector3.zero; car.angularVelocity = Vector3.zero;
            if (vehicleMotion != null) vehicleMotion.ResetMotion();
            Follow(true);
        }

        public void SetVehicle(OwnedCar owned, Language language)
        {
            if (!ReferenceEquals(CurrentVehicle, owned)) HeadingToHandover = false;
            CurrentVehicle = owned;
            SelectVehicleVisual(owned == null ? "brockford_grizzly" : owned.Car.Model.Id);
            vehicleLabel.text = owned == null
                ? (language == Language.Ru ? "Стартовый пикап Grizzly · бесплатно" : "Starter Grizzly pickup · free")
                : (language == Language.Ru ? "За рулём: " : "Driving: ") + owned.Car.Title(language);
            car.gameObject.name = owned == null ? "Starter car" : "Owned car " + owned.ListingId;
        }

        private void SelectVehicleVisual(string modelId)
        {
            string name = modelId == "brockford_grizzly" ? "Grizzly"
                : modelId == "volgar_seven" ? "Seven" : modelId == "volgar_taiga" ? "Taiga" : null;
            foreach (var visual in vehicleVisuals.Values) visual.SetActive(false);
            vehicleMotion = null;
            GameObject selected = null;
            if (name != null && !vehicleVisuals.TryGetValue(name, out selected))
            {
                var prefab = Resources.Load<GameObject>("World/" + name + "/" + name);
                if (prefab != null)
                {
                    selected = Instantiate(prefab, car.transform, false);
                    vehicleVisuals.Add(name, selected);
                }
            }
            fallbackVisual.SetActive(selected == null);
            if (selected == null) return;
            selected.SetActive(true);
            vehicleMotion = selected.GetComponent<VehicleMotion>();
            vehicleMotion.ResetMotion();
        }

        public void Exit() => Close();

        private void UpdateViewport()
        {
            if (viewportWidth == Screen.width && viewportHeight == Screen.height) return;
            viewportWidth = Screen.width; viewportHeight = Screen.height;
            bool portrait = viewportWidth < viewportHeight;
            uiScaler.referenceResolution = portrait ? new Vector2(600, 900) : new Vector2(900, 600);
            uiScaler.matchWidthOrHeight = portrait ? 0 : 1;
            // Keep a useful horizontal view on a phone instead of cropping the road to a narrow strip.
            worldCamera.orthographicSize = Mathf.Max(24, 18f / Mathf.Max(.25f, worldCamera.aspect));
        }

        private void Follow(bool snap)
        {
            var target = car.position + new Vector3(0, 32, -22.4f);
            worldCamera.transform.position = snap ? target : Vector3.Lerp(worldCamera.transform.position, target, 1 - Mathf.Exp(-8 * Time.unscaledDeltaTime));
        }
        private void ClearInput() { left = right = forward = reverse = brake = false; }
        private void OnApplicationFocus(bool focus) { if (!focus) { ClearInput(); if (car != null) car.linearVelocity = Vector3.zero; checkpoint?.Invoke(); } }
        private void OnApplicationQuit() { checkpoint?.Invoke(); }
        private void OnApplicationPause(bool pause) { if (pause) OnApplicationFocus(false); }
        private void ResetCar() { RestoreState(null); checkpoint?.Invoke(); }
        private void Close() { var callback = onClose; onClose = null; gameObject.SetActive(false); RestoreCameras(); callback?.Invoke(); Destroy(gameObject); }
        private void RestoreCameras() { foreach (var camera in previousCameras) if (camera != null) camera.enabled = true; previousCameras.Clear(); }
        private void OnDestroy() { RestoreCameras(); foreach (var material in materials) Destroy(material); }
    }

    public sealed class DriveHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public Action<bool> Changed;
        private int? pointer;
        public void OnPointerDown(PointerEventData data)
        {
            if (pointer.HasValue) return;
            pointer = data.pointerId;
            Changed?.Invoke(true);
        }
        public void OnPointerUp(PointerEventData data) { Release(data.pointerId); }
        public void OnPointerExit(PointerEventData data) { Release(data.pointerId); }
        private void Release(int id)
        {
            if (pointer != id) return;
            pointer = null;
            Changed?.Invoke(false);
        }
        private void OnDisable() { pointer = null; Changed?.Invoke(false); }
    }
}
