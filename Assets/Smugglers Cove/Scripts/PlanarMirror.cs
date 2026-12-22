using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SmugglersCove
{
    /// Draws the cove upside down for the water, which shows it as a reflection.
    [ExecuteAlways]
    public sealed class PlanarMirror : MonoBehaviour
    {
        [SerializeField] Camera viewer;
        [SerializeField] LayerMask layers = ~(1 << 4);
        [SerializeField, Range(.25f,1)] float resolution = .5f;

        static readonly int Mirror = Shader.PropertyToID("_CoveMirror");
        Camera eye;
        RenderTexture picture;

        void LateUpdate() => Render();

        void OnDisable()
        {
            if (eye) DestroyImmediate(eye.gameObject);
            if (picture) DestroyImmediate(picture);
        }

        public void Render()
        {
            if (!viewer) return;
            int w = Mathf.Max(16,(int)(viewer.pixelWidth*resolution)), h = Mathf.Max(16,(int)(viewer.pixelHeight*resolution));
            if (!eye)
            {
                eye = new GameObject("Mirror",typeof(Camera)) { hideFlags = HideFlags.HideAndDontSave }.GetComponent<Camera>();
                eye.enabled = false;
                var data = eye.GetUniversalAdditionalCameraData();
                data.renderShadows = false;
                data.renderPostProcessing = false;
                data.requiresColorOption = data.requiresDepthOption = CameraOverrideOption.Off;
            }
            if (!picture || picture.width != w || picture.height != h)
            {
                if (picture) DestroyImmediate(picture);
                picture = new RenderTexture(w,h,24,RenderTextureFormat.DefaultHDR) { hideFlags = HideFlags.HideAndDontSave,wrapMode = TextureWrapMode.Clamp };
            }

            float height = transform.position.y;
            var flip = Matrix4x4.Translate(Vector3.up*height*2)*Matrix4x4.Scale(new Vector3(1,-1,1));
            eye.fieldOfView = viewer.fieldOfView;
            eye.aspect = viewer.aspect;
            eye.nearClipPlane = viewer.nearClipPlane;
            eye.farClipPlane = viewer.farClipPlane;
            eye.clearFlags = CameraClearFlags.Skybox;
            eye.cullingMask = layers;
            eye.targetTexture = picture;
            var from = viewer.transform;
            eye.transform.SetPositionAndRotation(flip.MultiplyPoint(from.position),Quaternion.LookRotation(flip.MultiplyVector(from.forward),flip.MultiplyVector(from.up)));
            eye.worldToCameraMatrix = viewer.worldToCameraMatrix*flip;
            // Everything below the water is cut off.
            var toEye = eye.worldToCameraMatrix;
            var point = toEye.MultiplyPoint(Vector3.up*(height-.03f));
            var normal = toEye.MultiplyVector(Vector3.up).normalized;
            eye.projectionMatrix = viewer.projectionMatrix;
            eye.projectionMatrix = eye.CalculateObliqueMatrix(new Vector4(normal.x,normal.y,normal.z,-Vector3.Dot(point,normal)));

            GL.invertCulling = true;
            eye.Render();
            GL.invertCulling = false;
            Shader.SetGlobalTexture(Mirror,picture);
        }
    }
}
