using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PointAndTell.Tests
{
    public sealed class PickerTests
    {
        const int W = 1600, H = 900;
        Camera camera;

        [SetUp]
        public void Open()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            camera = new GameObject("Eye").AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 4.5f;
            camera.aspect = W/(float)H;
            camera.transform.position = new Vector3(0,0,-10);
        }

        static GameObject Cube(string name, float x, float y, float z = 0, bool collider = false)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.position = new Vector3(x,y,z);
            if (!collider) Object.DestroyImmediate(cube.GetComponent<Collider>());
            return cube;
        }

        /// The camera sees 16 by 9 metres, so a metre is 100 pixels.
        static Vector2 Pixel(float x, float y) => new Vector2((x+8)*100,(y+4.5f)*100);

        ObjectPicker Look()
        {
            var target = new RenderTexture(W,H,24);
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = null;
            camera.aspect = W/(float)H;
            Object.DestroyImmediate(target);
            return new ObjectPicker(W,H);
        }

        static string NameAt(ObjectPicker picker, float x, float y) => picker.TryPick(Pixel(x,y),out var hit) ? hit.Target.name : null;

        [Test]
        public void KnowsTheExactPlaceOnAMeshWithoutACollider()
        {
            var ramp = Cube("Ramp",0,0);
            ramp.transform.rotation = Quaternion.Euler(45,0,0);
            Assert.That(Look().TryPick(Pixel(.2f,.3f),out var hit));
            Assert.That(Vector3.Distance(hit.Point.Value,new Vector3(.2f,.3f,.3f-Mathf.Sqrt(.5f))),Is.LessThan(.01f),hit.Point.Value.ToString("0.000"));
            Assert.That(hit.Normal.HasValue);
            Assert.That(Vector3.Angle(hit.Normal.Value,new Vector3(0,1,-1)),Is.LessThan(1),hit.Normal.Value.ToString("0.000"));
        }

        [Test]
        public void DescribesAPlaceWithItsNeighbours()
        {
            Cube("Wall",0,0).transform.localScale = new Vector3(8,4,1);
            Cube("Crate",2,0,-1);
            Cube("Crate",3,0,-1);
            Cube("Far Away",-7,3,-1);
            var picker = Look();
            Assert.That(picker.TryPick(Pixel(1,0),out var hit));
            string text = ObjectReport.WritePlace(hit,picker.ViewAt(Pixel(1,0)));
            Assert.That(text,Does.Contain("Place: (1, 0, -0.5), the surface faces (0, 0, -1), a wall"));
            Assert.That(text,Does.Contain("On: Wall"));
            Assert.That(text,Does.Contain("Nearby: Crate 0.5 m"));
            Assert.That(text,Does.Not.Contain("Crate 1.5 m"),"the same name only once");
            Assert.That(text,Does.Contain("Camera: \"Eye\""));
        }

        [Test]
        public void DescribesAPlaceWithoutAnObject()
        {
            var picker = Look();
            Assert.That(picker.TryPick(Pixel(-6,3),out var hit),Is.False);
            string text = ObjectReport.WritePlace(hit,picker.ViewAt(Pixel(-6,3)));
            Assert.That(text,Does.Contain("no object is there"));
            Assert.That(text,Does.Contain("looks to the place along (0, 0, 1)"));
        }

        [Test]
        public void FindsObjectsWithoutCollidersWhereTheyAre()
        {
            Cube("Upper Left",-6,3);
            Cube("Lower Right",6,-3);
            var picker = Look();
            Assert.That(NameAt(picker,-6,3),Is.EqualTo("Upper Left"));
            Assert.That(NameAt(picker,6,-3),Is.EqualTo("Lower Right"));
            Assert.That(NameAt(picker,-6,-3),Is.Null);
            Assert.That(NameAt(picker,-5.2f,3),Is.Null);
        }

        [Test]
        public void TakesTheFrontOneAndThenWhatIsBehind()
        {
            var front = Cube("Front",0,0,-2);
            Cube("Back",0,0,2);
            var picker = Look();
            Assert.That(NameAt(picker,0,0),Is.EqualTo("Front"));
            picker.Hide(front);
            Assert.That(NameAt(picker,0,0),Is.EqualTo("Back"));
            picker.ShowAll();
            Assert.That(NameAt(picker,0,0),Is.EqualTo("Front"));
        }

        [Test]
        public void SkipsWhatTheGameDoesNotDraw()
        {
            Cube("Seen",0,0,2);
            Cube("Off",0,0,-1).GetComponent<Renderer>().enabled = false;
            var other = Cube("Other Layer",0,0,-2);
            other.layer = 4;
            camera.cullingMask = ~(1 << 4);
            Assert.That(NameAt(Look(),0,0),Is.EqualTo("Seen"));
        }

        [Test]
        public void SeesThroughCutOutHoles()
        {
            var leaf = Cube("Leaf",0,0,-2);
            leaf.transform.localScale = new Vector3(4,4,.1f);
            var texture = new Texture2D(2,1) { filterMode = FilterMode.Point,wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels(new[] { Color.white,Color.clear });
            texture.Apply();
            var material = new Material(leaf.GetComponent<Renderer>().sharedMaterial);
            material.EnableKeyword("_ALPHATEST_ON");
            material.mainTexture = texture;
            leaf.GetComponent<Renderer>().sharedMaterial = material;
            Cube("Left Wall",-1,0,2);
            Cube("Right Wall",1,0,2);
            var picker = Look();
            var names = new[] { NameAt(picker,-1,0),NameAt(picker,1,0) };
            Assert.That(names,Has.Exactly(1).EqualTo("Leaf"));
            Assert.That(names,Has.Exactly(1).Contains("Wall"));
        }

        [Test]
        public void KeepsTheTwoHalvesOfASplitScreenApart()
        {
            Cube("Middle",0,0);
            camera.rect = new Rect(0,0,.5f,1);
            camera.aspect = W*.5f/H;
            var second = Object.Instantiate(camera);
            second.rect = new Rect(.5f,0,.5f,1);
            second.aspect = camera.aspect;
            second.transform.position += Vector3.up*3;
            var target = new RenderTexture(W,H,24);
            foreach (var c in new[] { camera,second })
            {
                c.targetTexture = target;
                c.Render();
                c.targetTexture = null;
                c.aspect = W*.5f/H;
            }
            Object.DestroyImmediate(target);
            var picker = new ObjectPicker(W,H);
            Assert.That(picker.TryPick(new Vector2(400,450),out var left) && left.Camera == camera && left.Target.name == "Middle");
            Assert.That(picker.TryPick(new Vector2(1200,150),out var right) && right.Camera == second && right.Target.name == "Middle");
            Assert.That(picker.TryPick(new Vector2(1200,450),out _),Is.False);
        }

        [Test]
        public void MeasuresTheDistanceOnTheCollider()
        {
            Cube("Box",0,0,0,true);
            Physics.SyncTransforms();
            Assert.That(Look().TryPick(Pixel(0,0),out var hit));
            Assert.That(hit.FromCamera,Is.EqualTo(9.5f).Within(.01f));
            Assert.That(Vector3.Distance(hit.Point.Value,new Vector3(0,0,-.5f)),Is.LessThan(.05f));
        }

        [Test]
        public void FindsSpritesButNotTheirEmptyCorners()
        {
            var texture = new Texture2D(100,100);
            var colors = new Color[100*100];
            for (int i = 0; i < colors.Length; i++) colors[i] = i%100 < 50 ? Color.white : Color.clear;
            texture.SetPixels(colors);
            texture.Apply();
            new GameObject("Coin").AddComponent<SpriteRenderer>().sprite = Sprite.Create(texture,new Rect(0,0,100,100),Vector2.one*.5f,25,0,SpriteMeshType.FullRect);
            var picker = Look();
            Assert.That(NameAt(picker,-1,0),Is.EqualTo("Coin"));
            Assert.That(NameAt(picker,1,0),Is.Null);
        }

        [Test]
        public void FindsAnimatedCharactersInTheirPose()
        {
            var cube = Cube("Source",0,0,50);
            var source = cube.GetComponent<MeshFilter>().sharedMesh;
            var mesh = Object.Instantiate(source);
            var weights = new BoneWeight[mesh.vertexCount];
            for (int i = 0; i < weights.Length; i++) weights[i].weight0 = 1;
            mesh.boneWeights = weights;
            mesh.bindposes = new[] { Matrix4x4.identity };
            var body = new GameObject("Hero").AddComponent<SkinnedMeshRenderer>();
            var bone = new GameObject("Bone").transform;
            bone.parent = body.transform;
            bone.localPosition = new Vector3(3,1,0);
            body.sharedMesh = mesh;
            body.sharedMaterial = cube.GetComponent<Renderer>().sharedMaterial;
            body.bones = new[] { bone };
            body.rootBone = bone;
            var picker = Look();
            Assert.That(NameAt(picker,3,1),Is.EqualTo("Hero"));
            Assert.That(NameAt(picker,0,0),Is.Not.EqualTo("Hero"));
        }

        [Test]
        public void FindsParticles([Values(ParticleSystemRenderMode.Billboard,ParticleSystemRenderMode.Mesh)] ParticleSystemRenderMode mode)
        {
            var smoke = new GameObject("Smoke").AddComponent<ParticleSystem>();
            smoke.transform.position = new Vector3(0,1,0);
            var cube = Cube("Source",0,0,50);
            var look = smoke.GetComponent<ParticleSystemRenderer>();
            look.sharedMaterial = cube.GetComponent<Renderer>().sharedMaterial;
            look.renderMode = mode;
            look.mesh = cube.GetComponent<MeshFilter>().sharedMesh;
            var emission = smoke.emission;
            emission.enabled = false;
            // A system that never ran draws nothing.
            smoke.Simulate(.1f,true,true);
            smoke.Emit(new ParticleSystem.EmitParams { position = new Vector3(-3,0,0),velocity = Vector3.zero,startSize = 1,startLifetime = 100 },1);
            var picker = Look();
            Assert.That(NameAt(picker,-3,1),Is.EqualTo("Smoke"));
            Assert.That(NameAt(picker,0,1),Is.Null);
        }

        [Test]
        public void FindsTerrainAndWhatStandsOnIt()
        {
            camera.transform.SetPositionAndRotation(new Vector3(0,10,0),Quaternion.Euler(90,0,0));
            var data = new TerrainData { size = new Vector3(40,5,40) };
            var ground = Terrain.CreateTerrainGameObject(data);
            ground.name = "Ground";
            ground.transform.position = new Vector3(-20,0,-20);
            Cube("House",0,.5f);
            Physics.SyncTransforms();
            var picker = Look();
            Assert.That(NameAt(picker,0,0),Is.EqualTo("House"));
            Assert.That(NameAt(picker,3,3),Is.EqualTo("Ground"));
            Object.DestroyImmediate(ground);
            Object.DestroyImmediate(data);
        }

        [Test]
        public void MaskCoversTheWholeObject()
        {
            var parent = new GameObject("Barrel");
            Cube("Body",-1,0).transform.parent = parent.transform;
            Cube("Lid",1,0).transform.parent = parent.transform;
            var picker = Look();
            var mask = picker.Mask(parent);
            int count = 0;
            foreach (bool on in mask) if (on) count++;
            float metre = 100f*picker.Width/W;
            Assert.That(count,Is.EqualTo(2*metre*metre).Within(3).Percent);
        }
    }
}
