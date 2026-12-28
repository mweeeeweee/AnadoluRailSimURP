using System.Collections.Generic;
using UnityEngine;

namespace AnadoluRailSim.TrackSplineAndLOD
{
    /// <summary>
    /// Builds continuous extruded Vignoles steel rails, ballast roadbed, and chunked LODGroup
    /// sleepers + rail fastener clips ready for Unity Occlusion Culling and mobile 60 FPS rendering.
    /// </summary>
    [RequireComponent(typeof(TrackSplineEvaluator))]
    public class TrackLODBuilder : MonoBehaviour
    {
        [Header("Materials")]
        public Material RailHeadMaterial;
        public Material BallastMaterial;
        public Material SleeperMaterial;
        public Material FastenerMaterial;

        [Header("LOD & Chunk Settings")]
        public float ChunkLengthMeters = 60f;
        public float SleeperSpacingMeters = 0.78f;
        [Range(0.1f, 0.8f)] public float Lod0ScreenHeight = 0.35f;
        [Range(0.02f, 0.4f)] public float Lod1ScreenHeight = 0.12f;

        [Header("Build Options")]
        public bool BuildOnStart = true;

        private TrackSplineEvaluator _track;
        private Transform _generatedRoot;

        private void Start()
        {
            if (BuildOnStart)
            {
                BuildTrackGeometry();
            }
        }

        [ContextMenu("Build Track Geometry & LOD Chunks")]
        public void BuildTrackGeometry()
        {
            _track = GetComponent<TrackSplineEvaluator>();
            _track.RebuildCache();

            if (_generatedRoot != null)
            {
                if (Application.isPlaying) Destroy(_generatedRoot.gameObject);
                else DestroyImmediate(_generatedRoot.gameObject);
            }

            _generatedRoot = new GameObject("GeneratedTrack").transform;
            _generatedRoot.SetParent(transform, false);

            // Continuous ballast embankment ribbon + twin metallic Vignoles rails
            CreateRibbonMesh("BallastRoadbed", BuildBallastProfile(), BallastMaterial, 0.25f, skipBridges: true);

            float halfGauge = _track.RailGauge * 0.5f;
            float headY = _track.RailHeadHeight;
            CreateRibbonMesh("Rail_Left", BuildRailProfile(-halfGauge, headY), RailHeadMaterial, 0.5f, skipBridges: false);
            CreateRibbonMesh("Rail_Right", BuildRailProfile(halfGauge, headY), RailHeadMaterial, 0.5f, skipBridges: false);

            // Chunked LODGroup sleepers & fastener clips for mobile performance + occlusion culling
            BuildSleeperLODChunks();
        }

        private Vector2[] BuildBallastProfile()
        {
            return new[]
            {
                new Vector2(-4.2f, -1.6f),
                new Vector2(-2.15f, 0.02f),
                new Vector2(2.15f, 0.02f),
                new Vector2(4.2f, -1.6f)
            };
        }

        private Vector2[] BuildRailProfile(float centerX, float topY)
        {
            float baseY = topY - 0.15f;
            return new[]
            {
                new Vector2(centerX - 0.07f, baseY),
                new Vector2(centerX - 0.042f, topY),
                new Vector2(centerX + 0.042f, topY),
                new Vector2(centerX + 0.07f, baseY)
            };
        }

        private void CreateRibbonMesh(string meshName, Vector2[] profile, Material mat, float uvVScale, bool skipBridges)
        {
            float totalLen = _track.TotalLength;
            int segs = Mathf.Clamp(Mathf.RoundToInt(totalLen / 3.0f), 120, 900);
            int pCount = profile.Length;

            List<Vector3> verts = new List<Vector3>((segs + 1) * pCount);
            List<Vector2> uvs = new List<Vector2>((segs + 1) * pCount);
            List<int> tris = new List<int>(segs * (pCount - 1) * 6);

            for (int i = 0; i <= segs; i++)
            {
                float s = (i / (float)segs) * totalLen;
                TrackFrame f = _track.EvaluateAtDistance(s);
                float vCoord = s * uvVScale;

                for (int j = 0; j < pCount; j++)
                {
                    Vector3 worldPos = f.Position + f.Right * profile[j].x + f.Up * profile[j].y;
                    verts.Add(_generatedRoot.InverseTransformPoint(worldPos));
                    uvs.Add(new Vector2(j / (float)(pCount - 1), vCoord));
                }
            }

            for (int i = 0; i < segs; i++)
            {
                if (skipBridges)
                {
                    TrackFrame mid = _track.EvaluateAtDistance(((i + 0.5f) / segs) * totalLen);
                    if (mid.OnBridge) continue;
                }

                for (int j = 0; j < pCount - 1; j++)
                {
                    int a = i * pCount + j;
                    int b = (i + 1) * pCount + j;
                    int c = (i + 1) * pCount + (j + 1);
                    int d = i * pCount + (j + 1);
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(a); tris.Add(c); tris.Add(d);
                }
            }

            Mesh mesh = new Mesh { name = meshName };
            mesh.indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            GameObject go = new GameObject(meshName);
            go.transform.SetParent(_generatedRoot, false);
            go.isStatic = true;
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat != null ? mat : CreateFallbackMaterial(meshName.Contains("Rail") ? new Color(0.75f, 0.78f, 0.82f) : new Color(0.32f, 0.30f, 0.27f));
        }

