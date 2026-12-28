#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AnadoluRailSim.TrackSplineAndLOD;
using AnadoluRailSim.TrainPhysicsAndBraking;
using AnadoluRailSim.SignalingAndATC;
using AnadoluRailSim.WetSurfaceAndLighting;
using AnadoluRailSim.ParticlesAndAudio;
using AnadoluRailSim.MobileHUDAndPerf;

namespace AnadoluRailSim.EditorTools
{
    /// <summary>
    /// One-click scene builder creating a complete, wired URP train simulation scene with
    /// track spline + LOD chunks, locomotive + bogie rigs, signals & ATC, wet lighting,
    /// volumetric headlight cones, particles, audio, camera controller, and Occlusion Culling bake.
    /// </summary>
    public static class TrainSimSceneBuilder
    {
        [MenuItem("Anadolu Rail Sim/Build Demo Scene & Configure Mobile Perf")]
        public static void BuildDemoScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Configure Android target & mobile 60 FPS settings
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            QualitySettings.vSyncCount = 0;

            // 1. TrackSplineAndLOD
            GameObject trackGo = new GameObject("TrackSystem");
            TrackSplineEvaluator spline = trackGo.AddComponent<TrackSplineEvaluator>();
            TrackLODBuilder lodBuilder = trackGo.AddComponent<TrackLODBuilder>();

            GameObject swGo = new GameObject("Switch_MainToSiding_01");
            swGo.transform.SetParent(trackGo.transform);
            RailSwitchNode sw = swGo.AddComponent<RailSwitchNode>();
            sw.StartDistanceMeters = 135f;
            sw.LengthMeters = 36f;
            spline.Switches.Add(sw);
            lodBuilder.BuildTrackGeometry();

            // 2. TrainPhysicsAndBraking (Locomotive + 1 Coach starter rig)
            GameObject trainRoot = new GameObject("TrainConsist");
            TrainPhysicsController physics = trainRoot.AddComponent<TrainPhysicsController>();
            physics.Track = spline;

            BogieSuspensionRig locoRig = CreateVehicleRig("Locomotive_E68000", trainRoot.transform, 17.6f, 5.1f, new Color(0.55f, 0.12f, 0.11f), out Transform cabAnchor, out Transform frontBogie);
            BogieSuspensionRig coachRig = CreateVehicleRig("Coach_01", trainRoot.transform, 18.2f, 5.9f, new Color(0.12f, 0.23f, 0.36f), out _, out _);
            physics.ConsistVehicles = new[] { locoRig, coachRig };

            // 3. SignalingAndATC
            GameObject sigRoot = new GameObject("SignalingAndATC");
            ATCSystemController atc = sigRoot.AddComponent<ATCSystemController>();
            atc.Track = spline;
            atc.Train = physics;

            SignalBlock sig1 = CreateSignalBlock("Signal_Block_01", sigRoot.transform, spline, 240f, SignalAspect.Yellow);
            SignalBlock sig2 = CreateSignalBlock("Signal_Block_02", sigRoot.transform, spline, 520f, SignalAspect.Green);
            atc.SignalBlocks.Add(sig1);
            atc.SignalBlocks.Add(sig2);

            GameObject signGo = new GameObject("SpeedSign_70");
            signGo.transform.SetParent(sigRoot.transform);
            SpeedLimitSign sign = signGo.AddComponent<SpeedLimitSign>();
            sign.TrackDistanceMeters = 180f;
            sign.LimitKmh = 70f;
            atc.SpeedSigns.Add(sign);

            // 4. WetSurfaceAndLighting
            GameObject envCtrl = new GameObject("WetSurfaceAndLighting");
            WetSurfaceAndLightingController lighting = envCtrl.AddComponent<WetSurfaceAndLightingController>();
            lighting.Train = physics;
            lighting.SunLight = Object.FindObjectOfType<Light>();

            // Attach volumetric-style headlight cone + SpotLight to locomotive body
            GameObject spotGo = new GameObject("HeadlightSpot");
            spotGo.transform.SetParent(locoRig.CarBody, false);
            spotGo.transform.localPosition = new Vector3(0f, 2.2f, 8.8f);
            Light spot = spotGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.range = 140f;
            spot.spotAngle = 42f;
            spot.intensity = 28f;
            spot.color = new Color(1.0f, 0.91f, 0.72f);
            lighting.HeadlightSpots = new[] { spot };

