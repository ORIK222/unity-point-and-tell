using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Random = System.Random;

namespace SmugglersCove
{
    /// Puts the demo together from the models. Everything it makes is saved, so the scene can be opened and edited like any other.
    /// Building again overwrites the scene, the prefabs and the materials.
    public static class CoveBuilder
    {
        const string Root = "Assets/Smugglers Cove/";
        const float Deck = 1.62f, PierSink = -1.05f;

        static readonly (string name, string texture, string[] slots)[] Looks =
        {
            ("Ship Hull","dutch_ship_medium_hull",new[] { "dutch_ship_medium_hull" }),
            ("Ship Rigging","dutch_ship_medium_rigging",new[] { "dutch_ship_medium_rigging" }),
            ("Ship Sails","dutch_ship_medium_sails",new[] { "dutch_ship_medium_sails" }),
            ("Cannon","cannon_01",new[] { "cannon_01" }),
            ("Chest","treasure_chest",new[] { "treasure_chest" }),
            ("Barrel A","wooden_barrels_01_barrel01",new[] { "wooden_barrels_01_barrel01" }),
            ("Barrel B","wooden_barrels_01_barrel02",new[] { "wooden_barrels_01_barrel02" }),
            ("Barrel Staves","wooden_barrels_01_pieces",new[] { "wooden_barrels_01_pieces" }),
            ("Crate A","wooden_crate_01",new[] { "wooden_crate_01" }),
            ("Crate B","wooden_crate_02",new[] { "wooden_crate_02" }),
            ("Lantern","Lantern_01_brass",new[] { "Lantern_01_brass" }),
            ("Fort Wall","modular_fort_01_wall",new[] { "modular_fort_01_wall_1" }),
            ("Fort Trim","modular_fort_01_trim",new[] { "modular_fort_01_trim_1" }),
            ("Pier Planks","modular_wooden_pier_planks",new[] { "modular_wooden_pier_planks" }),
            ("Pier Poles","modular_wooden_pier_poles",new[] { "modular_wooden_pier_poles","modular_wooden_pier_poles.001" }),
            ("Rocks","rock_moss_set_01",new[] { "rock_moss_set_01" }),
            ("Boulder","boulder_01",new[] { "boulder_01" }),
            ("Cliff","coastal_cliff_02",new[] { "coastal_cliff_02" }),
        };

        public static void BuildAll()
        {
            PrepareTextures();
            MakeMaterials();
            PrepareModels();
            MakePrefabs();
            BuildScene();
        }

        // Textures and materials

        public static void PrepareTextures()
        {
            foreach (string file in Directory.GetFiles(Root+"Textures","*.jpg").Where(f => f.Contains("_arm_") || f.Contains("_rough_")))
            {
                bool packed = file.Contains("_arm_");
                var source = new Texture2D(2,2);
                source.LoadImage(File.ReadAllBytes(file));
                var from = source.GetPixels32();
                int size = source.width/2;
                var to = new Color32[size*size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int r = 0, g = 0, b = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        var c = from[(y*2+k/2)*source.width+x*2+k%2];
                        r += c.r; g += c.g; b += c.b;
                    }
                    // Occlusion, roughness and metal become metal, occlusion, nothing and smoothness.
                    to[y*size+x] = packed ? new Color32((byte)(b/4),(byte)(r/4),0,(byte)(255-g/4)) : new Color32(0,255,0,(byte)(255-g/4));
                }
                var result = new Texture2D(size,size,TextureFormat.RGBA32,false);
                result.SetPixels32(to);
                File.WriteAllBytes(file.Replace(packed ? "_arm_1k.jpg" : "_rough_1k.jpg","_mask.png"),result.EncodeToPNG());
                AssetDatabase.DeleteAsset(file.Replace('\\','/'));
                if (File.Exists(file)) File.Delete(file);
                Object.DestroyImmediate(source);
                Object.DestroyImmediate(result);
            }
            File.WriteAllBytes(Root+"Textures/Ripples.png",Ripples(512).EncodeToPNG());
            File.WriteAllBytes(Root+"Textures/Puff.png",Puff(256).EncodeToPNG());
            AssetDatabase.Refresh();
            foreach (string path in Directory.GetFiles(Root+"Textures").Where(f => !f.EndsWith(".meta")))
            {
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (!importer) continue;
                bool normal = path.Contains("_nor_") || path.EndsWith("Ripples.png");
                importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = !normal && !path.EndsWith("_mask.png");
                importer.maxTextureSize = path.EndsWith(".hdr") ? 2048 : 1024;
                importer.anisoLevel = 6;
                importer.mipmapEnabled = !path.EndsWith(".hdr");
                importer.wrapMode = path.EndsWith("Puff.png") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                importer.alphaIsTransparency = path.EndsWith("Puff.png") || path.Contains("sails_diff");
                importer.SaveAndReimport();
            }
        }

        /// Many small waves whose lengths fit the tile, so that it repeats without a seam.
        static Texture2D Ripples(int size)
        {
            var random = new Random(4);
            var waves = Enumerable.Range(0,70).Select(_ =>
            {
                double turn = random.NextDouble()*Mathf.PI*2, length = 2+random.NextDouble()*random.NextDouble()*26;
                var k = new Vector2(Mathf.Round((float)(System.Math.Cos(turn)*length)),Mathf.Round((float)(System.Math.Sin(turn)*length)));
                return (k,phase: (float)random.NextDouble()*6.28f,height: 1/Mathf.Pow(Mathf.Max(1,k.magnitude),1.25f));
            }).ToArray();
            var pixels = new Color[size*size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var slope = Vector2.zero;
                foreach (var w in waves) slope += w.k*(w.height*Mathf.Cos((w.k.x*x+w.k.y*y)*Mathf.PI*2/size+w.phase));
                var n = new Vector3(-slope.x*.05f,-slope.y*.05f,1).normalized;
                pixels[y*size+x] = new Color(n.x*.5f+.5f,n.y*.5f+.5f,n.z*.5f+.5f);
            }
            var texture = new Texture2D(size,size,TextureFormat.RGB24,false);
            texture.SetPixels(pixels);
            return texture;
        }