        private void BuildSleeperLODChunks()
        {
            float totalLen = _track.TotalLength;
            int chunkCount = Mathf.Max(1, Mathf.CeilToInt(totalLen / ChunkLengthMeters));
            float halfGauge = _track.RailGauge * 0.5f;

            Material sleeperMat = SleeperMaterial != null ? SleeperMaterial : CreateFallbackMaterial(new Color(0.55f, 0.53f, 0.49f));
            Material clipMat = FastenerMaterial != null ? FastenerMaterial : CreateFallbackMaterial(new Color(0.24f, 0.20f, 0.17f));

            Mesh boxMesh = CreateBoxMesh();

            for (int c = 0; c < chunkCount; c++)
            {
                float sStart = c * ChunkLengthMeters;
                float sEnd = Mathf.Min(totalLen, (c + 1) * ChunkLengthMeters);

                GameObject chunkGo = new GameObject($"SleeperChunk_LOD_{c:D2}");
                chunkGo.transform.SetParent(_generatedRoot, false);
                chunkGo.isStatic = true;

                List<CombineInstance> lod0Sleepers = new List<CombineInstance>();
                List<CombineInstance> lod0Clips = new List<CombineInstance>();
                List<CombineInstance> lod1Sleepers = new List<CombineInstance>();

                int sleeperIdx = 0;
                for (float s = sStart; s < sEnd; s += SleeperSpacingMeters)
                {
                    TrackFrame f = _track.EvaluateAtDistance(s);
                    Matrix4x4 trsSleeper = Matrix4x4.TRS(
                        f.Position + f.Up * 0.06f,
                        f.Rotation,
                        new Vector3(2.55f, 0.12f, 0.24f)
                    );
                    lod0Sleepers.Add(new CombineInstance { mesh = boxMesh, transform = trsSleeper });

                    // LOD1 keeps every second sleeper slightly wider to preserve silhouette
                    if (sleeperIdx % 2 == 0)
                    {
                        Matrix4x4 trsLod1 = Matrix4x4.TRS(
                            f.Position + f.Up * 0.06f,
                            f.Rotation,
                            new Vector3(2.55f, 0.12f, 0.36f)
                        );
                        lod1Sleepers.Add(new CombineInstance { mesh = boxMesh, transform = trsLod1 });
                    }

                    // 4 rail fastener clips per sleeper in LOD0 only
                    for (int side = -1; side <= 1; side += 2)
                    {
                        for (int off = -1; off <= 1; off += 2)
                        {
                            Vector3 clipPos = f.Position + f.Right * (side * halfGauge + off * 0.095f) + f.Up * 0.14f;
                            Matrix4x4 trsClip = Matrix4x4.TRS(clipPos, f.Rotation, new Vector3(0.11f, 0.055f, 0.14f));
                            lod0Clips.Add(new CombineInstance { mesh = boxMesh, transform = trsClip });
                        }
                    }

                    sleeperIdx++;
                }

                // LOD0 object (sleepers + fastener clips)
                GameObject lod0Go = CreateCombinedChild(chunkGo.transform, "LOD0_Sleepers", lod0Sleepers, sleeperMat);
                GameObject lod0ClipsGo = CreateCombinedChild(chunkGo.transform, "LOD0_Clips", lod0Clips, clipMat);

                // LOD1 object (decimated sleepers, no clips)
                GameObject lod1Go = CreateCombinedChild(chunkGo.transform, "LOD1_Sleepers", lod1Sleepers, sleeperMat);

                LODGroup lodGroup = chunkGo.AddComponent<LODGroup>();
                LOD[] lods = new LOD[]
                {
                    new LOD(Lod0ScreenHeight, new Renderer[] { lod0Go.GetComponent<Renderer>(), lod0ClipsGo.GetComponent<Renderer>() }),
                    new LOD(Lod1ScreenHeight, new Renderer[] { lod1Go.GetComponent<Renderer>() })
                };
                lodGroup.SetLODs(lods);
                lodGroup.RecalculateBounds();
            }
        }

        private GameObject CreateCombinedChild(Transform parent, string name, List<CombineInstance> combines, Material mat)
        {
            Mesh combined = new Mesh { name = name };
            combined.CombineMeshes(combines.ToArray(), true, true);
            combined.RecalculateBounds();

            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.isStatic = true;
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = combined;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private static Mesh CreateBoxMesh()
        {
            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh m = Object.Instantiate(temp.GetComponent<MeshFilter>().sharedMesh);
            if (Application.isPlaying) Destroy(temp);
            else DestroyImmediate(temp);
            return m;
        }

        private static Material CreateFallbackMaterial(Color color)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = new Material(s);
            m.color = color;
            return m;
        }
    }
}
