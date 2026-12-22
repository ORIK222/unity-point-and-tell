using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
#if POINT_UGUI
using UnityEngine.UI;
#endif
#if POINT_URP
using UnityEngine.Rendering.Universal;
#endif

namespace PointAndTell
{
    /// Finds what is under a pixel of the game. Objects are drawn with a number instead of a colour, so they need no collider.
    /// Pixels are counted from the lower left corner, like everywhere in Unity.
    internal sealed class ObjectPicker
    {
        internal struct Hit
        {
            public GameObject Target;
            public Camera Camera;
            /// Where the click landed in the world. Not set for the interface.
            public Vector3? Point;
            /// The way the surface faces, if it is known.
            public Vector3? Normal;
            /// Along the ray, which starts at the near plane. Only good for comparing hits.
            public float Distance;
            public float FromCamera => Vector3.Distance(Camera.transform.position,Point.Value);
            /// Set for the interface: its rectangle in game pixels.
            public Rect? Area;
        }

        /// How the person looks at a pixel, also where there is no object.
        internal struct View
        {
            public Camera Camera;
            public Ray Ray;
            /// From 0 to 1, from the lower left corner.
            public Vector2 At;
        }

        const int MapSize = 960;
        /// Unity can test a ray against a mesh without a collider, but keeps that to itself.
        static readonly MethodInfo RayMesh = typeof(UnityEditor.HandleUtility).GetMethod("IntersectRayMesh",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic,null,
            new[] { typeof(Ray),typeof(Mesh),typeof(Matrix4x4),typeof(RaycastHit).MakeByRefType() },null);
        static readonly int Id = Shader.PropertyToID("_PointId"), Tex = Shader.PropertyToID("_PointTex"), TexST = Shader.PropertyToID("_PointTexST"),
            Cutoff = Shader.PropertyToID("_PointCutoff"), VertexAlpha = Shader.PropertyToID("_PointVertexAlpha"),
            BaseMap = Shader.PropertyToID("_BaseMap"), MainTex = Shader.PropertyToID("_MainTex"), MaterialCutoff = Shader.PropertyToID("_Cutoff");

        readonly int screenWidth, screenHeight;
        readonly List<Renderer> numbers = new List<Renderer>();
        readonly Dictionary<Renderer,int> numberOf = new Dictionary<Renderer,int>();
        readonly List<Camera> cameras = new List<Camera>();
        readonly HashSet<GameObject> hidden = new HashSet<GameObject>();
        readonly List<Mesh> baked = new List<Mesh>();
        readonly int[] map;

        internal readonly int Width, Height;

        internal ObjectPicker(int screenWidth, int screenHeight)
        {
            this.screenWidth = screenWidth;
            this.screenHeight = screenHeight;
            float scale = Mathf.Min(1,MapSize/(float)Mathf.Max(screenWidth,screenHeight));
            Width = Mathf.Max(1,Mathf.RoundToInt(screenWidth*scale));
            Height = Mathf.Max(1,Mathf.RoundToInt(screenHeight*scale));
            map = new int[Width*Height];
            Draw();
        }

        /// Leaves an object out, so that the one behind it can be picked.
        internal void Hide(GameObject target)
        {
            if (target && hidden.Add(target)) Draw();
        }

        internal bool HasHidden => hidden.Count > 0;

        internal void ShowAll()
        {
            if (hidden.Count == 0) return;
            hidden.Clear();
            Draw();
        }

        bool IsHidden(Transform node)
        {
            foreach (var target in hidden) if (target && node.IsChildOf(target.transform)) return true;
            return false;
        }

        // Drawing