        static float Noise(float x, float y)
        {
            float sum = 0, height = .5f;
            for (int i = 0; i < 5; i++, x *= 2.03f, y *= 2.03f, height *= .5f) sum += Mathf.PerlinNoise(x+17*i,y+31*i)*height;
            return sum;
        }

        static Texture2D Puff(int size)
        {
            var pixels = new Color[size*size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x/(float)size*2-1, v = y/(float)size*2-1, n = Noise(u*2.2f+9,v*2.2f+4);
                float a = Mathf.SmoothStep(0,1,Mathf.Clamp01((1-Mathf.Sqrt(u*u+v*v)-(n-.45f)*.9f)*1.7f))*Mathf.Clamp01((1-Mathf.Max(Mathf.Abs(u),Mathf.Abs(v)))*8);
                float light = Mathf.Lerp(.72f,1,Mathf.Clamp01(v*.4f+.5f+(n-.45f)));
                pixels[y*size+x] = new Color(light,light,light,a);
            }
            var texture = new Texture2D(size,size,TextureFormat.RGBA32,false);
            texture.SetPixels(pixels);
            return texture;
        }

        static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(Root+path);

        static Material Save(Material material, string name)
        {
            string path = Root+"Materials/"+name+".mat";
            var old = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!old)
            {
                AssetDatabase.CreateAsset(material,path);
                return material;
            }
            EditorUtility.CopySerialized(material,old);
            old.name = name;
            Object.DestroyImmediate(material);
            return old;
        }

        public static void MakeMaterials()
        {
            foreach (var (name,texture,_) in Looks)
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                m.SetTexture("_BaseMap",Load<Texture2D>($"Textures/{texture}_diff_1k.jpg"));
                m.SetTexture("_BumpMap",Load<Texture2D>($"Textures/{texture}_nor_gl_1k.jpg"));
                var mask = Load<Texture2D>($"Textures/{texture}_mask.png");
                m.SetTexture("_MetallicGlossMap",mask);
                m.SetTexture("_OcclusionMap",mask);
                m.SetFloat("_Metallic",1);
                m.SetFloat("_Smoothness",1);
                m.EnableKeyword("_NORMALMAP");
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.EnableKeyword("_OCCLUSIONMAP");
                if (name == "Ship Sails" || name == "Ship Rigging")
                {
                    m.SetFloat("_Cull",(float)CullMode.Off);
                    m.doubleSidedGI = true;
                }
                if (name == "Lantern") m.SetFloat("_Cull",(float)CullMode.Off);
                m.enableInstancing = true;
                Save(m,name);
            }

            var gold = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            gold.SetColor("_BaseColor",new Color(1,.7f,.26f));
            gold.SetFloat("_Metallic",1);
            gold.SetFloat("_Smoothness",.72f);
            Save(gold,"Gold");

            var flame = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            flame.SetColor("_BaseColor",new Color(1,.6f,.2f));
            flame.SetColor("_EmissionColor",new Color(1,.42f,.1f)*14);
            flame.EnableKeyword("_EMISSION");
            flame.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            Save(flame,"Flame");

            Save(Clear(new Material(Shader.Find("Universal Render Pipeline/Lit")),new Color(1,.85f,.6f,.14f),.92f),"Glass");
            foreach (var (name,glow) in new[] { ("Smoke",0f),("Fire",7f) })
            {
                var puff = new Material(Shader.Find("Smugglers Cove/Puff"));
                puff.SetTexture("_MainTex",Load<Texture2D>("Textures/Puff.png"));
                puff.SetFloat("_Glow",glow);
                puff.SetFloat("_Soft",glow > 0 ? .15f : .9f);
                puff.SetFloat("_To",(float)(glow > 0 ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
                Save(puff,name);
            }

            var water = new Material(Shader.Find("Smugglers Cove/Water"));
            water.SetFloat("_Foam",.17f);
            water.SetTexture("_Ripples",Load<Texture2D>("Textures/Ripples.png"));
            Save(water,"Water");

            var sky = new Material(Shader.Find("Skybox/Panoramic"));
            sky.SetTexture("_MainTex",Load<Texture2D>("Textures/Sunset Sky.hdr"));
            sky.SetFloat("_Exposure",.5f);
            sky.SetColor("_Tint",new Color(.56f,.5f,.46f,.5f));
            Save(sky,"Sky");
            AssetDatabase.SaveAssets();
        }

        static Material Clear(Material m, Color color, float smoothness)
        {
            m.SetFloat("_Surface",1);
            m.SetFloat("_Blend",0);
            m.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha",(float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha",(float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite",0);
            m.SetFloat("_Smoothness",smoothness);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType","Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor",color);
            return m;
        }

        public static void PrepareModels()
        {
            foreach (string path in Directory.GetFiles(Root+"Models","*.fbx"))
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                importer.importAnimation = importer.importCameras = importer.importLights = false;
                importer.animationType = ModelImporterAnimationType.None;
                importer.importNormals = ModelImporterNormals.Import;
                importer.importTangents = ModelImporterTangents.CalculateMikk;
                importer.meshCompression = ModelImporterMeshCompression.Medium;
                importer.isReadable = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                foreach (var (name,_,slots) in Looks)
                foreach (string slot in slots) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),slot),Load<Material>("Materials/"+name+".mat"));
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),"Lantern_01_glass"),Load<Material>("Materials/Glass.mat"));
                importer.SaveAndReimport();
            }
        }

        // Prefabs

        static GameObject Node(string name, Transform parent = null, Vector3 at = default, float turn = 0)
        {
            var node = new GameObject(name);
            node.transform.SetParent(parent,false);
            node.transform.SetLocalPositionAndRotation(at,Quaternion.Euler(0,turn,0));
            return node;
        }

        /// Copies of the named parts of a model, all parts if none are named.
        static GameObject Take(string model, Transform parent, params string[] parts)
        {
            var file = Load<GameObject>("Models/"+model+".fbx");
            GameObject last = null;
            foreach (var part in file.GetComponentsInChildren<MeshRenderer>())
            {
                if (parts.Length > 0 && !parts.Contains(part.name)) continue;
                last = Node(part.name,parent);
                last.transform.SetLocalPositionAndRotation(part.transform.localPosition,part.transform.localRotation);
                last.transform.localScale = part.transform.localScale;
                last.AddComponent<MeshFilter>().sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;
                last.AddComponent<MeshRenderer>().sharedMaterials = part.sharedMaterials;
            }
            if (!last) throw new System.Exception("No such part in "+model+": "+string.Join(", ",parts));
            return last;
        }

        static void Set(Component target, params (string field, object value)[] values)
        {
            var data = new SerializedObject(target);
            foreach (var (field,value) in values)
            {
                var p = data.FindProperty(field) ?? throw new System.Exception(target.GetType().Name+" has no "+field);
                if (value is Object[] many)
                {
                    p.arraySize = many.Length;
                    for (int i = 0; i < many.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = many[i];
                }
                else if (value is Object one) p.objectReferenceValue = one;
                else if (value is float f) p.floatValue = f;
                else if (value is Vector3 v3) p.vector3Value = v3;
                else if (value is Vector2 v2) p.vector2Value = v2;
                else throw new System.Exception("Cannot set "+field);
            }
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        static T SavePrefab<T>(GameObject node) where T : Component
        {
            string path = Root+"Prefabs/"+node.name+".prefab";
            var saved = PrefabUtility.SaveAsPrefabAsset(node,path);
            Object.DestroyImmediate(node);
            return saved.GetComponent<T>();
        }

        static Light Lamp(Transform parent, Vector3 at, Color color, float intensity, float range, bool shadows = false)
        {
            var lamp = Node("Light",parent,at).AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = color;
            lamp.intensity = intensity;
            lamp.range = range;
            lamp.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            return lamp;
        }

        static ParticleSystem Burst(string name, Transform parent, string material, int count, Vector2 life, Vector2 speed, Vector2 size, float gravity, float drag, float cone, Gradient color, AnimationCurve growth)
        {
            var p = Node(name,parent).AddComponent<ParticleSystem>();
            p.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = p.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x,life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x,speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x,size.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0,Mathf.PI*2);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            var emission = p.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0,(short)count) });
            var shape = p.shape;
            shape.shapeType = cone >= 90 ? ParticleSystemShapeType.Hemisphere : ParticleSystemShapeType.Cone;
            shape.angle = Mathf.Min(cone,89);
            shape.radius = .06f;
            var limit = p.limitVelocityOverLifetime;
            limit.enabled = drag > 0;
            limit.drag = drag;
            limit.limit = 100;
            var tint = p.colorOverLifetime;
            tint.enabled = true;
            tint.color = color;
            var grow = p.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1,growth);
            var spin = p.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-.5f,.5f);
            var look = p.GetComponent<ParticleSystemRenderer>();
            look.sharedMaterial = Load<Material>("Materials/"+material+".mat");
            look.shadowCastingMode = ShadowCastingMode.Off;
            return p;
        }

        static Gradient Fade(Color from, Color to, float alpha, float full = .08f)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(from,0),new GradientColorKey(to,1) },
                new[] { new GradientAlphaKey(0,0),new GradientAlphaKey(alpha,full),new GradientAlphaKey(alpha*.55f,.45f),new GradientAlphaKey(0,1) });
            return g;
        }

        static readonly AnimationCurve Grow = new AnimationCurve(new Keyframe(0,.25f,3,3),new Keyframe(.3f,.7f),new Keyframe(1,1)), Shrink = AnimationCurve.Linear(0,1,1,.1f);
        static readonly Color SmokeColor = new Color(.78f,.74f,.7f), FireColor = new Color(1,.45f,.12f);

        public static void MakePrefabs()
        {
            // Splash
            var splash = Node("Splash");
            Burst("Drops",splash.transform,"Smoke",70,new Vector2(.5f,1.1f),new Vector2(2,7),new Vector2(.05f,.16f),1.3f,0,14,Fade(Color.white,Color.white,.9f,.02f),Shrink).transform.localRotation = Quaternion.Euler(-90,0,0);
            Burst("Spray",splash.transform,"Smoke",26,new Vector2(.7f,1.5f),new Vector2(1,3.6f),new Vector2(.6f,1.5f),.35f,1.5f,22,Fade(Color.white,Color.white,.45f),Grow).transform.localRotation = Quaternion.Euler(-90,0,0);
            foreach (var p in splash.GetComponentsInChildren<ParticleSystem>())
            {
                var main = p.main;
                main.playOnAwake = true;
            }
            var root = splash.AddComponent<ParticleSystem>();
            var emission = root.emission;
            emission.enabled = false;
            var own = root.main;
            own.duration = 2.5f;
            own.loop = false;
            own.stopAction = ParticleSystemStopAction.Destroy;
            splash.GetComponent<ParticleSystemRenderer>().enabled = false;
            var splashPrefab = SavePrefab<ParticleSystem>(splash);

            // Cannon ball
            var ball = Node("Cannon Ball");
            Take("Cannon",ball.transform,"Ball").transform.localPosition = Vector3.zero;
            var body = ball.AddComponent<Rigidbody>();
            body.mass = 6;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            ball.AddComponent<SphereCollider>().radius = .07f;
            Set(ball.AddComponent<CannonBall>(),("splash",splashPrefab));
            var ballPrefab = SavePrefab<CannonBall>(ball);

            // Cannon
            var cannon = Node("Cannon");
            var carriage = Node("Carriage",cannon.transform);
            Take("Cannon",carriage.transform,"Gun","Carriage","Wedge","Wheel 1","Wheel 2","Wheel 3","Wheel 4");
            var muzzle = Node("Muzzle",carriage.transform,new Vector3(0,.66f,1.66f));
            muzzle.transform.localRotation = Quaternion.Euler(-7,0,0);
            var smoke = Burst("Smoke",muzzle.transform,"Smoke",46,new Vector2(1.4f,3.4f),new Vector2(1.5f,9),new Vector2(.5f,1.9f),-.02f,2.6f,11,Fade(SmokeColor,SmokeColor,.55f,.04f),Grow);
            Burst("Fire",smoke.transform,"Fire",14,new Vector2(.05f,.16f),new Vector2(4,16),new Vector2(.2f,.6f),0,2,8,Fade(FireColor,FireColor,1,.02f),Shrink);
            var flash = Lamp(muzzle.transform,new Vector3(0,0,.3f),new Color(1,.6f,.25f),0,9);
            var pile = Node("Shot",cannon.transform,new Vector3(.85f,0,-.35f));
            foreach (var at in new[] { new Vector3(0,.07f,0),new Vector3(.14f,.07f,0),new Vector3(.07f,.07f,.122f),new Vector3(.07f,.185f,.041f) }) Take("Cannon",pile.transform,"Ball").transform.localPosition = at;
            var box = cannon.AddComponent<BoxCollider>();
            box.center = new Vector3(0,.42f,.4f);
            box.size = new Vector3(1.05f,.85f,2.3f);
            Set(cannon.AddComponent<Cannon>(),("muzzle",muzzle.transform),("carriage",carriage.transform),("ball",ballPrefab),("smoke",smoke),("flash",flash));
            SavePrefab<Cannon>(cannon);

            // Powder barrels
            foreach (string kind in new[] { "Barrel A","Barrel B" })
            {
                var barrel = Node("Powder "+kind);
                var whole = Node("Whole",barrel.transform);
                Take("Barrel",whole.transform,kind).transform.localPosition = Vector3.zero;
                var hull = barrel.AddComponent<CapsuleCollider>();
                hull.center = new Vector3(0,.46f,0);
                hull.radius = .37f;
                hull.height = .94f;
                var broken = Node("Staves",barrel.transform);
                var random = new Random(3);
                var staves = new List<Object>();
                for (int i = 1; i <= 17; i++)
                {
                    var stave = Take("Barrel",broken.transform,$"Piece {i:00}");
                    float turn = i/17f*Mathf.PI*2, out1 = i <= 3 ? .1f : .24f;
                    stave.transform.localPosition = new Vector3(Mathf.Cos(turn)*out1,.2f+(float)random.NextDouble()*.5f,Mathf.Sin(turn)*out1);
                    stave.transform.localRotation = Quaternion.Euler(i <= 8 ? 90 : 60+(float)random.NextDouble()*60,(float)random.NextDouble()*360,0);
                    stave.AddComponent<BoxCollider>();
                    var rigid = stave.AddComponent<Rigidbody>();
                    rigid.mass = i <= 3 ? 4 : 1;
                    rigid.interpolation = RigidbodyInterpolation.Interpolate;
                    stave.SetActive(false);
                    staves.Add(rigid);
                }
                var blast = Burst("Blast",barrel.transform,"Smoke",44,new Vector2(1.2f,3),new Vector2(1,6),new Vector2(.8f,2.4f),-.05f,3,90,Fade(new Color(.42f,.37f,.33f),SmokeColor,.7f,.05f),Grow);
                blast.transform.SetLocalPositionAndRotation(new Vector3(0,.45f,0),Quaternion.Euler(-90,0,0));
                Burst("Fire",blast.transform,"Fire",22,new Vector2(.1f,.35f),new Vector2(1,8),new Vector2(.5f,1.5f),0,3,90,Fade(FireColor,FireColor,1,.03f),Shrink);
                Burst("Sparks",blast.transform,"Fire",36,new Vector2(.4f,1.1f),new Vector2(3,10),new Vector2(.02f,.06f),1,.5f,90,Fade(FireColor,FireColor,1,.01f),Shrink);
                Set(barrel.AddComponent<PowderBarrel>(),("whole",whole),("staves",staves.ToArray()),("blast",blast));
                SavePrefab<PowderBarrel>(barrel);
            }

            // Chest
            var chest = Node("Treasure Chest");
            Take("Chest",chest.transform);
            var lid = chest.transform.Find("Lid");
            var gold = Node("Gold",chest.transform,new Vector3(0,.3f,0));
            gold.AddComponent<MeshFilter>().sharedMesh = Coins();
            gold.AddComponent<MeshRenderer>().sharedMaterial = Load<Material>("Materials/Gold.mat");
            var glow = Lamp(chest.transform,new Vector3(0,.55f,.05f),new Color(1,.72f,.3f),.7f,2.2f);
            var sparkle = Burst("Sparkle",chest.transform,"Fire",0,new Vector2(.6f,1.6f),new Vector2(.05f,.25f),new Vector2(.008f,.026f),-.03f,0,60,Fade(new Color(1,.7f,.25f),new Color(1,.7f,.25f),1,.2f),Shrink);
            sparkle.transform.SetLocalPositionAndRotation(new Vector3(0,.42f,0),Quaternion.Euler(-90,0,0));
            var loop = sparkle.main;
            loop.loop = true;
            var rate = sparkle.emission;
            rate.rateOverTime = 22;
            var area = sparkle.shape;
            area.shapeType = ParticleSystemShapeType.Box;
            area.scale = new Vector3(.75f,.35f,.05f);
            var chestBox = chest.AddComponent<BoxCollider>();
            chestBox.center = new Vector3(0,.31f,0);
            chestBox.size = new Vector3(.98f,.64f,.56f);
            Set(chest.AddComponent<TreasureChest>(),("lid",lid),("glow",glow),("sparkle",sparkle));
            SavePrefab<TreasureChest>(chest);

            // Lantern
            var lantern = Node("Ship Lantern");
            Take("Lantern",lantern.transform);
            var flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(flame.GetComponent<Collider>());
            flame.name = "Flame";
            flame.transform.SetParent(lantern.transform,false);
            flame.transform.localPosition = new Vector3(0,.098f,0);
            flame.transform.localScale = new Vector3(.016f,.036f,.016f);
            var fire = flame.GetComponent<MeshRenderer>();
            fire.sharedMaterial = Load<Material>("Materials/Flame.mat");
            fire.shadowCastingMode = ShadowCastingMode.Off;
            foreach (var r in lantern.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            var lamp = Lamp(lantern.transform,new Vector3(0,.12f,0),new Color(1,.58f,.24f),2.4f,7,true);
            var ring = lantern.AddComponent<BoxCollider>();
            ring.center = new Vector3(0,.16f,0);
            ring.size = new Vector3(.2f,.34f,.2f);
            Set(lantern.AddComponent<ShipLantern>(),("lamp",lamp),("flame",fire));
            SavePrefab<ShipLantern>(lantern);

            foreach (var (name,model,center,size) in new[] {
                ("Crate","Crate A",new Vector3(0,.16f,0),new Vector3(.83f,.34f,.41f)),("Long Crate","Crate B",new Vector3(0,.22f,0),new Vector3(.53f,.45f,1.17f)) })
            {
                var crate = Node(name);
                Take(model,crate.transform);
                var c = crate.AddComponent<BoxCollider>();
                c.center = center;
                c.size = size;
                SavePrefab<BoxCollider>(crate);
            }
            var ship = Node("Merchant Ship");
            Take("Ship",ship.transform);
            Set(ship.AddComponent<Floating>(),("lift",.12f),("roll",1.3f),("pitch",.5f),("seconds",7f));
            SavePrefab<Floating>(ship);
            AssetDatabase.SaveAssets();
        }

        /// A heap of coins as one mesh.
        static Mesh Coins()
        {
            const int Sides = 14;
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            var random = new Random(8);
            float R() => (float)random.NextDouble();
            for (int n = 0; n < 230; n++)
            {
                float x = (R()*2-1)*.41f, z = (R()*2-1)*.2f;
                float height = .09f*(1-Mathf.Pow(Mathf.Abs(x)/.43f,2))*(1-Mathf.Pow(Mathf.Abs(z)/.23f,2));
                var place = Matrix4x4.TRS(new Vector3(x,height-.02f+R()*.02f,z),Quaternion.Euler((R()-.5f)*70,R()*360,(R()-.5f)*70),Vector3.one);
                float radius = .021f+R()*.007f, half = .0018f;
                foreach (int side in new[] { 1,-1 })
                {
                    int first = points.Count;
                    for (int i = 0; i < Sides; i++)
                    {
                        float a = i*Mathf.PI*2/Sides;
                        points.Add(place.MultiplyPoint3x4(new Vector3(Mathf.Cos(a)*radius,half*side,Mathf.Sin(a)*radius)));
                        normals.Add(place.MultiplyVector(new Vector3(Mathf.Cos(a)*.25f,side,Mathf.Sin(a)*.25f)).normalized);
                    }
                    for (int i = 2; i < Sides; i++) triangles.AddRange(side > 0 ? new[] { first,first+i,first+i-1 } : new[] { first,first+i-1,first+i });
                }
                int rim = points.Count;
                for (int i = 0; i <= Sides; i++)
                {
                    float a = i*Mathf.PI*2/Sides;
                    var d = new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    foreach (int side in new[] { 1,-1 })
                    {
                        points.Add(place.MultiplyPoint3x4(d*radius+Vector3.up*half*side));
                        normals.Add(place.MultiplyVector(d));
                    }
                }
                for (int i = 0; i < Sides; i++)
                {
                    int a = rim+i*2;
                    triangles.AddRange(new[] { a,a+2,a+1,a+1,a+2,a+3 });
                }
            }
            return SaveMesh("Coins",points,normals,triangles);
        }

        static Mesh SaveMesh(string name, List<Vector3> points, List<Vector3> normals, List<int> triangles)
        {
            string path = Root+"Models/"+name+".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool fresh = !mesh;
            if (fresh) mesh = new Mesh();
            mesh.Clear();
            mesh.name = name;
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateBounds();
            if (fresh) AssetDatabase.CreateAsset(mesh,path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        // Scene

        static float Shore(float z) => 13+3.2f*Mathf.Sin(z*.055f+.4f)-Mathf.Max(0,z-34)*.18f;

        static float Ground(float x, float z)
        {
            float d = x-Shore(z), n = Noise(x*.045f+40,z*.045f+12)-.48f, fine = Noise(x*.28f+7,z*.28f+3)-.48f;
            float h = d < 0 ? -5.2f*Mathf.Pow(Mathf.Clamp01(-d/26),1.15f) : 3.1f*Mathf.SmoothStep(0,1,d/17)+3*Mathf.SmoothStep(0,1,(d-14)/50);
            return h+n*Mathf.Lerp(.7f,5.5f,Mathf.Clamp01((d-6)/40))+fine*.5f;
        }

        static GameObject Put(string prefab, Transform parent, Vector3 at, float turn)
        {
            var made = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>("Prefabs/"+prefab+".prefab"),parent);
            made.transform.SetLocalPositionAndRotation(at,Quaternion.Euler(0,turn,0));
            return made;
        }

        public static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            Light();
            var eye = Eye();
            Water(eye);
            Island();
            Pier();
            Things();
            Interface(eye);
            RenderSettings.skybox = Load<Material>("Materials/Sky.mat");
            EditorSceneManager.SaveScene(scene,Root+"Smugglers Cove.unity");
        }

        static readonly Vector3 ToSun = Quaternion.Euler(-11,-20,0)*Vector3.forward;

        static void Light()
        {
            var sun = Node("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.LookRotation(-ToSun);
            sun.color = new Color(1,.7f,.43f);
            sun.intensity = 3.4f;
            sun.shadows = LightShadows.Soft;
            sun.shadowBias = .6f;
            sun.shadowNormalBias = .4f;
            RenderSettings.sun = sun;

            // Turns the sky until its sun stands where the light comes from.
            var sky = Load<Material>("Materials/Sky.mat");
            var file = new Texture2D(2,2);
            var source = Load<Texture2D>("Textures/Sunset Sky.hdr");
            var small = RenderTexture.GetTemporary(512,256,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
            Graphics.Blit(source,small);
            RenderTexture.active = small;
            var copy = new Texture2D(512,256,TextureFormat.RGBAFloat,false,true);
            copy.ReadPixels(new Rect(0,0,512,256),0,0);
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(small);
            var pixels = copy.GetPixels();
            int best = 0;
            for (int i = 0; i < pixels.Length; i++) if (pixels[i].maxColorComponent > pixels[best].maxColorComponent) best = i;
            float u = (best%512+.5f)/512, inPicture = (.5f-u)*360, wanted = Mathf.Atan2(ToSun.z,ToSun.x)*Mathf.Rad2Deg;
            sky.SetFloat("_Rotation",Mathf.Repeat(wanted-inPicture,360));
            EditorUtility.SetDirty(sky);
            Object.DestroyImmediate(copy);
            Object.DestroyImmediate(file);

            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1.6f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = .0065f;
            RenderSettings.fogColor = new Color(.62f,.52f,.46f);

            string path = Root+"Materials/Cove Look.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (!profile) AssetDatabase.CreateAsset(profile = ScriptableObject.CreateInstance<VolumeProfile>(),path);
            foreach (var old in profile.components.ToArray()) Object.DestroyImmediate(old,true);
            profile.components.Clear();
            T Add<T>() where T : VolumeComponent
            {
                var made = profile.Add<T>(true);
                made.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(made,profile);
                made.SetAllOverridesTo(false);
                return made;
            }
            Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var bloom = Add<Bloom>();
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(.55f);
            bloom.scatter.Override(.68f);
            var color = Add<ColorAdjustments>();
            color.postExposure.Override(.45f);
            color.contrast.Override(6);
            color.saturation.Override(6);
            var vignette = Add<Vignette>();
            vignette.intensity.Override(.24f);
            vignette.smoothness.Override(.45f);
            EditorUtility.SetDirty(profile);
            var volume = Node("Look").AddComponent<Volume>();
            volume.sharedProfile = profile;
        }

        static Camera Eye()
        {
            var eye = Node("Main Camera").AddComponent<Camera>();
            eye.tag = "MainCamera";
            eye.fieldOfView = 46;
            eye.nearClipPlane = .1f;
            eye.farClipPlane = 600;
            eye.gameObject.AddComponent<AudioListener>();
            var data = eye.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.requiresColorOption = data.requiresDepthOption = CameraOverrideOption.On;
            return eye;
        }

        static void Water(Camera eye)
        {
            const int Sides = 144, Rings = 84;
            var points = new List<Vector3> { Vector3.zero };
            var triangles = new List<int>();
            for (int r = 1; r <= Rings; r++)
            {
                float radius = 34*(r/(float)Rings)+470*Mathf.Pow(r/(float)Rings,5);
                for (int s = 0; s < Sides; s++)
                {
                    float a = s*Mathf.PI*2/Sides;
                    points.Add(new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius));
                    int next = (s+1)%Sides, me = 1+(r-1)*Sides+s, side = 1+(r-1)*Sides+next;
                    if (r == 1) triangles.AddRange(new[] { 0,side,me });
                    else triangles.AddRange(new[] { me-Sides,side-Sides,me,me,side-Sides,side });
                }
            }
            var mesh = SaveMesh("Water",points,points.Select(_ => Vector3.up).ToList(),triangles);
            mesh.bounds = new Bounds(Vector3.zero,new Vector3(1010,1,1010));
            EditorUtility.SetDirty(mesh);
            var water = Node("Water");
            water.layer = 4;
            water.AddComponent<MeshFilter>().sharedMesh = mesh;
            var look = water.AddComponent<MeshRenderer>();
            look.sharedMaterial = Load<Material>("Materials/Water.mat");
            look.shadowCastingMode = ShadowCastingMode.Off;
            Set(water.AddComponent<PlanarMirror>(),("viewer",eye));
        }

        static void Island()
        {
            var island = Node("Island").transform;
            var from = new Vector3(-60,-7,-60);
            var size = new Vector3(210,22,210);
            const int Points = 257, Paint = 256;
            string path = Root+"Models/Island.asset";
            AssetDatabase.DeleteAsset(path);
            var data = new TerrainData { heightmapResolution = Points,alphamapResolution = Paint,baseMapResolution = 256,size = size };
            AssetDatabase.CreateAsset(data,path);
            TerrainLayer Layer(string texture, float tile)
            {
                string at = Root+"Materials/"+texture+".terrainlayer";
                var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(at);
                if (!layer) AssetDatabase.CreateAsset(layer = new TerrainLayer(),at);
                layer.diffuseTexture = Load<Texture2D>("Textures/"+texture+"_diff_1k.jpg");
                layer.normalMapTexture = Load<Texture2D>("Textures/"+texture+"_nor_gl_1k.jpg");
                layer.maskMapTexture = Load<Texture2D>("Textures/"+texture+"_mask.png");
                layer.tileSize = Vector2.one*tile;
                EditorUtility.SetDirty(layer);
                return layer;
            }
            data.terrainLayers = new[] { Layer("coast_sand_01",3.2f),Layer("coast_land_rocks_01",5) };
            var heights = new float[Points,Points];
            for (int y = 0; y < Points; y++)
            for (int x = 0; x < Points; x++) heights[y,x] = Mathf.Clamp01((Ground(from.x+x/(Points-1f)*size.x,from.z+y/(Points-1f)*size.z)-from.y)/size.y);
            data.SetHeights(0,0,heights);
            var paint = new float[Paint,Paint,2];
            for (int y = 0; y < Paint; y++)
            for (int x = 0; x < Paint; x++)
            {
                float wx = from.x+x/(Paint-1f)*size.x, wz = from.z+y/(Paint-1f)*size.z, d = wx-Shore(wz);
                float rock = Mathf.Clamp01((d-7)/9+(Noise(wx*.15f,wz*.15f)-.48f)*3.4f);
                paint[y,x,0] = 1-rock;
                paint[y,x,1] = rock;
            }
            data.SetAlphamaps(0,0,paint);
            var ground = Terrain.CreateTerrainGameObject(data);
            ground.name = "Ground";
            ground.transform.SetParent(island,false);
            ground.transform.position = from;
            var terrain = ground.GetComponent<Terrain>();
            terrain.materialTemplate = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/TerrainLit.mat");
            terrain.heightmapPixelError = 3;
            terrain.basemapDistance = 200;

            GameObject Stone(string model, string part, Vector3 at, float turn, float scale, float sink = 0)
            {
                var stone = part == null ? Take(model,island) : Take(model,island,part);
                stone.transform.SetLocalPositionAndRotation(at+Vector3.down*sink,Quaternion.Euler(0,turn,0));
                stone.transform.localScale *= scale;
                return stone;
            }

            var fort = Node("Fort",island,new Vector3(27,3.1f,47),-28).transform;
            void Wall(string part, float x, float z, float turn, float y = 0)
            {
                var wall = Take("Fort",fort,part);
                wall.transform.SetLocalPositionAndRotation(new Vector3(x,y,z),Quaternion.Euler(0,turn,0));
            }
            Wall("Tower",0,0,40);
            Wall("Wall B",12.6f,-.5f,90);
            Wall("Wall A",26.8f,-.5f,90);
            Wall("Wall B",41,-.5f,90);

            Stone("Cliff",null,new Vector3(18,-2.6f,41),168,.62f);
            Stone("Cliff",null,new Vector3(39,-1.2f,35),156,.7f);
            foreach (var (part,x,z,turn,scale) in new[] { ("Rock 4",5.4f,37.6f,40f,2.6f),("Rock 6",8.6f,36.4f,150,2.1f),("Rock 1",3.4f,39.6f,260,1.7f) })
                Stone("Rocks",part,new Vector3(x,-1.5f,z),turn,scale);
            // Far islets
            foreach (var (part,x,z,turn,scale) in new[] {
                ("Rock 4",-132f,196f,20f,new Vector3(26,11,20)),("Rock 1",-108,204,75,new Vector3(20,7,22)),("Rock 6",-158,190,140,new Vector3(24,8,18)),
                ("Rock 2",-66,226,10,new Vector3(16,5,14)),("Rock 4",-205,120,200,new Vector3(22,9,24)),("Rock 5",-196,146,60,new Vector3(24,8,17)) })
                Stone("Rocks",part,new Vector3(x,-3,z),turn,1).transform.localScale = scale;
            var random = new Random(12);
            float R(float a, float b) => a+(float)random.NextDouble()*(b-a);
            for (int i = 0; i < 74; i++)
            {
                float z = R(-14,64), off = i < 46 ? R(-3.5f,3) : R(2,20), x = Shore(z)+off;
                if (Mathf.Abs(z) < 2.6f && x < 24) continue;
                float scale = R(.35f,1.25f)*(off > 3 ? .8f : 1);
                Stone("Rocks","Rock "+random.Next(1,7),new Vector3(x,Ground(x,z),z),R(0,360),scale,scale*.35f);
            }
            foreach (var (x,z,turn,scale) in new[] { (10.6f,6.5f,30f,1.5f),(14.5f,11f,200f,2.1f),(9.5f,17,120,1.2f),(15,-5.5f,80,1.6f),(8.2f,42.5f,60,2.6f),(10.8f,39,10,1.8f) })
                Stone("Boulder",null,new Vector3(x,Ground(x,z),z),turn,scale,scale*.2f);
        }

        static void Pier()
        {
            var pier = Node("Pier").transform;
            void Section(string part, float x, float z, float turn = 90, float y = PierSink)
            {
                var section = Take("Pier",pier,part);
                section.transform.SetLocalPositionAndRotation(new Vector3(x,y,z),Quaternion.Euler(0,turn,0));
            }
            for (int i = 0; i < 3; i++)
            {
                Section(i == 1 ? "Section 3" : "Section 2",-2.95f+i*2.95f,-1.19f,i == 1 ? 270 : 90);
                Section(i == 1 ? "Section 2" : "Section 3",-2.95f+i*2.95f,1.19f,i == 1 ? 90 : 270);
            }
            for (int i = 0; i < 4; i++) Section(i%2 == 0 ? "Section 3" : "Section 2",5.9f+i*2.95f,.2f,i%2 == 0 ? 90 : 270);
            Section("Section 5",4.6f,.2f);
            foreach (var (x,z) in new[] { (-2.95f,-1.2f),(0,-1.2f),(2.95f,-1.2f),(-2.95f,1.2f),(0,1.2f),(2.95f,1.2f) }) Section("Poles",x,z,90,PierSink-2.1f);
            var floor = Node("Floor",pier,new Vector3(0,Deck-.1f,0)).AddComponent<BoxCollider>();
            floor.size = new Vector3(9,.2f,4.8f);
            var path = Node("Floor",pier,new Vector3(11.5f,Deck-.1f,.2f)).AddComponent<BoxCollider>();
            path.size = new Vector3(13.2f,.2f,2.5f);
        }

        static void Things()
        {
            Put("Merchant Ship",null,new Vector3(-3,0,31),62);
            var things = Node("On the Pier",null,new Vector3(0,Deck,0)).transform;
            Put("Cannon",things,new Vector3(-2.4f,0,.7f),-36);
            Put("Powder Barrel A",things,new Vector3(1.55f,0,1.55f),20);
            Put("Powder Barrel B",things,new Vector3(2.4f,0,1.2f),140);
            Put("Powder Barrel B",things,new Vector3(1.85f,0,.72f),260);
            Put("Treasure Chest",things,new Vector3(.35f,0,-.75f),168);
            Put("Long Crate",things,new Vector3(3.3f,0,.35f),12);
            Put("Crate",things,new Vector3(3.25f,.45f,.45f),100);
            Put("Crate",things,new Vector3(2.35f,0,-.95f),200);
            Put("Ship Lantern",things,new Vector3(2.3f,.34f,-.95f),30);
            Put("Ship Lantern",things,new Vector3(-3.6f,0,-1.3f),200);
            foreach (var lantern in things.GetComponentsInChildren<ShipLantern>()) lantern.transform.localScale = Vector3.one*1.35f;
            var target = Node("Floating Powder").transform;
            foreach (var (x,z,tilt) in new[] { (0f,0f,8f),(1.1f,.6f,-12f),(.3f,1.3f,15f) })
            {
                var barrel = Put(x > 1 ? "Powder Barrel A" : "Powder Barrel B",target,new Vector3(-11.6f+x,-.3f,13.4f+z),x*90);
                barrel.transform.rotation *= Quaternion.Euler(tilt,0,tilt*.5f);
                Set(barrel.AddComponent<Floating>(),("lift",.07f),("roll",5f),("pitch",4f),("seconds",3.4f));
            }
        }

        static void Interface(Camera eye)
        {
            var canvas = Node("Interface").AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280,720);
            scaler.matchWidthOrHeight = 1;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var round = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            (RectTransform, Text) Card(string name, string words, int size, TextAnchor align, Vector2 corner, Vector2 at, Vector2 area)
            {
                var panel = Node(name,canvas.transform).AddComponent<Image>();
                panel.sprite = round;
                panel.type = Image.Type.Sliced;
                panel.color = new Color(.05f,.05f,.06f,.62f);
                panel.raycastTarget = false;
                var r = panel.rectTransform;
                r.anchorMin = r.anchorMax = r.pivot = corner;
                r.anchoredPosition = at;
                r.sizeDelta = area;
                var text = Node("Text",r).AddComponent<Text>();
                text.font = font;
                text.fontSize = size;
                text.alignment = align;
                text.color = new Color(1,.96f,.9f);
                text.raycastTarget = false;
                text.supportRichText = true;
                text.text = words;
                text.lineSpacing = 1.15f;
                var t = text.rectTransform;
                t.anchorMin = Vector2.zero;
                t.anchorMax = Vector2.one;
                t.offsetMin = new Vector2(14,6);
                t.offsetMax = new Vector2(-14,-6);
                return (r,text);
            }
            Card("Tasks","<b>Four things here feel wrong</b>\nFire the cannon, light a barrel,\nopen the chest, watch the lanterns.\n<color=#FFB347>Press Tab, click one and say what to change.</color>",17,TextAnchor.MiddleLeft,new Vector2(0,1),new Vector2(18,-18),new Vector2(372,112));
            Card("Controls","Click to use     Drag to look around     Scroll to come closer",15,TextAnchor.MiddleCenter,new Vector2(.5f,0),new Vector2(0,16),new Vector2(460,32));
            var (hint,hintText) = Card("Hint","Fire the cannon",15,TextAnchor.MiddleCenter,new Vector2(0,1),Vector2.zero,new Vector2(170,30));
            hint.gameObject.SetActive(false);
            Set(eye.gameObject.AddComponent<CoveCamera>(),("hint",hint),("hintText",hintText),("yaw",-4f),("pitch",9f),("distance",8f),("target",new Vector3(.1f,2.75f,0)));
            eye.GetComponent<CoveCamera>().SendMessage("OnValidate");
        }
    }
}
