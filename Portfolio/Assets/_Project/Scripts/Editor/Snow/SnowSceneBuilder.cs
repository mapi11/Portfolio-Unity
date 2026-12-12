using Portfolio.Editor.Showcase;
using Portfolio.Grass;
using Portfolio.Snow;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Portfolio.Editor.Snow
{
    public static class SnowSceneBuilder
    {
        const string Root = "Assets/_Project/";
        const string Path = Root + "Scenes/InteractiveSnow.unity";
        const string Style = Root + "Art/Style/";

        [MenuItem("Tools/Portfolio/Build Interactive Snow")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!AssetDatabase.IsValidFolder(Root + "Art/Snow"))
                AssetDatabase.CreateFolder(Root + "Art", "Snow");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Share Digitize's existing assets without regenerating the common reflection cubemap.
            var floor = new GameObject("Floor") { isStatic = true };
            floor.AddComponent<MeshFilter>().sharedMesh =
                AssetDatabase.LoadAssetAtPath<Mesh>(Style + "Meshes/SM_Style_Floor_14x10.asset");
            var floorRenderer = floor.AddComponent<MeshRenderer>();
            floorRenderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Style + "M_Style_Floor.mat");
            floorRenderer.shadowCastingMode = ShadowCastingMode.Off;
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(Style + "M_Style_Backdrop.mat");
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ProjectStyle.Line;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(Style + "T_Style_Reflection.cubemap");
            RenderSettings.fog = false;

            var light = Object.FindFirstObjectByType<Light>();
            light.transform.rotation = Quaternion.Euler(32f, -55f, 0f);
            light.color = Color.white;
            light.intensity = 1.4f;
            light.shadows = LightShadows.None;

            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "Roller";
            ball.SetActive(false);
            Object.DestroyImmediate(ball.GetComponent<Collider>());
            ball.transform.localScale = Vector3.one * .89f;
            ball.transform.position = new Vector3(3.75f,.56f,-1.8f);
            ball.transform.rotation = Quaternion.Euler(12,0,24);
            var ballRenderer = ball.GetComponent<MeshRenderer>();
            ballRenderer.sharedMaterial = MaterialFor("Roller");
            ballRenderer.sharedMaterial.SetColor("_Accent", ProjectStyle.Accent);
            ballRenderer.shadowCastingMode = ShadowCastingMode.Off;

            var snow = new GameObject("Interactive Snow");
            snow.AddComponent<SnowGrid>();
            var renderer = snow.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = MaterialFor("Surface");
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var control = snow.AddComponent<InteractiveSnow>();
            control.roller = ball.transform;
            control.powder = CreatePowder();
            control.simulation = AssetDatabase.LoadAssetAtPath<ComputeShader>(Root+"Shaders/Snow/SnowStamp.compute");

            var volume = new GameObject("Global Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Root+"Art/Lightning/LightningVolumeProfile.asset");
            var camera = Object.FindFirstObjectByType<Camera>();
            camera.fieldOfView = 44;
            camera.farClipPlane = 100;
            camera.allowHDR = true;
            control.hints = SnowHintBuilder.Create();
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var orbit = camera.gameObject.AddComponent<OrbitCamera>();
            orbit.target = new Vector3(0,.15f,0);
            orbit.distance = 10.3f;
            orbit.pitch = 36;
            orbit.yaw = 12;
            orbit.autoRotateSpeed = 0;
            orbit.distanceLimits = new Vector2(3,18);
            orbit.pitchLimits = new Vector2(10,85);
            orbit.dragWithRightButton = true;
            var rotation = Quaternion.Euler(orbit.pitch,orbit.yaw,0);
            camera.transform.SetPositionAndRotation(orbit.target - rotation * Vector3.forward * orbit.distance, rotation);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene, Path)) throw new System.IO.IOException(Path);
            BuildScenes.Add(Path);
            Debug.Log("Interactive Snow scene built: " + Path);
        }

        static ParticleSystem CreatePowder()
        {
            var particles = new GameObject("Snow spray").AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 1.1f;
            main.maxParticles = 220;
            main.playOnAwake = true;
            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.enabled = false;
            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f,AnimationCurve.EaseInOut(0,1,1,0));
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Root+"VFX/Materials/M_VFX_Snowflake.mat");
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return particles;
        }

        static Material MaterialFor(string name)
        {
            string path = Root + "Art/Snow/M_Snow_" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(Shader.Find("Portfolio/Snow/" + name));
                AssetDatabase.CreateAsset(mat,path);
            }
            return mat;
        }
    }
}