        void Draw()
        {
            Array.Clear(map,0,map.Length);
            numbers.Clear();
            numberOf.Clear();
            cameras.Clear();
            var all = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(Drawable).ToArray();
            var material = new Material(Shader.Find("Hidden/PointAndTell/ObjectId")) { hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Texture2D(Width,Height,TextureFormat.RGBA32,false,true);
            foreach (var (camera, overlay) in Cameras())
            {
                cameras.Add(camera);
                Draw(camera,overlay,all,material,pixels);
            }
            Object.DestroyImmediate(material);
            Object.DestroyImmediate(pixels);
        }

        bool Drawable(Renderer renderer) => renderer.enabled && !renderer.forceRenderingOff && renderer.isVisible &&
            renderer.shadowCastingMode != ShadowCastingMode.ShadowsOnly && !IsHidden(renderer.transform);

        /// From the back to the front. An overlay camera of URP draws on top of its base without erasing it.
        static IEnumerable<(Camera camera, bool overlay)> Cameras()
        {
            foreach (var camera in Camera.allCameras.Where(c => c.cameraType == CameraType.Game && !c.targetTexture && c.targetDisplay == 0).OrderBy(c => c.depth))
            {
#if POINT_URP
                if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset && camera.TryGetComponent<UniversalAdditionalCameraData>(out var data))
                {
                    if (data.renderType == CameraRenderType.Overlay) continue;
                    yield return (camera,false);
                    if (data.cameraStack != null) foreach (var top in data.cameraStack) if (top && top.isActiveAndEnabled) yield return (top,true);
                    continue;
                }
#endif
                yield return (camera,camera.clearFlags == CameraClearFlags.Depth || camera.clearFlags == CameraClearFlags.Nothing);
            }
        }

        static Rect ViewOf(Camera camera)
        {
            var r = camera.rect;
            return Rect.MinMaxRect(Mathf.Clamp01(r.xMin),Mathf.Clamp01(r.yMin),Mathf.Clamp01(r.xMax),Mathf.Clamp01(r.yMax));
        }

        void Draw(Camera camera, bool overlay, Renderer[] all, Material material, Texture2D pixels)
        {
            var view = ViewOf(camera);
            int left = Mathf.RoundToInt(view.xMin*Width), right = Mathf.RoundToInt(view.xMax*Width);
            int low = Mathf.RoundToInt(view.yMin*Height), high = Mathf.RoundToInt(view.yMax*Height);
            if (right <= left || high <= low) return;

            var target = RenderTexture.GetTemporary(Width,Height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
            var commands = new CommandBuffer { name = "Point and Tell" };
            commands.SetRenderTarget(target);
            commands.ClearRenderTarget(true,true,Color.clear);
            commands.SetViewport(new Rect(left,low,right-left,high-low));
            commands.SetViewProjectionMatrices(camera.worldToCameraMatrix,camera.projectionMatrix);
            var planes = GeometryUtility.CalculateFrustumPlanes(camera);
            foreach (var renderer in all)
            {
                if ((camera.cullingMask & 1 << renderer.gameObject.layer) == 0 || !GeometryUtility.TestPlanesAABB(planes,renderer.bounds)) continue;
                Add(commands,renderer,material,camera);
            }
            Graphics.ExecuteCommandBuffer(commands);
            commands.Release();
            foreach (var mesh in baked) Object.DestroyImmediate(mesh);
            baked.Clear();

            var active = RenderTexture.active;
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0,0,Width,Height),0,0,false);
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(target);

            var colors = pixels.GetRawTextureData<Color32>();
            for (int y = low; y < high; y++)
            for (int x = left; x < right; x++)
            {
                int at = y*Width+x;
                var c = colors[at];
                int number = c.r | c.g << 8 | c.b << 16;
                if (number != 0 || !overlay) map[at] = number;
            }
        }

