using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Portfolio.Snow
{
    [RequireComponent(typeof(SnowGrid))]
    public sealed class InteractiveSnow : MonoBehaviour
    {
        [Header("Snow Area")]
        [Tooltip("Размер вдоль локальной оси X, м."), Range(2.4f,16)] public float width = 9.6f;
        [Tooltip("Размер вдоль локальной оси Z, м."), Range(2.4f,16)] public float length = 6;
        [Tooltip("Базовая высота слоя в метрах без неровностей."), Range(.18f,1)] public float snowThickness = .25f;
        [Tooltip("Радиус скругления в метрах."), Min(0)] public float cornerRadius = .66f;
        [Tooltip("Ширина склона у края в метрах."), Range(.08f,1.5f)] public float edgeSoftness = .41f;

        [Header("Quality")]
        [Tooltip("Плотность карты высот, пикселей на метр."), Range(32,128)] public int pixelsPerMeter = 100;
        [Tooltip("Количество ячеек сетки на метр."), Range(10,64)] public int meshResolution = 50;

        [Header("Interaction")]
        [Min(.1f)] public float walkSpeed = 1.8f;
        [Min(.5f)] public float refillSeconds = 23;
        public bool refill = true;

        [Header("References")]
        public ComputeShader simulation;
        public Transform roller;
        public ParticleSystem powder;
        public SnowHints hints;

        float ShortSide => Mathf.Min(width,length);
        public float Radius => Mathf.Clamp(cornerRadius,0,ShortSide*.5f);
        public float Softness => Mathf.Clamp(edgeSoftness,.08f,ShortSide*.2f);
        public Vector2Int Cells => Resolution(meshResolution);
        public Vector2Int MapSize => Resolution(pixelsPerMeter);
        Vector2Int Resolution(int density) =>
            new Vector2Int(Mathf.RoundToInt(width*density),Mathf.RoundToInt(length*density));

        readonly System.Random random = new(476);
        float dust;
        string sequence;
        int frame;
        bool automatic;
        Vector2 walker;
        string[] replay;
        SnowGrid grid;
        Vector2 fieldArea;
        const float Step = .56f;
        RenderTexture field;
        Material surface, original;
        Camera view;
        int stamp, recover, debugMode;
        bool walking, drawing;
        float clock, recoveryTime, untilStep, side = 1;
        Vector2 previous;
        string capture;
        float captureTime = 8, captureElapsed;

        void OnEnable()
        {
            if (!SystemInfo.supportsComputeShaders || !SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.RFloat))
            {
                Debug.LogError("Interactive Snow requires compute shaders and RFloat UAV support.");
                enabled = false;
                return;
            }
            grid = GetComponent<SnowGrid>();
            grid.Apply(this);
            var mesh = GetComponent<MeshRenderer>();
            original = mesh.sharedMaterial;
            surface = new Material(original);
            mesh.sharedMaterial = surface;

            view = Camera.main;
            stamp = simulation.FindKernel("Stamp");
            recover = simulation.FindKernel("Recover");
            SyncField();
            var args = Environment.GetCommandLineArgs();
            for (int i=0; i<args.Length; ++i)
            {
                if (args[i] == "-snow-sequence" && i+1<args.Length && !Application.isEditor)
                {
                    sequence = args[++i];
                    System.IO.Directory.CreateDirectory(sequence);
                    Time.captureFramerate = 24;
                }
                else if (args[i] == "-screenshot" && i+1<args.Length) capture = args[++i];
                else if (args[i] == "-capture-after" && i+1<args.Length &&
                    float.TryParse(args[++i],NumberStyles.Float,CultureInfo.InvariantCulture,out float seconds))
                    captureTime = seconds;
                else if (args[i] == "-snow-replay" && i+1<args.Length && !Application.isEditor)
                    replay = System.IO.File.ReadAllLines(args[++i]);
                else if (args[i] == "-debug-view") debugMode = 1;
                else if (args[i] == "-normals") debugMode = 2;
            }
            if (!Application.isEditor && (sequence != null || capture != null))
                Application.runInBackground = true;
        }

        void SyncField()
        {
            Vector2Int size = MapSize;
            var area = new Vector2(width,length);
            bool resize = !field || field.width != size.x || field.height != size.y;
            if (resize)
            {
                ReleaseField();
                field = new RenderTexture(size.x,size.y,0,RenderTextureFormat.RFloat,RenderTextureReadWrite.Linear)
                {
                    name = "Snow height (metres)", enableRandomWrite = true,
                    wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
                };
                surface.SetTexture("_Field",field);
            }
            bool lost = !field.IsCreated();
            if (lost) field.Create();
            if (resize || lost || !fieldArea.Equals(area))
            {
                fieldArea = area;
                Clear();
            }
        }

        void ReleaseField()
        {
            if (!field) return;
            field.Release();
            Destroy(field);
            field = null;
        }

        void OnDisable()
        {
            if (surface)
            {
                GetComponent<MeshRenderer>().sharedMaterial = original;
                Destroy(surface);
            }
            ReleaseField();
        }

        void Clear()
        {
            var active = RenderTexture.active;
            RenderTexture.active = field;
            GL.Clear(false,true,Color.clear);
            RenderTexture.active = active;
            drawing = false;
            side = 1;
            walker = Vector2.zero;
            untilStep = 0;
            walking = automatic = false;
            dust = 0;
            if (powder) powder.Clear();
            roller.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            grid.Apply(this);
            SyncField();
            walker = Clamp(walker);
            previous = Clamp(previous);
            if (roller.gameObject.activeSelf) roller.position = BallPosition(previous);
            var keys = Keyboard.current;
            if (keys != null)
            {
                if (keys.spaceKey.wasPressedThisFrame) ToggleDemo();
                if (keys.cKey.wasPressedThisFrame) Clear();
                if (keys.hKey.wasPressedThisFrame && hints) hints.gameObject.SetActive(!hints.gameObject.activeSelf);
                if (keys.fKey.wasPressedThisFrame) debugMode = (debugMode+1)%3;
                if (keys.rKey.wasPressedThisFrame) refill = !refill;
            }

            simulation.SetVector("_Size",new Vector4(width,length,field.width,field.height));
            if (refill)
            {
                recoveryTime += Time.deltaTime;
                if (recoveryTime >= 1f/30)
                {
                    simulation.SetTexture(recover,"_Field",field);
                    simulation.SetFloat("_Fade",recoveryTime*.175f/Mathf.Max(.5f,refillSeconds));
                    simulation.Dispatch(recover,(field.width+7)/8,(field.height+7)/8,1);
                    recoveryTime = 0;
                }
            }

            Vector2 axes = keys == null ? Vector2.zero : new Vector2(
                keys.dKey.ReadValue()-keys.aKey.ReadValue(),
                keys.wKey.ReadValue()-keys.sKey.ReadValue());
            // Optional input recording for offline image export only. A normal Play session
            // always starts with untouched snow and never synthesizes footsteps.
            if (replay != null && (sequence != null || capture != null))
            {
                int index = sequence != null ? frame : (int)(captureElapsed*24);
                string input = index < replay.Length ? replay[index] : "";
                if (input == "Space")
                {
                    axes = Vector2.zero;
                    ToggleDemo();
                }
                else axes = new Vector2(Axis(input,'D','A'),Axis(input,'W','S'));
            }

            var mouse = Mouse.current;
            var touch = Touchscreen.current;
            bool finger = touch != null && touch.primaryTouch.press.isPressed;
            bool rolling = finger || (mouse != null && mouse.leftButton.isPressed);
            if (axes != Vector2.zero)
            {
                automatic = false;
                Walk(axes,Time.deltaTime);
            }
            else if (rolling)
            {
                if (automatic) { automatic = false; drawing = false; }
                Vector2 pos = finger ? touch.primaryTouch.position.ReadValue() : mouse.position.ReadValue();
                var ray = view.ScreenPointToRay(pos);
                if (new Plane(transform.up,transform.position+transform.up*(snowThickness+.05f)).Raycast(ray,out var distance))
                {
                    var p = transform.InverseTransformPoint(ray.GetPoint(distance));
                    Roll(Clamp(new Vector2(p.x,p.z)));
                }
            }
            else if (automatic) Demo();
            else
            {
                drawing = false;
                if (roller.gameObject.activeSelf && refill && recoveryTime == 0) Stamp(previous,previous);
            }
            if (hints && hints.isActiveAndEnabled)
                hints.ShowInput(axes,rolling && !walking,automatic,refill,debugMode);
            var ball = roller.position;
            surface.SetVector("_Ball",new Vector4(ball.x,ball.y,ball.z,roller.gameObject.activeSelf ? 1:0));
            surface.SetFloat("_DebugMode",debugMode);
            if (sequence != null && frame < 288)
            {
                SaveFrame(System.IO.Path.Combine(sequence, $"snow_{frame:D3}.png"));
                if (++frame == 288) Invoke(nameof(Quit),1f);
            }
            captureElapsed += Mathf.Min(Time.deltaTime,.05f);
            if (capture != null && captureElapsed >= captureTime)
            {
                SaveFrame(capture);
                capture = null;
                Invoke(nameof(Quit),.6f);
            }
        }

        static int Axis(string input,char positive,char negative) =>
            (input.IndexOf(positive)>=0 ? 1:0) - (input.IndexOf(negative)>=0 ? 1:0);

        // Erode the rounded outline by the brush radius, edge falloff and snow noise.
        public float Margin => Softness + .65f;
        public Vector2 Extent => new Vector2(width*.5f-Margin,length*.5f-Margin);

        Vector2 Clamp(Vector2 p)
        {
            Vector2 limits = Extent;
            float radius = Mathf.Max(0,Radius-Margin);
            Vector2 straight = limits - Vector2.one*radius;
            Vector2 nearest = Vector2.Max(-straight,Vector2.Min(straight,p));
            return nearest + Vector2.ClampMagnitude(p-nearest,radius);
        }

        Vector3 BallPosition(Vector2 p) =>
            transform.TransformPoint(new Vector3(p.x,snowThickness+.31f,p.y));

        void ToggleDemo()
        {
            automatic = !automatic;
            drawing = false;
            clock = 0;
        }

        void Demo()
        {
            clock += Mathf.Min(Time.deltaTime,.05f);
            float u = Mathf.PingPong(clock/5.3f,1);
            Roll(Clamp(Vector2.Scale(Extent,new Vector2(.98f-1.96f*u,-.47f+.45f*Mathf.Sin(8.7f*u-1.6f)))));
        }

        void Walk(Vector2 axes, float dt)
        {
            walking = true;
            drawing = false;
            roller.gameObject.SetActive(false);
            // Camera yaw only. Pitch must not change speed or diagonal orientation.
            Vector3 rightWS = transform.InverseTransformDirection(view.transform.right);
            Vector2 right = new Vector2(rightWS.x,rightWS.z).normalized;
            Vector2 direction = right*axes.x + new Vector2(-right.y,right.x)*axes.y;
            Vector2 next = Clamp(walker + direction.normalized*(walkSpeed*dt));
            Vector2 delta = next-walker;
            float length = delta.magnitude;
            if (length < .00001f) return;
            Vector2 forward = delta/length;
            Vector2 lateral = new Vector2(forward.y,-forward.x);
            while (untilStep <= length)
            {
                var center = walker + forward*untilStep + side*.145f*lateral;
                Stamp(center,center+forward+lateral*(side*.10f));
                Spray(center,forward,18,.14f);
                side = -side;
                untilStep += Step;
            }
            untilStep -= length;
            walker = next;
        }

        void Roll(Vector2 p)
        {
            walking = false;
            roller.gameObject.SetActive(true);
            if (!drawing) previous = p;
            var delta = p-previous;
            float length = delta.magnitude;
            roller.position = BallPosition(p);
            if (length > 0) roller.Rotate(transform.TransformDirection(new Vector3(delta.y,0,-delta.x)),length/.445f*Mathf.Rad2Deg,Space.World);
            Stamp(previous,p);
            dust += length*95;
            int count = (int)dust;
            dust -= count;
            if (count > 0) Spray(p,delta/length,Mathf.Min(count,32),.39f);
            previous = p;
            drawing = true;
        }
        void Spray(Vector2 p, Vector2 direction, int count, float radius)
        {
            if (!powder || debugMode != 0) return;
            Vector3 center = transform.TransformPoint(new Vector3(p.x,snowThickness+.09f,p.y));
            Vector3 forward = transform.TransformDirection(new Vector3(direction.x,0,direction.y));
            Vector3 right = Vector3.Cross(Vector3.up,forward);
            for (int i = 0; i < count; ++i)
            {
                float angle = (float)random.NextDouble() * (walking ? 6.28f : 2.8f) - 1.4f;
                Vector3 outward = forward*Mathf.Cos(angle) + right*Mathf.Sin(angle);
                float y = .7f + 1.55f*(float)random.NextDouble();
                var particle = new ParticleSystem.EmitParams
                {
                    position = center + outward*radius,
                    velocity = outward*(.36f+(float)random.NextDouble()) + Vector3.up*y,
                    startLifetime = y*.19f,
                    startSize = .032f+.083f*(float)random.NextDouble(),
                    startColor = Color.white
                };
                powder.Emit(particle,1);
            }
        }

        void Stamp(Vector2 a, Vector2 b)
        {
            Vector2 size = new Vector2(field.width,field.height);
            Vector2 density = size / fieldArea;
            Vector2 end = walking ? a : b;
            Vector2 padding = Vector2.one*.53f;
            Vector2 lo = (Vector2.Min(a,end)-padding)*density + size*.5f;
            Vector2 hi = (Vector2.Max(a,end)+padding)*density + size*.5f;
            int x = Mathf.Max(0,Mathf.FloorToInt(lo.x)), y = Mathf.Max(0,Mathf.FloorToInt(lo.y));
            int w = Mathf.Min(field.width,Mathf.CeilToInt(hi.x))-x, h = Mathf.Min(field.height,Mathf.CeilToInt(hi.y))-y;
            simulation.SetVector("_Rect",new Vector4(x,y,w,h));
            simulation.SetVector("_Stroke",new Vector4(a.x,a.y,b.x,b.y));
            simulation.SetInt("_Foot",walking ? (int)side:0);
            simulation.SetTexture(stamp,"_Field",field);
            simulation.Dispatch(stamp,(w+7)/8,(h+7)/8,1);
        }

        // The swap chain may be black when the player starts hidden. Render directly
        // into an offscreen target only when exporting a frame.
        void SaveFrame(string path)
        {
            // Camera.Render excludes overlay canvases. Route this HUD through the
            // capture camera for the offscreen pass only, then restore its settings.
            var hud = hints && hints.isActiveAndEnabled ? hints.GetComponent<Canvas>() : null;
            bool overlay = hud && hud.renderMode == RenderMode.ScreenSpaceOverlay;
            var oldCamera = overlay ? hud.worldCamera : null;
            float oldDistance = overlay ? hud.planeDistance : 0;
            var oldTarget = view.targetTexture;
            var oldActive = RenderTexture.active;
            var target = RenderTexture.GetTemporary(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            try
            {
                view.targetTexture = target;
                if (overlay)
                {
                    hud.renderMode = RenderMode.ScreenSpaceCamera;
                    hud.worldCamera = view;
                    hud.planeDistance = view.nearClipPlane + .2f;
                }
                Canvas.ForceUpdateCanvases();
                view.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);
                System.IO.File.WriteAllBytes(path,pixels.EncodeToPNG());
            }
            finally
            {
                if (overlay)
                {
                    hud.worldCamera = oldCamera;
                    hud.planeDistance = oldDistance;
                    hud.renderMode = RenderMode.ScreenSpaceOverlay;
                }
                view.targetTexture = oldTarget;
                RenderTexture.active = oldActive;
                RenderTexture.ReleaseTemporary(target);
                Destroy(pixels);
            }
        }

        void Quit() => Application.Quit();
    }
}