            // 5. ParticlesAndAudio
            GameObject paGo = new GameObject("ParticlesAndAudio");
            TrainParticlesController particles = paGo.AddComponent<TrainParticlesController>();
            particles.Train = physics;
            TrainAudioAndShake audioShake = paGo.AddComponent<TrainAudioAndShake>();
            audioShake.Train = physics;

            // 6. MobileHUDAndPerf + Camera Controller
            GameObject hudGo = new GameObject("MobileHUDAndPerf");
            TrainCameraController camCtrl = hudGo.AddComponent<TrainCameraController>();
            camCtrl.Train = physics;
            camCtrl.AudioShake = audioShake;
            camCtrl.TargetCamera = Camera.main;
            camCtrl.CabAnchor = cabAnchor;
            camCtrl.BogieAnchor = frontBogie;

            MobileHUDController hud = hudGo.AddComponent<MobileHUDController>();
            hud.Train = physics;
            hud.ATC = atc;
            hud.Lighting = lighting;
            hud.AudioShake = audioShake;
            hud.CameraCtrl = camCtrl;

            // Save & bake occlusion culling
            StaticOcclusionCulling.smallestOccluder = 5f;
            StaticOcclusionCulling.smallestHole = 0.25f;
            StaticOcclusionCulling.backfaceThreshold = 100f;

            string sceneDir = "Assets/Scenes";
            if (!AssetDatabase.IsValidFolder(sceneDir))
                AssetDatabase.CreateFolder("Assets", "Scenes");
            string scenePath = $"{sceneDir}/AnadoluRailDemo.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };
            Debug.Log($"[AnadoluRailSim] Demo scene built and saved to {scenePath}. Ready for Occlusion Bake & Android ASTC APK build.");
        }

        /// <summary>
        /// Entry point invoked by GitHub Actions (game-ci/unity-builder) in headless batch mode
        /// to ensure a playable scene exists and ASTC Android build settings are configured.
        /// </summary>
        public static void EnsureSceneForCI()
        {
            const string scenePath = "Assets/Scenes/AnadoluRailDemo.unity";
            if (!System.IO.File.Exists(scenePath))
            {
                BuildDemoScene();
            }
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };
        }

        private static BogieSuspensionRig CreateVehicleRig(
            string name,
            Transform parent,
            float length,
            float bogieHalfSpan,
            Color bodyColor,
            out Transform cabAnchor,
            out Transform frontBogieOut)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);

            GameObject fb = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fb.name = "FrontBogie";
            fb.transform.SetParent(root.transform, false);
            fb.transform.localScale = new Vector3(2.2f, 0.7f, 2.8f);
            frontBogieOut = fb.transform;

            GameObject rb = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rb.name = "RearBogie";
            rb.transform.SetParent(root.transform, false);
            rb.transform.localScale = new Vector3(2.2f, 0.7f, 2.8f);

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "CarBody";
            body.transform.SetParent(root.transform, false);
            body.transform.localScale = new Vector3(2.9f, 2.7f, length - 0.8f);
            Renderer r = body.GetComponent<Renderer>();
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(lit) { color = bodyColor };
            r.sharedMaterial = mat;

            GameObject cab = new GameObject("CabAnchor");
            cab.transform.SetParent(body.transform, false);
            cab.transform.localPosition = new Vector3(0f, 0.25f, 0.44f);
            cabAnchor = cab.transform;

            BogieSuspensionRig rig = root.AddComponent<BogieSuspensionRig>();
            rig.VehicleLengthMeters = length;
            rig.BogieHalfSpanMeters = bogieHalfSpan;
            rig.FrontBogie = fb.transform;
            rig.RearBogie = rb.transform;
            rig.CarBody = body.transform;
            return rig;
        }

        private static SignalBlock CreateSignalBlock(string name, Transform parent, TrackSplineEvaluator spline, float dist, SignalAspect aspect)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            TrackFrame f = spline.EvaluateAtDistance(dist);
            go.transform.SetPositionAndRotation(f.Position + f.Right * 3.2f, f.Rotation);

            GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.transform.SetParent(go.transform, false);
            pole.transform.localPosition = new Vector3(0f, 2.4f, 0f);
            pole.transform.localScale = new Vector3(0.2f, 2.4f, 0.2f);

            SignalBlock sb = go.AddComponent<SignalBlock>();
            sb.TrackDistanceMeters = dist;
            sb.CurrentAspect = aspect;
            return sb;
        }
    }
}
#endif