        void Add(CommandBuffer commands, Renderer renderer, Material material, Camera camera)
        {
            var materials = renderer.sharedMaterials;
            int count = materials.Length;
            if (renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var filter))
            {
                if (!filter.sharedMesh) return;
                if (!renderer.isPartOfStaticBatch) count = Mathf.Min(count,filter.sharedMesh.subMeshCount);
            }
            // The places of particles with a mesh are known only to their own shader, so they are worked out here.
            Mesh pieces = null;
            if (renderer is ParticleSystemRenderer particles && particles.renderMode == ParticleSystemRenderMode.Mesh)
            {
                baked.Add(pieces = new Mesh { indexFormat = IndexFormat.UInt32 });
                particles.BakeMesh(pieces,camera,ParticleSystemBakeMeshOptions.BakePosition|ParticleSystemBakeMeshOptions.BakeRotationAndScale);
                count = Mathf.Min(count,pieces.subMeshCount);
            }
            bool soft = renderer is SpriteRenderer || renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer;
            for (int i = 0; i < count; i++)
            {
                var own = materials[i];
                if (!own) continue;
                // Fog, light shafts and other volumes around the camera are not what anybody points at.
                if (!soft && own.renderQueue > (int)RenderQueue.GeometryLast && renderer.bounds.Contains(camera.transform.position)) continue;
                if (!numberOf.TryGetValue(renderer,out int number))
                {
                    numbers.Add(renderer);
                    numberOf[renderer] = number = numbers.Count;
                }
                Texture texture = null;
                var st = new Vector4(1,1,0,0);
                float cutoff = 0;
                if (renderer is SpriteRenderer sprite)
                {
                    texture = sprite.sprite ? sprite.sprite.texture : null;
                    cutoff = .1f;
                }
                else if (soft || own.IsKeywordEnabled("_ALPHATEST_ON") || own.renderQueue >= (int)RenderQueue.AlphaTest && own.renderQueue <= (int)RenderQueue.GeometryLast)
                {
                    int slot = own.HasTexture(BaseMap) ? BaseMap : own.HasTexture(MainTex) ? MainTex : 0;
                    if (slot != 0 && (texture = own.GetTexture(slot)))
                    {
                        var tiling = own.GetTextureScale(slot);
                        var offset = own.GetTextureOffset(slot);
                        st = new Vector4(tiling.x,tiling.y,offset.x,offset.y);
                        cutoff = soft ? .15f : own.HasFloat(MaterialCutoff) ? Mathf.Max(.01f,own.GetFloat(MaterialCutoff)) : .5f;
                    }
                }
                commands.SetGlobalTexture(Tex,texture ? texture : Texture2D.whiteTexture);
                commands.SetGlobalVector(TexST,st);
                commands.SetGlobalFloat(Cutoff,cutoff);
                commands.SetGlobalFloat(VertexAlpha,soft ? 1 : 0);
                commands.SetGlobalVector(Id,new Vector4((number & 255)/255f,(number >> 8 & 255)/255f,(number >> 16 & 255)/255f,1));
                if (pieces) commands.DrawMesh(pieces,Matrix4x4.identity,material,i,0);
                else commands.DrawRenderer(renderer,material,i,0);
            }
        }

        // Picking

        internal bool TryPick(Vector2 pixel, out Hit hit)
        {
            hit = default;
            if (pixel.x < 0 || pixel.y < 0 || pixel.x >= screenWidth || pixel.y >= screenHeight) return false;
#if POINT_UGUI
            if (PickInterface(pixel,out hit)) return true;
#endif
            bool found = PickWorld(pixel,out hit);
#if POINT_UGUI
            if (PickWorldInterface(pixel,found ? hit.Distance : float.MaxValue,out var panel))
            {
                hit = panel;
                return true;
            }
#endif
            return found;
        }

        internal View ViewAt(Vector2 pixel)
        {
            var camera = CameraAt(pixel,-1);
            return new View { Camera = camera,Ray = camera ? RayAt(camera,pixel) : default,At = new Vector2(pixel.x/screenWidth,pixel.y/screenHeight) };
        }

        Camera CameraAt(Vector2 pixel, int layer)
        {
            var at = new Vector2(pixel.x/screenWidth,pixel.y/screenHeight);
            for (int i = cameras.Count-1; i >= 0; i--)
                if (cameras[i] && ViewOf(cameras[i]).Contains(at) && (layer < 0 || (cameras[i].cullingMask & 1 << layer) != 0)) return cameras[i];
            return null;
        }

        Ray RayAt(Camera camera, Vector2 pixel)
        {
            var view = camera.rect;
            return camera.ViewportPointToRay(new Vector3((pixel.x/screenWidth-view.x)/view.width,(pixel.y/screenHeight-view.y)/view.height));
        }

        bool PickWorld(Vector2 pixel, out Hit hit)
        {
            hit = default;
            int x = Mathf.Min((int)(pixel.x/screenWidth*Width),Width-1), y = Mathf.Min((int)(pixel.y/screenHeight*Height),Height-1);
            int number = map[y*Width+x];
            var renderer = number > 0 && number <= numbers.Count ? numbers[number-1] : null;
            var camera = CameraAt(pixel,renderer ? renderer.gameObject.layer : -1);
            if (!camera) return false;

            var ray = RayAt(camera,pixel);
            var contacts = Physics.RaycastAll(ray,camera.farClipPlane,camera.cullingMask,QueryTriggerInteraction.Ignore);
            Array.Sort(contacts,(a,b) => a.distance.CompareTo(b.distance));
            float distance = float.MaxValue;
            Vector3? normal = null;
            if (renderer && Touch(renderer,ray,out var touched))
            {
                distance = touched.distance;
                normal = touched.normal;
            }
            else if (renderer)
            {
                if (!renderer.bounds.IntersectRay(ray,out distance)) distance = Vector3.Distance(ray.origin,renderer.bounds.center);
                distance = Mathf.Max(0,distance);
                foreach (var contact in contacts)
                    if (contact.transform.IsChildOf(renderer.transform) || renderer.transform.IsChildOf(contact.collider.transform))
                    {
                        distance = contact.distance;
                        normal = contact.normal;
                        break;
                    }
            }
            // Terrain is not a renderer, so only its collider knows that it is in front.
            foreach (var contact in contacts)
            {
                if (contact.distance >= distance) break;
                if (renderer && !(contact.collider is TerrainCollider) || IsHidden(contact.transform)) continue;
                hit = new Hit { Target = contact.collider.gameObject, Camera = camera, Point = contact.point, Normal = contact.normal, Distance = contact.distance };
                return true;
            }
            if (!renderer) return false;
            hit = new Hit { Target = renderer.gameObject, Camera = camera, Point = ray.GetPoint(distance), Normal = normal, Distance = distance };
            return true;
        }

        /// The exact place on a mesh. Meshes that were joined for static batching hold other objects too and are left to their colliders.
        static bool Touch(Renderer renderer, Ray ray, out RaycastHit touched)
        {
            touched = default;
            if (RayMesh == null || renderer.isPartOfStaticBatch) return false;
            Mesh mesh = null, pose = null;
            if (renderer is SkinnedMeshRenderer skin && skin.sharedMesh) skin.BakeMesh(mesh = pose = new Mesh(),true);
            else if (renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var filter)) mesh = filter.sharedMesh;
            if (!mesh) return false;
            var values = new object[] { ray,mesh,renderer.localToWorldMatrix,null };
            bool found = (bool)RayMesh.Invoke(null,values);
            if (found) touched = (RaycastHit)values[3];
            if (pose) Object.DestroyImmediate(pose);
            return found;
        }

