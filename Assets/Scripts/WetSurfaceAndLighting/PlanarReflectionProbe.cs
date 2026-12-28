using UnityEngine;

namespace AnadoluRailSim.WetSurfaceAndLighting
{
    /// <summary>
    /// Lightweight mobile-friendly planar reflection camera targeting a low-resolution RenderTexture
    /// for real-time wet platform and rail reflections in URP.
    /// </summary>
    public class PlanarReflectionProbe : MonoBehaviour
    {
        public Camera SourceCamera;
        public int TextureSize = 256;
        public LayerMask ReflectionLayers = ~0;
        public float ClipPlaneOffset = 0.05f;
        public Material[] TargetWetMaterials;

        private Camera _reflCam;
        private RenderTexture _reflRT;
        private static readonly int ReflectionTexProp = Shader.PropertyToID("_ReflectionTex");

        private void OnEnable()
        {
            _reflRT = new RenderTexture(TextureSize, TextureSize, 16, RenderTextureFormat.ARGB32)
            {
                name = "WetPlanarReflectionRT",
                useMipMap = false
            };

            GameObject go = new GameObject("PlanarReflectionCamera");
            go.hideFlags = HideFlags.HideAndDontSave;
            _reflCam = go.AddComponent<Camera>();
            _reflCam.enabled = false;
            _reflCam.cullingMask = ReflectionLayers;
            _reflCam.targetTexture = _reflRT;

            if (TargetWetMaterials != null)
            {
                foreach (Material m in TargetWetMaterials)
                {
                    if (m != null) m.SetTexture(ReflectionTexProp, _reflRT);
                }
            }
        }

        private void LateUpdate()
        {
            if (SourceCamera == null) SourceCamera = Camera.main;
            if (SourceCamera == null || _reflCam == null) return;

            // Mirror camera across this horizontal surface plane
            float planeY = transform.position.y + ClipPlaneOffset;
            Vector3 srcPos = SourceCamera.transform.position;
            Vector3 reflPos = new Vector3(srcPos.x, 2f * planeY - srcPos.y, srcPos.z);

            Vector3 srcFwd = SourceCamera.transform.forward;
            Vector3 reflFwd = new Vector3(srcFwd.x, -srcFwd.y, srcFwd.z);
            Vector3 srcUp = SourceCamera.transform.up;
            Vector3 reflUp = new Vector3(srcUp.x, -srcUp.y, srcUp.z);

            _reflCam.transform.position = reflPos;
            _reflCam.transform.rotation = Quaternion.LookRotation(reflFwd, reflUp);
            _reflCam.fieldOfView = SourceCamera.fieldOfView;
            _reflCam.aspect = SourceCamera.aspect;
            _reflCam.nearClipPlane = SourceCamera.nearClipPlane;
            _reflCam.farClipPlane = Mathf.Min(SourceCamera.farClipPlane, 180f);
            _reflCam.Render();
        }

        private void OnDisable()
        {
            if (_reflCam != null) DestroyImmediate(_reflCam.gameObject);
            if (_reflRT != null) _reflRT.Release();
        }
    }
}