#if POINT_UGUI
        IEnumerable<Graphic> Graphics2D(bool world) => Object.FindObjectsByType<Graphic>(FindObjectsSortMode.None).Where(g =>
            g.isActiveAndEnabled && g.canvas && g.canvas.isActiveAndEnabled && g.canvas.rootCanvas.renderMode == RenderMode.WorldSpace == world &&
            !g.canvasRenderer.cull && g.color.a*g.canvasRenderer.GetInheritedAlpha() > .05f && !IsHidden(g.transform));

        static Camera CameraOf(Canvas canvas) => canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.rootCanvas.worldCamera;

        bool PickInterface(Vector2 pixel, out Hit hit)
        {
            hit = default;
            var top = Graphics2D(false)
                .Where(g => RectTransformUtility.RectangleContainsScreenPoint(g.rectTransform,pixel,CameraOf(g.canvas)))
                .OrderBy(g => CameraOf(g.canvas) ? 0 : 1)
                .ThenBy(g => SortingLayer.GetLayerValueFromID(g.canvas.sortingLayerID))
                .ThenBy(g => g.canvas.sortingOrder)
                .ThenBy(g => g.depth)
                .LastOrDefault();
            if (!top) return false;
            hit = new Hit { Target = top.gameObject, Camera = CameraOf(top.canvas), Area = AreaOf(top.rectTransform) };
            return true;
        }

        bool PickWorldInterface(Vector2 pixel, float nearest, out Hit hit)
        {
            hit = default;
            foreach (var graphic in Graphics2D(true).OrderBy(g => g.depth))
            {
                var camera = CameraAt(pixel,graphic.gameObject.layer);
                if (!camera) continue;
                var ray = RayAt(camera,pixel);
                var plane = new Plane(graphic.transform.forward,graphic.transform.position);
                if (!plane.Raycast(ray,out float distance) || distance > nearest+.02f) continue;
                var point = ray.GetPoint(distance);
                if (!graphic.rectTransform.rect.Contains(graphic.transform.InverseTransformPoint(point))) continue;
                nearest = distance;
                hit = new Hit { Target = graphic.gameObject, Camera = camera, Point = point, Distance = distance, Area = AreaOf(graphic.rectTransform,camera) };
            }
            return hit.Target;
        }

        Rect AreaOf(RectTransform node, Camera camera = null)
        {
            var corners = new Vector3[4];
            node.GetWorldCorners(corners);
            if (!camera && node.GetComponentInParent<Canvas>() is Canvas canvas) camera = CameraOf(canvas);
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (var corner in corners)
            {
                Vector2 p = corner;
                if (camera)
                {
                    var v = camera.WorldToViewportPoint(corner);
                    p = new Vector2((camera.rect.x+v.x*camera.rect.width)*screenWidth,(camera.rect.y+v.y*camera.rect.height)*screenHeight);
                }
                min = Vector2.Min(min,p);
                max = Vector2.Max(max,p);
            }
            return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        }
#endif

        /// Pixels of the map that belong to an object and everything below it.
        internal bool[] Mask(GameObject subject)
        {
            var mask = new bool[map.Length];
            if (!subject) return mask;
#if POINT_UGUI
            if (subject.transform is RectTransform node && subject.GetComponentInParent<Canvas>() is Canvas canvas)
            {
                var area = AreaOf(node,canvas.rootCanvas.renderMode == RenderMode.WorldSpace ? CameraAt(new Vector2(screenWidth*.5f,screenHeight*.5f),subject.layer) : null);
                int left = Mathf.Clamp(Mathf.FloorToInt(area.xMin/screenWidth*Width),0,Width), right = Mathf.Clamp(Mathf.CeilToInt(area.xMax/screenWidth*Width),0,Width);
                int low = Mathf.Clamp(Mathf.FloorToInt(area.yMin/screenHeight*Height),0,Height), high = Mathf.Clamp(Mathf.CeilToInt(area.yMax/screenHeight*Height),0,Height);
                for (int y = low; y < high; y++) for (int x = left; x < right; x++) mask[y*Width+x] = true;
                return mask;
            }
#endif
            var mine = new bool[numbers.Count+1];
            for (int i = 0; i < numbers.Count; i++) mine[i+1] = numbers[i] && numbers[i].transform.IsChildOf(subject.transform);
            for (int i = 0; i < map.Length; i++) mask[i] = mine[map[i]];
            return mask;
        }
    }
}
